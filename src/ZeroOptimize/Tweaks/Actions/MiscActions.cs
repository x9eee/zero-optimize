using System.Net.NetworkInformation;
using System.Xml.Linq;
using Microsoft.Win32;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Tweaks.Actions;

/// <summary>DNS-Server eines Adapters (IPv4) per netsh setzen; "dhcp" = automatisch.</summary>
public sealed class DnsAction : TweakAction
{
    public const string KindName = "dns";
    public override string Kind => KindName;
    public DnsAction() { }
    public DnsAction(string adapterId, string adapterName, string servers, string providerName)
    { P["id"] = adapterId; P["adapter"] = adapterName; P["servers"] = servers; P["provider"] = providerName; }
    public override string Target => "dns:" + Need("id").ToLowerInvariant();
    public override bool RequiresAdmin => true;
    public override LText Describe() => new($"DNS ({Need("adapter")}): {Need("provider")} {Need("servers")}", $"DNS ({Need("adapter")}): {Need("provider")} {Need("servers")}");

    public override ActState Read()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + Need("id"));
        if (k == null) return ActState.MissingState();
        var ns = (k.GetValue("NameServer")?.ToString() ?? "").Replace(' ', ',').Trim(',');
        return new ActState { ["servers"] = string.IsNullOrWhiteSpace(ns) ? "dhcp" : ns };
    }
    public override ActState Desired(ActState c) => new() { ["servers"] = Need("servers") };

    public override void Write(ActState s)
    {
        var idx = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Id.Equals(Need("id"), StringComparison.OrdinalIgnoreCase))?.GetIPProperties().GetIPv4Properties()?.Index
                  ?? throw new IOException(Loc.T("Tweak.Missing"));
        var servers = s.Get("servers") ?? "dhcp";
        ShellResult r;
        if (servers == "dhcp") r = Shell.Netsh($"interface ipv4 set dnsservers name={idx} source=dhcp");
        else
        {
            var list = servers.Split(',', StringSplitOptions.RemoveEmptyEntries);
            r = Shell.Netsh($"interface ipv4 set dnsservers name={idx} source=static address={list[0]} register=primary validate=no");
            for (int i = 1; r.Ok && i < list.Length; i++) r = Shell.Netsh($"interface ipv4 add dnsservers name={idx} address={list[i]} index={i + 1} validate=no");
        }
        if (!r.Ok) throw new IOException("netsh: " + (r.Output + r.Error).Trim());
        Shell.Run(Path.Combine(Shell.System32, "ipconfig.exe"), "/flushdns", 10000);
    }
    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("servers") == "dhcp" ? Loc.T("Net.DnsAuto") : s.Get("servers") ?? "";
    public override void Backup(string dir) => Reg.Export("HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + Need("id"), dir, "dns");
}

/// <summary>TCP-Empfangsfenster-Autotuning (nur Reparatur auf den Windows-Standard "normal").</summary>
public sealed class TcpAutoTuningAction : TweakAction
{
    public const string KindName = "tcpautotune";
    public override string Kind => KindName;
    public override string Target => "tcp:autotuning";
    public override bool RequiresAdmin => true;
    public override LText Describe() => new("TCP-Autotuning = normal (Windows-Standard)", "TCP auto-tuning = normal (Windows default)");

    public override ActState Read()
    {
        var r = Shell.PowerShell("$s = Get-NetTCPSetting -SettingName Internet -ErrorAction SilentlyContinue; if(-not $s){$s = Get-NetTCPSetting | Select-Object -First 1}; [string]$s.AutoTuningLevelLocal", 20000);
        var v = r.Output.Trim();
        return string.IsNullOrEmpty(v) ? ActState.MissingState() : new ActState { ["level"] = v.ToLowerInvariant() };
    }
    public override ActState Desired(ActState c) => new() { ["level"] = "normal" };
    public override void Write(ActState s)
    {
        var lvl = (s.Get("level") ?? "normal") switch
        {
            "disabled" => "disabled", "highlyrestricted" => "highlyrestricted", "restricted" => "restricted", "experimental" => "experimental", _ => "normal",
        };
        var r = Shell.Netsh($"interface tcp set global autotuninglevel={lvl}");
        if (!r.Ok) throw new IOException("netsh: " + (r.Output + r.Error).Trim());
    }
}

