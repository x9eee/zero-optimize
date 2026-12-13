using Microsoft.Win32;

namespace ZeroOptimize.Tweaks.Actions;

internal static class Reg
{
    public static RegistryKey Root(string hive) => hive.ToUpperInvariant() switch
    {
        "HKLM" => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
        "HKCU" => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64),
        _ => throw new ArgumentException("Hive " + hive),
    };

    public static string FullName(string hive, string key) => (hive.ToUpperInvariant() == "HKLM" ? "HKEY_LOCAL_MACHINE" : "HKEY_CURRENT_USER") + "\\" + key;

    public static string Serialize(object? v, RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.DWord => unchecked((uint)Convert.ToInt32(v)).ToString(),
        RegistryValueKind.QWord => unchecked((ulong)Convert.ToInt64(v)).ToString(),
        RegistryValueKind.Binary => Convert.ToHexString((byte[])v!),
        RegistryValueKind.MultiString => string.Join("\n", (string[])v!),
        _ => v?.ToString() ?? "",
    };

    public static object Deserialize(string s, RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.DWord => unchecked((int)uint.Parse(s)),
        RegistryValueKind.QWord => unchecked((long)ulong.Parse(s)),
        RegistryValueKind.Binary => Convert.FromHexString(s),
        RegistryValueKind.MultiString => s.Split('\n'),
        _ => s,
    };

    public static void Export(string hive, string key, string dir, string tag)
    {
        try
        {
            using var root = Root(hive);
            using var k = root.OpenSubKey(key);
            if (k == null) return;
            var file = Path.Combine(dir, $"{tag}_{Math.Abs(key.GetHashCode()):x}.reg");
            if (File.Exists(file)) return;
            Shell.Reg($"export \"{FullName(hive, key)}\" \"{file}\" /y /reg:64", 15000);
        }
        catch (Exception ex) { Log.Warn("reg export fehlgeschlagen: " + ex.Message); }
    }

    public static bool KeyIsEmpty(RegistryKey k) => k.ValueCount == 0 && k.SubKeyCount == 0;
}

/// <summary>Registry-Wert setzen/loeschen. Zustand: exists, kind, value, keyExisted.</summary>
public sealed class RegistryValueAction : TweakAction
{
    public const string KindName = "reg";
    public override string Kind => KindName;
    public RegistryValueAction() { }
    public RegistryValueAction(string hive, string key, string name, RegistryValueKind kind, object? value)
    {
        P["hive"] = hive; P["key"] = key; P["name"] = name; P["kind"] = kind.ToString();
        if (value == null) P["delete"] = "1"; else P["value"] = Reg.Serialize(value, kind);
    }

    private string Hive => Need("hive");
    private string Key => Need("key");
    private string Name => Need("name");
    private RegistryValueKind ValueKind => Enum.Parse<RegistryValueKind>(Need("kind"));
    public override string Target => $"reg:{Hive}\\{Key}\\{Name}".ToLowerInvariant();
    public override bool RequiresAdmin => Hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase);

    public override LText Describe()
    {
        var v = Opt("delete") == "1" ? Loc.L("(Wert entfernen)", "(remove value)").ToString() : Opt("value");
        var n = string.IsNullOrEmpty(Name) ? "(Standard)" : Name;
        return new LText($"{Hive}\\{Key}\\{n} = {v}", $"{Hive}\\{Key}\\{n} = {v}");
    }

    public override ActState Read()
    {
        using var root = Reg.Root(Hive);
        using var k = root.OpenSubKey(Key);
        var s = new ActState { ["_keyExisted"] = k != null ? "1" : "0" };
        if (k == null || !k.GetValueNames().Contains(Name, StringComparer.OrdinalIgnoreCase))
        {
            s["exists"] = "0";
            return s;
        }
        var kind = k.GetValueKind(Name);
        s["exists"] = "1";
        s["_kind"] = kind.ToString();
        s["value"] = Reg.Serialize(k.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames), kind);
        return s;
    }

    public override ActState Desired(ActState current)
    {
        if (Opt("delete") == "1") return new ActState { ["exists"] = "0" };
        return new ActState { ["exists"] = "1", ["_kind"] = ValueKind.ToString(), ["value"] = Need("value") };
    }

    public override bool Matches(ActState a, ActState b)
    {
        if (a.Get("exists") != b.Get("exists")) return false;
        if (a.Get("exists") != "1") return true;
        return string.Equals(a.Get("value"), b.Get("value"), StringComparison.OrdinalIgnoreCase);
    }

    public override void Write(ActState s)
    {
        using var root = Reg.Root(Hive);
        if (s.Get("exists") == "1")
        {
            using var k = root.CreateSubKey(Key, true) ?? throw new IOException("Schlüssel nicht beschreibbar: " + Key);
            var kind = Enum.TryParse<RegistryValueKind>(s.Get("_kind"), out var kk) ? kk : ValueKind;
            k.SetValue(Name, Reg.Deserialize(s.Get("value") ?? "", kind), kind);
        }
        else
        {
            using (var k = root.OpenSubKey(Key, true))
            {
                if (k != null && k.GetValueNames().Contains(Name, StringComparer.OrdinalIgnoreCase)) k.DeleteValue(Name, false);
            }
            if (s.Get("_keyExisted") == "0")
            {
                using var k2 = root.OpenSubKey(Key);
                if (k2 != null && Reg.KeyIsEmpty(k2)) { k2.Close(); try { root.DeleteSubKey(Key, false); } catch { } }
            }
        }
    }

    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : s.Get("exists") == "1" ? s.Get("value") ?? "" : Loc.T("Tweak.NotSet");
    public override void Backup(string dir) => Reg.Export(Hive, Key, dir, "reg");
}

