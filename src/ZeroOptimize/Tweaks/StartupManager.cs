using System.Diagnostics;
using Microsoft.Win32;

namespace ZeroOptimize.Tweaks;

public enum StartupKind { Heavy, Hardware, Security, Unknown }

public sealed class StartupEntry
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Source { get; init; } = "";
    public string Hive { get; init; } = "HKCU";
    public string ApprovedKey { get; init; } = "";
    public string ValueName { get; init; } = "";
    public bool Enabled { get; init; }
    public string Publisher { get; init; } = "";
    public StartupKind Kind { get; init; }
    public string Id => $"{Hive}|{ApprovedKey}|{ValueName}".ToLowerInvariant();
}

/// <summary>Liest Autostart-Eintraege wie der Task-Manager (Run-Schluessel und Autostart-Ordner).</summary>
public static class StartupManager
{
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    private static readonly string[] Heavy =
    {
        "discord", "steam", "epicgames", "spotify", "onedrive", "teams", "skype", "eadesktop", "origin", "battle.net", "ubisoft", "upc.exe", "galaxyclient",
        "adobe", "ccxprocess", "creative cloud", "msedge", "microsoftedgeautolaunch", "opera", "zoom", "dropbox", "googledrive", "icloud", "ccleaner",
        "wallpaper", "overwolf", "medal", "outplayed", "teamviewer", "anydesk", "whatsapp", "telegram", "slack", "notion", "figma", "riotclient", "chrome",
    };
    private static readonly string[] Hardware =
    {
        "razer", "synapse", "logi", "lghub", "corsair", "icue", "steelseries", "msi", "asus", "armoury", "nzxt", "realtek", "rtkaud", "nvidia", "amd", "radeon",
        "intel", "igfx", "hotkey", "synaptics", "elan", "dolby", "nahimic", "wacom", "hp", "lenovo", "dell", "elgato", "streamdeck", "wooting", "hyperx", "ngenuity",
    };
    private static readonly string[] Security =
    {
        "securityhealth", "windowsdefender", "msmpeng", "defender", "avast", "avg", "kaspersky", "avp", "norton", "mcafee", "bitdefender", "eset", "egui",
        "malwarebytes", "sophos", "trend", "f-secure", "gdata", "avira", "vgtray", "vanguard", "faceit", "esea",
    };

    public static StartupKind Classify(string name, string cmd)
    {
        var s = (name + " " + cmd).ToLowerInvariant();
        if (Security.Any(s.Contains)) return StartupKind.Security;
        if (Hardware.Any(h => s.Contains(h))) return StartupKind.Hardware;
        if (Heavy.Any(s.Contains)) return StartupKind.Heavy;
        return StartupKind.Unknown;
    }

    public static List<StartupEntry> Read()
    {
        var list = new List<StartupEntry>();
        void FromRun(RegistryKey root, string hive, string runKey, string approvedSub, string source)
        {
            try
            {
                using var k = root.OpenSubKey(runKey);
                if (k == null) return;
                foreach (var n in k.GetValueNames())
                {
                    if (string.IsNullOrEmpty(n)) continue;
                    var cmd = k.GetValue(n)?.ToString() ?? "";
                    list.Add(new StartupEntry
                    {
                        Name = n, Command = cmd, Source = source, Hive = hive, ApprovedKey = Approved + approvedSub, ValueName = n,
                        Enabled = IsEnabled(root, Approved + approvedSub, n), Publisher = Publisher(cmd), Kind = Classify(n, cmd),
                    });
                }
            }
            catch (Exception ex) { Log.Warn("Autostart lesen: " + ex.Message); }
        }
        using (var hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
            FromRun(hkcu, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", "Run", "Registry (Benutzer)");
        using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
        {
            FromRun(hklm, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run", "Run", "Registry (System)");
            FromRun(hklm, "HKLM", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32", "Registry (System, 32-Bit)");
        }
        void FromFolder(string dir, string hive, string source)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                using var root = hive == "HKCU" ? RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64) : RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                foreach (var f in Directory.GetFiles(dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                {
                    var n = Path.GetFileName(f);
                    list.Add(new StartupEntry
                    {
                        Name = Path.GetFileNameWithoutExtension(f), Command = f, Source = source, Hive = hive, ApprovedKey = Approved + "StartupFolder", ValueName = n,
                        Enabled = IsEnabled(root, Approved + "StartupFolder", n), Kind = Classify(n, f),
                    });
                }
            }
            catch { }
        }
        FromFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "HKCU", "Autostart-Ordner (Benutzer)");
        FromFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "HKLM", "Autostart-Ordner (Alle)");
        return list;
    }

    private static bool IsEnabled(RegistryKey root, string key, string name)
    {
        try { using var k = root.OpenSubKey(key); return !(k?.GetValue(name) is byte[] b && b.Length > 0 && (b[0] & 1) == 1); }
        catch { return true; }
    }

    private static string Publisher(string cmd)
    {
        try
        {
            var exe = cmd.Trim();
            if (exe.StartsWith('"')) exe = exe[1..exe.IndexOf('"', 1)];
            else { var i = exe.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (i > 0) exe = exe[..(i + 4)]; }
            exe = Environment.ExpandEnvironmentVariables(exe);
            return File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).CompanyName ?? "" : "";
        }
        catch { return ""; }
    }
}