/// <summary>Werte in INI-Dateien (z. B. Fortnite GameUserSettings.ini). Formatierung und andere Eintraege bleiben erhalten.</summary>
public sealed class IniValueAction : TweakAction
{
    public const string KindName = "ini";
    public override string Kind => KindName;
    public IniValueAction() { }
    public IniValueAction(string file, string section, string key, string value) { P["file"] = file; P["section"] = section; P["key"] = key; P["value"] = value; }
    public override string Target => $"ini:{Need("file")}#{Need("section")}#{Need("key")}".ToLowerInvariant();
    public override LText Describe() => new($"{Path.GetFileName(Need("file"))} [{Need("section")}] {Need("key")}={Need("value")}", $"{Path.GetFileName(Need("file"))} [{Need("section")}] {Need("key")}={Need("value")}");

    public override ActState Read()
    {
        if (!File.Exists(Need("file"))) return ActState.MissingState();
        var v = IniFile.Get(File.ReadAllLines(Need("file")), Need("section"), Need("key"));
        return v == null ? new ActState { ["exists"] = "0" } : new ActState { ["exists"] = "1", ["value"] = v };
    }
    public override ActState Desired(ActState c) => new() { ["exists"] = "1", ["value"] = Need("value") };
    public override bool Matches(ActState a, ActState b) =>
        a.Missing == b.Missing && a.Get("exists") == b.Get("exists") && (a.Get("exists") != "1" || NumEq(a.Get("value"), b.Get("value")));
    private static bool NumEq(string? x, string? y) =>
        string.Equals(x, y, StringComparison.OrdinalIgnoreCase) ||
        (double.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var a) &&
         double.TryParse(y, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var b) && Math.Abs(a - b) < 1e-6);

    public override void Write(ActState s)
    {
        var f = Need("file");
        if (!File.Exists(f)) throw new FileNotFoundException(f);
        var attr = File.GetAttributes(f);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
        var lines = File.ReadAllLines(f).ToList();
        IniFile.Set(lines, Need("section"), Need("key"), s.Get("exists") == "1" ? s.Get("value") : null);
        File.WriteAllLines(f, lines);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr);
    }
    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("exists") == "1" ? s.Get("value") ?? "" : Loc.T("Tweak.NotSet");
    public override void Backup(string dir) { try { var f = Need("file"); var d = Path.Combine(dir, Path.GetFileName(f)); if (File.Exists(f) && !File.Exists(d)) File.Copy(f, d); } catch { } }
}

/// <summary>Zeilenbasierte Konfiguration "schluessel:wert" bzw. "schluessel=wert" ohne Abschnitte (z. B. Minecraft options.txt).</summary>
public sealed class KeyValueLineAction : TweakAction
{
    public const string KindName = "kvline";
    public override string Kind => KindName;
    public KeyValueLineAction() { }
    public KeyValueLineAction(string file, string key, string value, string sep = ":") { P["file"] = file; P["key"] = key; P["value"] = value; P["sep"] = sep; }
    public override string Target => $"kv:{Need("file")}#{Need("key")}".ToLowerInvariant();
    public override LText Describe() => new($"{Path.GetFileName(Need("file"))}: {Need("key")}{Need("sep")}{Need("value")}", $"{Path.GetFileName(Need("file"))}: {Need("key")}{Need("sep")}{Need("value")}");

    public static string? Get(IEnumerable<string> lines, string key, string sep)
    {
        foreach (var l in lines)
        {
            var i = l.IndexOf(sep, StringComparison.Ordinal);
            if (i > 0 && l[..i].Trim() == key) return l[(i + sep.Length)..].Trim();
        }
        return null;
    }

    public override ActState Read()
    {
        if (!File.Exists(Need("file"))) return ActState.MissingState();
        var v = Get(File.ReadAllLines(Need("file")), Need("key"), Need("sep"));
        return v == null ? new ActState { ["exists"] = "0" } : new ActState { ["exists"] = "1", ["value"] = v };
    }
    public override ActState Desired(ActState c) => new() { ["exists"] = "1", ["value"] = Need("value") };
    public override bool Matches(ActState a, ActState b) =>
        a.Missing == b.Missing && a.Get("exists") == b.Get("exists") && (a.Get("exists") != "1" || string.Equals(a.Get("value"), b.Get("value"), StringComparison.OrdinalIgnoreCase));