/// <summary>Einzelne Einstellung in einem "a=1;b=2;"-Registry-String (z. B. DirectX-Grafikpraeferenzen).</summary>
public sealed class SemicolonSettingAction : TweakAction
{
    public const string KindName = "regsemi";
    public override string Kind => KindName;
    public SemicolonSettingAction() { }
    public SemicolonSettingAction(string hive, string key, string valueName, string setting, string value)
    { P["hive"] = hive; P["key"] = key; P["name"] = valueName; P["setting"] = setting; P["value"] = value; }

    public override string Target => $"regsemi:{Need("hive")}\\{Need("key")}\\{Need("name")}#{Need("setting")}".ToLowerInvariant();
    public override bool RequiresAdmin => Need("hive").Equals("HKLM", StringComparison.OrdinalIgnoreCase);
    public override LText Describe() => new($"{Need("key")} [{Need("name")}] {Need("setting")}={Need("value")}", $"{Need("key")} [{Need("name")}] {Need("setting")}={Need("value")}");

    private string? ReadRaw()
    {
        using var root = Reg.Root(Need("hive"));
        using var k = root.OpenSubKey(Need("key"));
        return k?.GetValue(Need("name"))?.ToString();
    }

    private static List<(string k, string v)> Parse(string? raw) =>
        (raw ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => { var i = p.IndexOf('='); return i < 0 ? (p.Trim(), "") : (p[..i].Trim(), p[(i + 1)..].Trim()); }).ToList();

    public override ActState Read()
    {
        var item = Parse(ReadRaw()).FirstOrDefault(x => x.k.Equals(Need("setting"), StringComparison.OrdinalIgnoreCase));
        return item.k == null ? new ActState { ["exists"] = "0" } : new ActState { ["exists"] = "1", ["value"] = item.v };
    }

    public override ActState Desired(ActState current) => new() { ["exists"] = "1", ["value"] = Need("value") };

    public override bool Matches(ActState a, ActState b) =>
        a.Get("exists") == b.Get("exists") && (a.Get("exists") != "1" || string.Equals(a.Get("value"), b.Get("value"), StringComparison.OrdinalIgnoreCase));

    public override void Write(ActState s)
    {
        var items = Parse(ReadRaw()).Where(x => !x.k.Equals(Need("setting"), StringComparison.OrdinalIgnoreCase)).ToList();
        if (s.Get("exists") == "1") items.Add((Need("setting"), s.Get("value") ?? ""));
        using var root = Reg.Root(Need("hive"));
        using var k = root.CreateSubKey(Need("key"), true)!;
        if (items.Count == 0) k.DeleteValue(Need("name"), false);
        else k.SetValue(Need("name"), string.Concat(items.Select(x => $"{x.k}={x.v};")), RegistryValueKind.String);
    }

    public override string Format(ActState s) => s.Get("exists") == "1" ? $"{Need("setting")}={s.Get("value")}" : Loc.T("Tweak.NotSet");
    public override void Backup(string dir) => Reg.Export(Need("hive"), Need("key"), dir, "regsemi");
}

/// <summary>Einzelnes Token in einer leerzeichengetrennten Liste (z. B. AppCompat-Layer "~ DISABLEDXMAXIMIZEDWINDOWEDMODE").</summary>
public sealed class TokenListAction : TweakAction
{
    public const string KindName = "regtoken";
    public override string Kind => KindName;
    public TokenListAction() { }
    public TokenListAction(string hive, string key, string valueName, string token)
    { P["hive"] = hive; P["key"] = key; P["name"] = valueName; P["token"] = token; }

    public override string Target => $"regtoken:{Need("hive")}\\{Need("key")}\\{Need("name")}#{Need("token")}".ToLowerInvariant();
    public override bool RequiresAdmin => Need("hive").Equals("HKLM", StringComparison.OrdinalIgnoreCase);
    public override LText Describe() => new($"AppCompat: {Path.GetFileName(Need("name"))} + {Need("token")}", $"AppCompat: {Path.GetFileName(Need("name"))} + {Need("token")}");

    private List<string> Tokens()
    {
        using var root = Reg.Root(Need("hive"));
        using var k = root.OpenSubKey(Need("key"));
        return (k?.GetValue(Need("name"))?.ToString() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => t != "~").ToList();
    }

    public override ActState Read() => new() { ["present"] = Tokens().Contains(Need("token"), StringComparer.OrdinalIgnoreCase) ? "1" : "0" };
    public override ActState Desired(ActState current) => new() { ["present"] = "1" };

    public override void Write(ActState s)
    {
        var t = Tokens().Where(x => !x.Equals(Need("token"), StringComparison.OrdinalIgnoreCase)).ToList();
        if (s.Get("present") == "1") t.Add(Need("token"));
        using var root = Reg.Root(Need("hive"));
        using var k = root.CreateSubKey(Need("key"), true)!;
        if (t.Count == 0) k.DeleteValue(Need("name"), false);
        else k.SetValue(Need("name"), "~ " + string.Join(" ", t), RegistryValueKind.String);
    }

    public override string Format(ActState s) => s.Get("present") == "1" ? Loc.T("Common.Active") : Loc.T("Common.Inactive");
}
