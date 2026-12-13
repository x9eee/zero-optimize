using System.Management;

namespace ZeroOptimize.Tweaks;

/// <summary>
/// Harte Sicherheitsgrenzen. Diese Ziele werden von ZERO OPTIMIZE nie veraendert - unabhaengig von Rolle oder Katalog:
/// Windows Defender, Firewall, Sicherheitscenter, Updates, Kerndienste, Anti-Cheat-Systeme.
/// </summary>
public static class SafetyGuard
{
    private static readonly HashSet<string> ProtectedServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "WinDefend", "WdNisSvc", "WdNisDrv", "WdFilter", "WdBoot", "Sense", "SecurityHealthService", "wscsvc", "mpssvc", "BFE", "MpsSvc",
        "EventLog", "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "Winmgmt", "CryptSvc", "TrustedInstaller", "wuauserv", "UsoSvc", "WaaSMedicSvc",
        "BITS", "Schedule", "ProfSvc", "Power", "PlugPlay", "AudioSrv", "AudioEndpointBuilder", "Dhcp", "Dnscache", "nsi", "NlaSvc", "netprofm",
        "Netman", "WlanSvc", "SamSs", "LanmanWorkstation", "gpsvc", "Themes", "UserManager", "StateRepository", "AppXSvc", "ClipSVC", "WpnService",
        "vgc", "vgk", "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "FACEIT", "PunkBuster", "EAAntiCheatService", "GameInput Service",
        "XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc", "BthServ", "bthserv", "DeviceInstall", "DsmSvc", "KeyIso", "VaultSvc", "WebClient",
    };

    private static readonly string[] ProtectedRegistryFragments =
    {
        @"\Windows Defender", @"\WindowsFirewall", @"\SharedAccess\Parameters\FirewallPolicy", @"\Policies\Microsoft\Windows Defender",
        @"\Microsoft\Windows\CurrentVersion\Policies\System\EnableLUA", @"\Control\Lsa", @"\SecurityProviders", @"\Services\vgk", @"\Services\vgc",
        @"\Services\EasyAntiCheat", @"\Services\BEService", @"\WindowsUpdate\AU", @"\Control\DeviceGuard", @"\CI\Config",
    };

    public static bool ServiceAllowed(string name) => !ProtectedServices.Contains(name);

    public static bool RegistryAllowed(string key) => !ProtectedRegistryFragments.Any(f => ("\\" + key).Contains(f, StringComparison.OrdinalIgnoreCase));

    /// <summary>Prueft alle Aktionen einer Tweak-Definition gegen die Schutzlisten.</summary>
    public static string? Validate(TweakDefinition def)
    {
        foreach (var a in def.Actions)
        {
            if (a is Actions.ServiceStartAction && !ServiceAllowed(a.P.GetValueOrDefault("service") ?? "")) return "Safety.ProtectedService";
            if (a.P.TryGetValue("key", out var key) && a.Kind.StartsWith("reg") && !RegistryAllowed(key)) return "Safety.ProtectedRegistry";
        }
        return null;
    }
}

/// <summary>Systemwiederherstellungspunkte als zusaetzliche Schutzebene (sofern der Computerschutz aktiv ist).</summary>
public static class RestorePointService
{
    public sealed record Result(bool Ok, string MessageKey, DateTime? LastPoint = null);

    public static Task<Result> CreateAsync(string description) => Task.Run(() =>
    {
        if (!Elevation.IsElevated) return new Result(false, "Restore.NeedsAdmin");
        try
        {
            var last = LastRestorePoint();
            if (last.HasValue && (DateTime.Now - last.Value).TotalHours < 24)
                return new Result(true, "Restore.Recent", last);
            using var cls = new ManagementClass(new ManagementScope(@"\\.\root\default"), new ManagementPath("SystemRestore"), null);
            using var inParams = cls.GetMethodParameters("CreateRestorePoint");
            inParams["Description"] = description.Length > 60 ? description[..60] : description;
            inParams["RestorePointType"] = 12; // MODIFY_SETTINGS
            inParams["EventType"] = 100;       // BEGIN_SYSTEM_CHANGE
            using var outParams = cls.InvokeMethod("CreateRestorePoint", inParams, null);
            var rc = Convert.ToUInt32(outParams?["ReturnValue"] ?? 1u);
            if (rc == 0)
            {
                Log.Info("Wiederherstellungspunkt erstellt: " + description);
                JsonStore.AppendLine(AppPaths.ChangeLogFile, new ChangeLogEntry { Action = "RestorePoint", Name = description, User = Auth.AuthService.Current?.DisplayName ?? "" });
                return new Result(true, "Restore.Created", DateTime.Now);
            }
            Log.Warn("CreateRestorePoint Rueckgabe " + rc);
            return new Result(false, rc == 1058 ? "Restore.Disabled" : "Restore.Failed");
        }
        catch (Exception ex)
        {
            Log.Warn("Wiederherstellungspunkt nicht moeglich: " + ex.Message);
            return new Result(false, "Restore.Disabled");
        }
    });

    public static DateTime? LastRestorePoint()
    {
        try
        {
            using var s = new ManagementObjectSearcher(@"root\default", "SELECT CreationTime FROM SystemRestore");
            DateTime? last = null;
            foreach (var o in s.Get())
            {
                var t = ManagementDateTimeConverter.ToDateTime(o["CreationTime"]?.ToString() ?? "");
                if (last == null || t > last) last = t;
            }
            return last;
        }
        catch { return null; }
    }
}