    public override void Write(ActState s)
    {
        var f = Need("file"); var key = Need("key"); var sep = Need("sep");
        if (!File.Exists(f)) throw new FileNotFoundException(f);
        var attr = File.GetAttributes(f);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
        var lines = File.ReadAllLines(f).ToList();
        var idx = lines.FindIndex(l => { var i = l.IndexOf(sep, StringComparison.Ordinal); return i > 0 && l[..i].Trim() == key; });
        if (s.Get("exists") == "1")
        {
            var line = key + sep + s.Get("value");
            if (idx >= 0) lines[idx] = line; else lines.Add(line);
        }
        else if (idx >= 0) lines.RemoveAt(idx);
        File.WriteAllLines(f, lines);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr);
    }
    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("exists") == "1" ? s.Get("value") ?? "" : Loc.T("Tweak.NotSet");
    public override void Backup(string dir) { try { var f = Need("file"); var d = Path.Combine(dir, Path.GetFileName(f)); if (File.Exists(f) && !File.Exists(d)) File.Copy(f, d); } catch { } }
}

/// <summary>Valve-KeyValues-Zeile: "schluessel"  "wert" (z. B. cs2_video.txt). Es werden nur vorhandene Schluessel geaendert.</summary>
public sealed class QuotedKvAction : TweakAction
{
    public const string KindName = "quotedkv";
    public override string Kind => KindName;
    public QuotedKvAction() { }
    public QuotedKvAction(string file, string key, string value) { P["file"] = file; P["key"] = key; P["value"] = value; }
    public override string Target => $"qkv:{Need("file")}#{Need("key")}".ToLowerInvariant();
    public override LText Describe() => new($"{Path.GetFileName(Need("file"))}: \"{Need("key")}\" = \"{Need("value")}\"", $"{Path.GetFileName(Need("file"))}: \"{Need("key")}\" = \"{Need("value")}\"");

    private System.Text.RegularExpressions.Regex Rx() =>
        new("^(\\s*\"" + System.Text.RegularExpressions.Regex.Escape(Need("key")) + "\"\\s+\")([^\"]*)(\".*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static string? Get(IEnumerable<string> lines, string key)
    {
        var rx = new System.Text.RegularExpressions.Regex("^\\s*\"" + System.Text.RegularExpressions.Regex.Escape(key) + "\"\\s+\"([^\"]*)\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (var l in lines) { var m = rx.Match(l); if (m.Success) return m.Groups[1].Value; }
        return null;
    }

    public override ActState Read()
    {
        if (!File.Exists(Need("file"))) return ActState.MissingState();
        var v = Get(File.ReadAllLines(Need("file")), Need("key"));
        return v == null ? new ActState { ["exists"] = "0" } : new ActState { ["exists"] = "1", ["value"] = v };
    }
    public override ActState Desired(ActState c) => new() { ["exists"] = "1", ["value"] = Need("value") };
    public override bool Matches(ActState a, ActState b) => a.Missing == b.Missing && a.Get("exists") == b.Get("exists") && (a.Get("exists") != "1" || a.Get("value") == b.Get("value"));

    public override void Write(ActState s)
    {
        var f = Need("file");
        if (!File.Exists(f)) throw new FileNotFoundException(f);
        if (s.Get("exists") != "1") return; // Schluessel werden nie entfernt oder neu erfunden
        var attr = File.GetAttributes(f);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
        var lines = File.ReadAllLines(f);
        var rx = Rx(); bool done = false;
        for (int i = 0; i < lines.Length; i++)
        {
            var m = rx.Match(lines[i]);
            if (m.Success) { lines[i] = m.Groups[1].Value + s.Get("value") + m.Groups[3].Value; done = true; break; }
        }
        if (!done) throw new InvalidOperationException("Einstellung nicht in der Datei vorhanden: " + Need("key"));
        File.WriteAllLines(f, lines);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr);
    }
    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("exists") == "1" ? s.Get("value") ?? "" : Loc.T("Tweak.NotSet");
    public override void Backup(string dir) { try { var f = Need("file"); var d = Path.Combine(dir, Path.GetFileName(f)); if (File.Exists(f) && !File.Exists(d)) File.Copy(f, d); } catch { } }
}

public static class IniFile
{
    public static string? Get(IList<string> lines, string section, string key)
    {
        var cur = "";
        foreach (var raw in lines)
        {
            var l = raw.Trim();
            if (l.StartsWith('[') && l.EndsWith(']')) { cur = l[1..^1]; continue; }
            if (!cur.Equals(section, StringComparison.OrdinalIgnoreCase)) continue;
            var i = l.IndexOf('=');
            if (i > 0 && l[..i].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return l[(i + 1)..].Trim();
        }
        return null;
    }

    public static void Set(List<string> lines, string section, string key, string? value)
    {
        int secStart = -1, secEnd = lines.Count, keyLine = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i].Trim();
            if (l.StartsWith('[') && l.EndsWith(']'))
            {
                if (secStart >= 0) { secEnd = i; break; }
                if (l[1..^1].Equals(section, StringComparison.OrdinalIgnoreCase)) secStart = i;
                continue;
            }
            if (secStart >= 0)
            {
                var k = l.IndexOf('=');
                if (k > 0 && l[..k].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) keyLine = i;
            }
        }
        if (value == null) { if (keyLine >= 0) lines.RemoveAt(keyLine); return; }
        if (keyLine >= 0) { lines[keyLine] = $"{key}={value}"; return; }
        if (secStart < 0) { lines.Add(""); lines.Add($"[{section}]"); lines.Add($"{key}={value}"); return; }
        var insert = secEnd;
        while (insert > secStart + 1 && string.IsNullOrWhiteSpace(lines[insert - 1])) insert--;
        lines.Insert(insert, $"{key}={value}");
    }
}

/// <summary>Attributwerte in XML-Einstellungsdateien (z. B. GTA V settings.xml: &lt;MSAA value="0" /&gt;).</summary>
public sealed class XmlValueAction : TweakAction
{
    public const string KindName = "xml";
    public override string Kind => KindName;
    public XmlValueAction() { }
    public XmlValueAction(string file, string path, string value) { P["file"] = file; P["path"] = path; P["value"] = value; }
    public override string Target => $"xml:{Need("file")}#{Need("path")}".ToLowerInvariant();
    public override LText Describe() => new($"{Path.GetFileName(Need("file"))}: {Need("path")} = {Need("value")}", $"{Path.GetFileName(Need("file"))}: {Need("path")} = {Need("value")}");

    private XElement? Find(XDocument doc)
    {
        XElement? cur = doc.Root;
        foreach (var part in Need("path").Split('/'))
        {
            cur = cur?.Elements().FirstOrDefault(e => e.Name.LocalName.Equals(part, StringComparison.OrdinalIgnoreCase));
            if (cur == null) return null;
        }
        return cur;
    }

    public override ActState Read()
    {
        if (!File.Exists(Need("file"))) return ActState.MissingState();
        var el = Find(XDocument.Load(Need("file")));
        return el?.Attribute("value") == null ? ActState.MissingState() : new ActState { ["value"] = el.Attribute("value")!.Value };
    }
    public override ActState Desired(ActState c) => new() { ["value"] = Need("value") };
    public override void Write(ActState s)
    {
        var f = Need("file");
        var doc = XDocument.Load(f, LoadOptions.PreserveWhitespace);
        var el = Find(doc) ?? throw new IOException(Loc.T("Tweak.Missing"));
        el.SetAttributeValue("value", s.Get("value"));
        var attr = File.GetAttributes(f);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
        doc.Save(f, SaveOptions.DisableFormatting);
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr);
    }
    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("value") ?? "";
    public override void Backup(string dir) { try { var f = Need("file"); var d = Path.Combine(dir, Path.GetFileName(f)); if (File.Exists(f) && !File.Exists(d)) File.Copy(f, d); } catch { } }
}

/// <summary>Bildwiederholrate eines Monitors (nur Modi, die Treiber und Monitor melden; vorher CDS_TEST).</summary>
public sealed class DisplayRefreshAction : TweakAction
{
    public const string KindName = "display";
    public override string Kind => KindName;
    public DisplayRefreshAction() { }
    public DisplayRefreshAction(string device, int hz) { P["device"] = device; P["hz"] = hz.ToString(); }
    public override string Target => "display:" + Need("device").ToLowerInvariant();
    public override LText Describe() => new($"{Need("device")}: {Need("hz")} Hz", $"{Need("device")}: {Need("hz")} Hz");

    public override ActState Read()
    {
        var dm = Win32.DEVMODE.Create();
        if (!Win32.EnumDisplaySettings(Need("device"), Win32.ENUM_CURRENT_SETTINGS, ref dm)) return ActState.MissingState();
        return new ActState { ["hz"] = dm.dmDisplayFrequency.ToString(), ["_w"] = dm.dmPelsWidth.ToString(), ["_h"] = dm.dmPelsHeight.ToString() };
    }
    public override ActState Desired(ActState c) => new() { ["hz"] = Need("hz") };
    public override bool Matches(ActState a, ActState b) => a.Missing == b.Missing && a.Get("hz") == b.Get("hz");
    public override void Write(ActState s)
    {
        var dm = Win32.DEVMODE.Create();
        if (!Win32.EnumDisplaySettings(Need("device"), Win32.ENUM_CURRENT_SETTINGS, ref dm)) throw new IOException(Loc.T("Tweak.Missing"));
        dm.dmDisplayFrequency = int.Parse(s.Get("hz") ?? "60");
        dm.dmFields = Win32.DM_DISPLAYFREQUENCY;
        if (Win32.ChangeDisplaySettingsEx(Need("device"), ref dm, IntPtr.Zero, Win32.CDS_TEST, IntPtr.Zero) != Win32.DISP_CHANGE_SUCCESSFUL)
            throw new IOException(Loc.T("Display.Unsupported"));
        var r = Win32.ChangeDisplaySettingsEx(Need("device"), ref dm, IntPtr.Zero, Win32.CDS_UPDATEREGISTRY, IntPtr.Zero);
        if (r != Win32.DISP_CHANGE_SUCCESSFUL) throw new IOException("ChangeDisplaySettingsEx: " + r);
    }
    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("hz") + " Hz";
}

/// <summary>Autostart-Eintrag aktivieren/deaktivieren - exakt wie der Task-Manager (StartupApproved), nichts wird geloescht.</summary>
public sealed class StartupApprovedAction : TweakAction
{
    public const string KindName = "startup";
    public override string Kind => KindName;
    public StartupApprovedAction() { }
    public StartupApprovedAction(string hive, string approvedKey, string valueName, string display)
    { P["hive"] = hive; P["key"] = approvedKey; P["name"] = valueName; P["display"] = display; }
    public override string Target => $"startup:{Need("hive")}\\{Need("key")}\\{Need("name")}".ToLowerInvariant();
    public override bool RequiresAdmin => Need("hive") == "HKLM";
    public override LText Describe() => new($"Autostart deaktivieren: {Need("display")}", $"Disable startup entry: {Need("display")}");

    public override ActState Read()
    {
        using var root = Reg.Root(Need("hive"));
        using var k = root.OpenSubKey(Need("key"));
        if (k?.GetValue(Need("name")) is byte[] b && b.Length > 0)
            return new ActState { ["enabled"] = (b[0] & 1) == 0 ? "1" : "0", ["_raw"] = Convert.ToHexString(b), ["_exists"] = "1" };
        return new ActState { ["enabled"] = "1", ["_exists"] = "0" };
    }
    public override ActState Desired(ActState c) => new() { ["enabled"] = "0" };
    public override bool Matches(ActState a, ActState b) => a.Get("enabled") == b.Get("enabled");

    public override void Write(ActState s)
    {
        using var root = Reg.Root(Need("hive"));
        using var k = root.CreateSubKey(Need("key"), true)!;
        if (s.Get("enabled") == "1")
        {
            if (s.Get("_exists") == "0") k.DeleteValue(Need("name"), false);
            else if (s.Get("_raw") is { } raw) k.SetValue(Need("name"), Convert.FromHexString(raw), RegistryValueKind.Binary);
            else k.SetValue(Need("name"), new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
        }
        else
        {
            var data = new byte[12];
            data[0] = 3;
            BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
            k.SetValue(Need("name"), data, RegistryValueKind.Binary);
        }
    }
    public override string Format(ActState s) => s.Get("enabled") == "1" ? Loc.T("Common.Enabled") : Loc.T("Common.Disabled");
}
