using System.Diagnostics;
using ZeroOptimize.Analysis;
using ZeroOptimize.Core.Native;
using ZeroOptimize.Games;
using ZeroOptimize.Tweaks;

namespace ZeroOptimize.Monitoring;

public enum ProcCategory { System, Security, AntiCheat, Driver, Game, Launcher, Communication, Browser, Media, Updater, CloudSync, Tools, WebRuntime, WindowsApp, UserApp, Background, Self }

/// <summary>Einschaetzung: Required = nie anfassen, InUse = wird gerade benutzt, Optional = darf weg, wenn du es nicht brauchst, Unneeded = laeuft ohne Nutzen, Unknown = unbekannt.</summary>
public enum ProcVerdict { Required, InUse, Optional, Unneeded, Unknown }

/// <summary>Alle Prozesse einer Anwendung zusammengefasst (wie im Task-Manager: chrome.exe x 23 = eine Zeile).</summary>
public sealed class ProcGroup
{
    public string Name { get; init; } = "";
    public string Path { get; set; } = "";
    public List<int> Pids { get; } = new();
    public int Count => Pids.Count;
    public double Cpu { get; set; }
    public long Ram { get; set; }
    public double Disk { get; set; }
    public bool HasWindow { get; set; }
    public string Title { get; set; } = "";
    public int MinSession { get; set; } = int.MaxValue;
    public bool AnyProtected { get; set; }
    public ProcCategory Category { get; set; }
    public ProcVerdict Verdict { get; set; }
    public LText Reason { get; set; } = new("", "");
    /// <summary>Darf vom Nutzer manuell beendet werden (Benutzersitzung, nicht geschuetzt, keine System-/Sicherheits-/Treiber-/Anti-Cheat-Komponente).</summary>
    public bool CanEnd { get; set; }
}

public sealed class BgSnapshot
{
    public DateTime Time { get; set; } = DateTime.Now;
    public int Processes { get; set; }
    public double CpuPct { get; set; }
    public double RamUsedBytes { get; set; }
    public double RamTotalBytes { get; set; }
    public double BackgroundCpu { get; set; }
    public long BackgroundRam { get; set; }
    public int BackgroundApps { get; set; }
    public double RamPct => RamTotalBytes > 0 ? 100 * RamUsedBytes / RamTotalBytes : 0;
}

public sealed class ClosedApp
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool Relaunch { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
}

public sealed class BgState
{
    public int OptimizedTotal { get; set; }
    public DateTime? LastRun { get; set; }
    public BgSnapshot? Before { get; set; }
    public BgSnapshot? After { get; set; }
    public List<string> AppliedTweakIds { get; set; } = new();
    public List<ClosedApp> ClosedApps { get; set; } = new();
}

public enum OpportunityKind { CloseApp, Startup, Service, Setting }

public sealed class Opportunity : UI.Observable
{
    public OpportunityKind Kind { get; init; }
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Impact { get; init; } = "";
    public RiskLevel Risk { get; init; }
    public bool Preselected { get; init; }
    public bool NeedsAdmin { get; init; }
    public ProcGroup? Group { get; init; }
    public TweakDefinition? Tweak { get; init; }
    private bool _checked;
    public bool IsChecked { get => _checked; set => Set(ref _checked, value); }
    public string KindText => Loc.T("Bg.Kind." + Kind);
}

public sealed class BgExecResult
{
    public List<string> Done { get; } = new();
    public List<string> Failed { get; } = new();
    public List<string> Skipped { get; } = new();
    public BgSnapshot? Before { get; set; }
    public BgSnapshot? After { get; set; }
}

/// <summary>
/// Hintergrund-Optimierer: erkennt unnoetige Hintergrundprozesse, Autostarts, optionale Dienste und Hintergrund-Einstellungen.
/// Grundsaetze: nichts ohne Bestaetigung, nie System-/Sicherheits-/Treiber-/Anti-Cheat-Prozesse, jede dauerhafte Aenderung
/// laeuft ueber die Tweak-Engine (Sicherung + Rueckgaengig), geschlossene Apps werden protokolliert und koennen neu gestartet werden.
/// </summary>
public static class BackgroundOptimizer
{
    private static string StateFile => System.IO.Path.Combine(AppPaths.State, "background-optimizer.json");
    private static BgState? _state;
    public static BgState State => _state ??= JsonStore.Load(StateFile, () => new BgState());
    public static event Action? Changed;
    public static void Save() { JsonStore.Save(StateFile, State); Changed?.Invoke(); }

    // ------------------------------------------------------------------ Klassifizierung
    private static readonly string[] AntiCheat = { "vgc", "vgtray", "vgk", "easyanticheat", "easyanticheat_eos", "beservice", "beservices", "battleye", "faceit", "faceitservice", "eaanticheat.gameservicelauncher", "eaanticheat.installer", "esportal", "ricochet", "atvi-randgrid_sr" };
    private static readonly string[] SecurityNames =
    {
        "msmpeng", "nissrv", "securityhealthservice", "securityhealthsystray", "securityhealthhost", "mpdefendercoreservice", "smartscreen", "mssense", "sgrmbroker", "mpcmdrun",
        "avp", "avpui", "avgsvc", "avgui", "avastsvc", "avastui", "bdservicehost", "bdagent", "ekrn", "egui", "mbamservice", "mbamtray", "malwarebytes", "nortonsecurity", "ns", "nllauncher",
        "mcafee", "mfemms", "mfevtps", "mcshield", "sophos", "savservice", "fsorsp64", "gdscan", "avira.servicehost", "avguard", "kavfs", "psanhost", "pshost", "wrsa",
    };
    private static readonly string[] DriverNames =
    {
        "nvcontainer", "nvdisplay.container", "nvsphelper64", "nvidia web helper", "nvidia share", "nvidia overlay", "nvcplui", "nvidia app", "nvtelemetrycontainer",
        "amdrsserv", "radeonsoftware", "amdrssrcext", "atieclxx", "atiesrxx", "amdow", "amddvr", "cncmd", "igfxem", "igfxhk", "igfxtray", "igcctray", "intelcphdcpsvc", "onedriver",
        "rtkauduservice64", "rtkaudioservice64", "rtkngui64", "ravbg64", "realtekaudioconsole", "nahimicsvc64", "nahimicsvc32", "nahimic3", "dolbydax3api", "dax3api", "waves maxxaudio",
        "razer synapse service", "razer synapse 3", "razercentral", "razer central", "rzsdkservice", "rzchromastreamserver", "lghub", "lghub_agent", "lghub_updater", "lghub_system_tray", "logioptionsplus_agent", "logi_lamparray_service",
        "icue", "corsair.service", "corsairdeviceservice", "steelseriesgg", "steelseriesengine", "steelseriessonar", "armourycrate.service", "armourycrateservice", "asusoptimization", "atkexcomsvc", "lightingservice",
        "msi.centralserver", "msi_center", "mysticlight", "nzxt cam", "wootility", "hyperx ngenuity", "elgato.wavelink", "streamdeck", "synaptics", "syntpenh", "etdctrl", "wacomhost", "wtabletservicepro",
        "dptf", "esrv", "esrv_svc", "ipf_uf", "ipfsvc", "jhi_service", "lms", "rstmwservice", "iastordatamgrsvc", "thunderboltservice", "audiodg",
    };
    private static readonly (string[] names, ProcCategory cat)[] Known =
    {
        (new[] { "steam", "steamwebhelper", "steamservice", "epicgameslauncher", "epicwebhelper", "eadesktop", "eabackgroundservice", "ea app", "origin", "battle.net", "agent", "upc", "ubisoftconnect", "uplaywebcore",
                 "galaxyclient", "galaxyclient helper", "gogalaxy", "riotclientservices", "riotclientux", "riotclientuxrender", "riotclientcrashhandler", "xboxpcapp", "xboxapp", "gamingservices", "gamingservicesnet", "playnite.desktopapp", "rockstarservice", "launcher", "socialclubhelper" }, ProcCategory.Launcher),
        (new[] { "discord", "discordptb", "discordcanary", "teams", "ms-teams", "msteams", "slack", "skype", "whatsapp", "telegram", "signal", "zoom", "element", "ts3client_win64", "teamspeak", "mumble", "guilded", "vesktop", "discord_clips", "whatsapp.root" }, ProcCategory.Communication),
        (new[] { "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "librewolf", "waterfox", "arc", "zen" }, ProcCategory.Browser),
        (new[] { "msedgewebview2", "cefsharp.browsersubprocess", "qtwebengineprocess" }, ProcCategory.WebRuntime),
        (new[] { "spotify", "vlc", "musicbee", "foobar2000", "itunes", "applemusic", "deezer", "tidal", "amazon music", "wallpaper32", "wallpaper64", "lively", "rainmeter", "aimp", "winamp" }, ProcCategory.Media),
        (new[] { "onedrive", "dropbox", "googledrivefs", "icloud", "icloudservices", "iclouddrive", "megasync", "nextcloud", "owncloud", "pcloud", "boxsync", "box", "syncthing", "synologydrive" }, ProcCategory.CloudSync),
        (new[] { "obs64", "obs32", "overwolf", "overwolfbrowser", "medal", "medalencoder", "outplayed", "msiafterburner", "rtss", "rtsshooksloader64", "hwinfo64", "cpuz", "gpu-z", "powertoys", "powertoys.runner", "everything", "sharex",
                 "greenshot", "lightshot", "teamviewer", "teamviewer_service", "anydesk", "parsecd", "parsec", "notepad++", "code", "devenv", "qbittorrent", "utorrent", "steelseries moments", "geforce experience", "nvidia broadcast" }, ProcCategory.Tools),
        (new[] { "widgets", "widgetservice", "phoneexperiencehost", "yourphone", "gamebar", "gamebarftserver", "gamebarpresencewriter", "xboxgamebarwidgets", "cortana", "searchapp", "microsoft.photos", "photosapp",
                 "windowsterminal", "calculator", "calculatorapp", "msedge_proxy", "crossdeviceservice", "crossdeviceresume", "copilot", "m365copilot", "olk", "hxoutlook", "hxtsr", "video.ui", "microsoft.media.player" }, ProcCategory.WindowsApp),
    };

    private static bool IsUpdater(string n) =>
        n.Contains("update") || n.Contains("updater") || n is "armsvc" or "adobearm" or "jusched" or "jucheck" or "googlecrashhandler" or "googlecrashhandler64" or "ccxprocess"
        || n.Contains("crashhandler") || n.Contains("crashpad") || n.Contains("crashreporter") || n.EndsWith("_crash_handler") || n is "adobeipcbroker" or "adobe desktop service" or "acrotray" or "agsservice"
        || n is "officeclicktorun" or "sdxhelper" or "msoia" or "opera_autoupdate" or "brave_update" or "squirrel";

    private static volatile HashSet<string> _gameExes = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime _gameExesAt;

    /// <summary>Prozessnamen (ohne .exe) aller bekannten und erkannten Spiele. Thread-sicher (wird bei Aenderung ersetzt, nie veraendert).</summary>
    public static HashSet<string> KnownGameProcessNames()
    {
        if ((DateTime.Now - _gameExesAt).TotalMinutes > 5 || _gameExes.Count == 0)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in KnownGames.All) foreach (var e in k.Exes) set.Add(System.IO.Path.GetFileNameWithoutExtension(e));
            foreach (var g in GameScanner.Cached) if (!string.IsNullOrEmpty(g.ExeName)) set.Add(System.IO.Path.GetFileNameWithoutExtension(g.ExeName));
            set.Remove("javaw"); // Java-Programme sind nicht automatisch Minecraft (wird ueber den Fenstertitel geprueft)
            // Steam-Bibliotheken enthalten auch Werkzeuge (Wallpaper Engine, SteamVR, OBS ...) - diese sind keine Spiele
            foreach (var (names, _) in Known) foreach (var n in names) set.Remove(n);
            foreach (var n in new[] { "vrmonitor", "vrserver", "vrcompositor", "vrdashboard", "soundpad", "losslessscaling", "steamvr", "fpsmonitor", "voicemod" }) set.Remove(n);
            _gameExes = set;
            _gameExesAt = DateTime.Now;
        }
        return _gameExes;
    }

    public static bool IsGameProcess(string name, string title) =>
        KnownGameProcessNames().Contains(name) || (name.Equals("javaw", StringComparison.OrdinalIgnoreCase) && title.Contains("Minecraft", StringComparison.OrdinalIgnoreCase));

    public static ProcCategory Categorize(ProcGroup g)
    {
        var n = g.Name.ToLowerInvariant();
        if (n == "zerooptimize" || n.StartsWith("zerooptimize")) return ProcCategory.Self;
        if (AntiCheat.Contains(n) || n.Contains("anticheat") || n.Contains("vanguard")) return ProcCategory.AntiCheat;
        if (SecurityNames.Contains(n) || StartupManager.Classify(g.Name, "") == StartupKind.Security && !n.Contains("game")) return ProcCategory.Security;
        if (IsGameProcess(g.Name, g.Title)) return ProcCategory.Game;
        if (g.MinSession == 0) return ProcCategory.System;
        if (DriverNames.Contains(n) || n.StartsWith("nvidia") || n.StartsWith("rtk") || n.StartsWith("igfx") || n.StartsWith("amdrs")) return ProcCategory.Driver;
        foreach (var (names, cat) in Known) if (names.Contains(n)) return cat;
        if (IsUpdater(n)) return ProcCategory.Updater;
        var p = g.Path;
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (g.AnyProtected) return ProcCategory.System;
        if (!string.IsNullOrEmpty(p) && p.StartsWith(win, StringComparison.OrdinalIgnoreCase)) return ProcCategory.System;
        if (!string.IsNullOrEmpty(p) && p.Contains(@"\WindowsApps\Microsoft", StringComparison.OrdinalIgnoreCase)) return ProcCategory.WindowsApp;
        if (StartupManager.Classify(g.Name, p) == StartupKind.Hardware) return ProcCategory.Driver;
        if (string.IsNullOrEmpty(p)) return ProcCategory.System; // kein Zugriff auf den Pfad = erhoehter/geschuetzter Prozess
        return g.HasWindow ? ProcCategory.UserApp : ProcCategory.Background;
    }

    public static void Judge(ProcGroup g)
    {
        g.Category = Categorize(g);
        var hw = g.HasWindow;
        (g.Verdict, g.Reason) = g.Category switch
        {
            ProcCategory.Self => (ProcVerdict.Required, new LText("ZERO OPTIMIZE selbst.", "ZERO OPTIMIZE itself.")),
            ProcCategory.System => (ProcVerdict.Required, new LText("Windows-Systemprozess - wird nie beendet.", "Windows system process - never terminated.")),
            ProcCategory.Security => (ProcVerdict.Required, new LText("Sicherheitssoftware - wird nie beendet.", "Security software - never terminated.")),
            ProcCategory.AntiCheat => (ProcVerdict.Required, new LText("Anti-Cheat - wird nie angefasst.", "Anti-cheat - never touched.")),
            ProcCategory.Driver => (ProcVerdict.Required, new LText("Treiber-/Hardware-Komponente (Grafik, Audio, Peripherie) - nicht beenden.", "Driver/hardware component (graphics, audio, peripherals) - do not end.")),
            ProcCategory.Game => (ProcVerdict.InUse, new LText("Laufendes Spiel.", "Running game.")),
            ProcCategory.WebRuntime => (ProcVerdict.Required, new LText("Web-Laufzeit, die andere Apps (z. B. Widgets, Teams, Launcher) brauchen.", "Web runtime used by other apps (e.g. widgets, Teams, launchers).")),
            _ when hw => (ProcVerdict.InUse, new LText("Geöffnetes Fenster - wird gerade benutzt.", "Open window - currently in use.")),
            ProcCategory.Updater => (ProcVerdict.Unneeded, new LText("Updater/Fehlerbericht-Helfer: läuft nur für Updates und startet bei Bedarf von selbst neu.", "Updater/crash helper: only runs for updates and restarts on its own when needed.")),
            ProcCategory.Browser => (ProcVerdict.Unneeded, new LText("Browser läuft ohne offenes Fenster im Hintergrund weiter (Hintergrund-Modus).", "Browser keeps running in the background without an open window (background mode).")),
            ProcCategory.Launcher => (ProcVerdict.Optional, new LText("Spiele-Launcher im Hintergrund - nur nötig, wenn du gleich darüber spielst oder Downloads laufen.", "Game launcher in the background - only needed if you play through it soon or downloads are running.")),
            ProcCategory.Communication => (ProcVerdict.Optional, new LText("Chat/Voice im Tray - Schließen beendet Nachrichten und Voice-Chat.", "Chat/voice in the tray - closing ends messages and voice chat.")),
            ProcCategory.CloudSync => (ProcVerdict.Optional, new LText("Cloud-Synchronisierung - Schließen pausiert den Abgleich bis zum nächsten Start.", "Cloud sync - closing pauses syncing until next launch.")),
            ProcCategory.Media => (ProcVerdict.Optional, new LText("Medien-App im Hintergrund (Musik, Live-Hintergrund).", "Media app in the background (music, live wallpaper).")),
            ProcCategory.Tools => (ProcVerdict.Optional, new LText("Hilfsprogramm im Hintergrund (Aufnahme, Overlay, Fernwartung).", "Utility running in the background (recording, overlay, remote access).")),
            ProcCategory.WindowsApp => (ProcVerdict.Optional, new LText("Windows-App im Hintergrund (z. B. Widgets, Smartphone-Link) - dauerhaft besser über die Einstellung abschalten.", "Windows app in the background (e.g. widgets, Phone Link) - better switched off via the setting.")),
            _ => (ProcVerdict.Unknown, new LText("Unbekannter Hintergrundprozess - nur beenden, wenn du ihn kennst.", "Unknown background process - only end it if you know it.")),
        };
        g.CanEnd = g.MinSession != 0 && !g.AnyProtected && g.Category is not (ProcCategory.System or ProcCategory.Security or ProcCategory.AntiCheat or ProcCategory.Driver or ProcCategory.Self or ProcCategory.WebRuntime or ProcCategory.Game);
    }

    public static List<ProcGroup> Group(IEnumerable<ProcInfo> list)
    {
        var groups = new List<ProcGroup>();
        foreach (var grp in list.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            var g = new ProcGroup { Name = grp.Key };
            foreach (var p in grp)
            {
                g.Pids.Add(p.Pid);
                if (!double.IsNaN(p.CpuPct)) g.Cpu += p.CpuPct;
                g.Ram += p.RamBytes;
                if (!double.IsNaN(p.DiskBps)) g.Disk += p.DiskBps;
                if (p.Status is ProcStatus.App or ProcStatus.NotResponding) { g.HasWindow = true; if (g.Title == "") g.Title = p.WindowTitle; }
                g.MinSession = Math.Min(g.MinSession, p.SessionId);
                g.AnyProtected |= p.Protected;
                if (g.Path == "" && p.Path != "") g.Path = p.Path;
            }
            Judge(g);
            groups.Add(g);
        }
        // Laeuft ein Spiel, bleiben alle Launcher geschuetzt (Steam, Epic, Riot & Co. halten oft die Verbindung zum Spiel)
        if (groups.Any(g => g.Category == ProcCategory.Game))
            foreach (var g in groups.Where(g => g.Category == ProcCategory.Launcher)) ProtectLauncher(g);
        return groups;
    }

    private static void ProtectLauncher(ProcGroup g)
    {
        g.Verdict = ProcVerdict.InUse;
        g.Reason = new LText("Launcher eines laufenden Spiels – wird nicht angefasst, solange gespielt wird.", "Launcher of a running game – not touched while you play.");
        g.CanEnd = false;
    }

    /// <summary>True, wenn gerade ein bekanntes/erkanntes Spiel laeuft (nur Prozessnamen).</summary>
    public static bool AnyGameRunning()
    {
        var names = KnownGameProcessNames();
        foreach (var p in Process.GetProcesses())
            using (p) { try { if (names.Contains(p.ProcessName)) return true; } catch { } }
        return false;
    }

    // ------------------------------------------------------------------ Messen
    /// <summary>Zwei Messpunkte im Abstand von ~1,2 s (CPU und Datentraeger brauchen eine Differenz).</summary>
    public static Task<(List<ProcGroup> groups, BgSnapshot snap)> SampleAsync() => Task.Run(async () =>
    {
        ProcessMonitor.Sample();
        var cpu0 = SystemCpu();
        await Task.Delay(1200);
        var list = ProcessMonitor.Sample();
        var cpu = SystemCpu(cpu0);
        var groups = Group(list);
        return (groups, Snapshot(groups, list.Count, cpu));
    });

    /// <summary>Gesamt-CPU-Auslastung zwischen zwei Aufrufen (wie der Task-Manager, ueber GetSystemTimes).</summary>
    public sealed class CpuMeter
    {
        private (long idle, long total) _prev = SystemCpu();
        public double Next() { var v = SystemCpu(_prev); _prev = SystemCpu(); return v; }
    }

    private static (long idle, long total) SystemCpu()
    {
        Win32.GetSystemTimes(out var idle, out var kernel, out var user);
        return (idle, kernel + user);
    }

    private static double SystemCpu((long idle, long total) a)
    {
        var b = SystemCpu();
        var dt = b.total - a.total; var di = b.idle - a.idle;
        return dt > 0 ? Math.Clamp(100.0 * (dt - di) / dt, 0, 100) : double.NaN;
    }

    public static BgSnapshot Snapshot(List<ProcGroup> groups, int processCount, double cpu)
    {
        var m = new Win32.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Win32.MEMORYSTATUSEX>() };
        Win32.GlobalMemoryStatusEx(ref m);
        var bg = groups.Where(g => !g.HasWindow && g.Category is not (ProcCategory.Game or ProcCategory.Self)).ToList();
        return new BgSnapshot
        {
            Processes = processCount, CpuPct = double.IsNaN(cpu) ? groups.Sum(g => g.Cpu) : cpu,
            RamTotalBytes = m.ullTotalPhys, RamUsedBytes = m.ullTotalPhys - m.ullAvailPhys,
            BackgroundCpu = bg.Sum(g => g.Cpu), BackgroundRam = bg.Where(g => g.MinSession != 0).Sum(g => g.Ram),
            BackgroundApps = bg.Count(g => g.MinSession != 0 && g.Category is not (ProcCategory.System or ProcCategory.Driver or ProcCategory.Security or ProcCategory.AntiCheat or ProcCategory.WebRuntime)),
        };
    }

    // ------------------------------------------------------------------ Analyse
    /// <summary>Hintergrund-relevante Einstellungen und Dienste aus dem Tweak-Katalog (alle mit Sicherung und Rueckgaengig).</summary>
    public static readonly string[] BackgroundTweakIds =
    {
        "win.bgapps", "win.widgets", "win.edge.background", "win.suggestions", "win.search.web", "win.startupdelay", "win.maint.wake", "win.telemetry.min",
        "priv.activity", "priv.adid", "priv.tailored", "priv.feedback",
        "win.svc.diagtrack", "win.svc.mapsbroker", "win.svc.fax", "win.svc.sysmain", "win.svc.wsearch", "win.svc.spooler",
    };

    public static async Task<List<Opportunity>> AnalyzeAsync(List<ProcGroup> groups)
    {
        var list = new List<Opportunity>();
    
        // 1) Prozesse
        foreach (var g in groups.Where(g => g.CanEnd && !g.HasWindow).OrderByDescending(g => g.Ram))
        {
            var heavy = g.Cpu >= 5 || g.Ram >= 400L * 1024 * 1024 || g.Disk >= 5 * 1024 * 1024;
            bool include; bool pre;
            switch (g.Verdict)
            {
                case ProcVerdict.Unneeded: include = true; pre = true; break;
                case ProcVerdict.Optional: include = heavy || g.Ram >= 120L * 1024 * 1024 || g.Cpu >= 1; pre = false; break;
                case ProcVerdict.Unknown: include = g.Cpu >= 10 || g.Ram >= 800L * 1024 * 1024; pre = false; break;
                default: include = false; pre = false; break;
            }
            if (!include) continue;
            var impact = $"{Fmt.Bytes(g.Ram)} RAM" + (g.Cpu >= 0.5 ? $" · {g.Cpu:0.#} % CPU" : "") + (g.Disk >= 256 * 1024 ? $" · {Fmt.Bytes((long)g.Disk)}/s" : "");
            list.Add(new Opportunity
            {
                Kind = OpportunityKind.CloseApp, Key = "proc:" + g.Name, Group = g, Preselected = pre, IsChecked = pre,
                Title = Loc.F("Bg.CloseTitle", g.Name + (g.Count > 1 ? $" ({g.Count})" : "")),
                Detail = g.Reason.ToString() + (heavy ? " " + Loc.T("Bg.HighLoad") : ""),
                Impact = impact, Risk = g.Verdict == ProcVerdict.Unknown ? RiskLevel.Medium : RiskLevel.Low,
            });
        }

        // 2) Einstellungen, Dienste, Autostarts aus der Tweak-Engine (Status wird frisch berechnet)
        var ctx = SystemContext.Current ?? await SystemContext.BuildAsync();
        var engine = TweakEngine.Instance;
        var defs = engine.Definitions.Where(d => BackgroundTweakIds.Contains(d.Id) || d.Id.StartsWith("startup:")).ToList();
        var tweakOps = await Task.Run(() =>
        {
            var res = new List<Opportunity>();
            foreach (var d in defs)
            {
                TweakStatusInfo st;
                try { st = engine.ComputeStatus(d, ctx); } catch { continue; }
                if (st.Status is not (TweakStatus.NotApplied or TweakStatus.Partial)) continue;
                if (st.Compat.Level == CompatLevel.Incompatible || st.Rec.Level == RecLevel.NotRecommended || d.Risk == RiskLevel.High) continue;
                var admin = d.RequiresAdmin && !Elevation.IsElevated;
                var kind = d.Id.StartsWith("startup:") ? OpportunityKind.Startup : d.Id.StartsWith("win.svc.") ? OpportunityKind.Service : OpportunityKind.Setting;
                var pre = st.Rec.Level == RecLevel.Recommended && d.Risk == RiskLevel.Low && !admin;
                res.Add(new Opportunity
                {
                    Kind = kind, Key = d.Id, Tweak = d, Preselected = pre, IsChecked = pre, NeedsAdmin = admin, Risk = d.Risk,
                    Title = d.Name.ToString(), Detail = d.Benefit.ToString() + (string.IsNullOrEmpty(st.Rec.Reason.ToString()) ? "" : " " + st.Rec.Reason.ToString()),
                    Impact = kind == OpportunityKind.Startup ? Loc.T("Bg.ImpactStartup") : kind == OpportunityKind.Service ? Loc.T("Bg.ImpactService") : Loc.T("Bg.ImpactSetting"),
                });
            }
            return res;
        });
        list.AddRange(tweakOps.OrderByDescending(o => o.Preselected).ThenBy(o => o.Kind));
        return list;
    }

    // ------------------------------------------------------------------ Ausfuehren
    public static async Task<BgExecResult> ExecuteAsync(IReadOnlyList<Opportunity> selected, BgSnapshot before, bool restorePoint)
    {
        var r = new BgExecResult { Before = before };
        var state = State;
    
        // 1) Prozesse schliessen (bei jedem Prozess unmittelbar vorher erneut gepruefen)
        foreach (var o in selected.Where(o => o.Kind == OpportunityKind.CloseApp && o.Group != null))
        {
            var g = o.Group!;
            var (ok, msg, path) = await Task.Run(() => CloseGroup(g.Name));
            if (ok)
            {
                r.Done.Add(o.Title);
                var relaunch = g.Category is ProcCategory.Communication or ProcCategory.Launcher or ProcCategory.CloudSync or ProcCategory.Media or ProcCategory.Tools;
                state.ClosedApps.RemoveAll(c => c.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase));
                state.ClosedApps.Add(new ClosedApp { Name = g.Name, Path = path ?? g.Path, Relaunch = relaunch && File.Exists(path ?? g.Path) });
                JsonStore.AppendLine(AppPaths.ChangeLogFile, new ChangeLogEntry { Action = "ProcessClosed", Name = g.Name, Detail = g.Reason.ToString(), User = Auth.AuthService.Current?.DisplayName ?? "" });
            }
            else if (msg == "skip") r.Skipped.Add(o.Title);
            else r.Failed.Add($"{o.Title}: {msg}");
        }

        // 2) Dauerhafte Aenderungen ueber die Tweak-Engine (Sicherung, Protokoll, Rueckgaengig)
        var defs = selected.Where(o => o.Tweak != null).Select(o => o.Tweak!).ToList();
        if (defs.Count > 0)
        {
            await Views.Pages.TweakUi.ApplyManyAsync(defs, preconfirmedRestorePoint: restorePoint);
            foreach (var d in defs)
            {
                if (TweakEngine.Instance.RecordFor(d.Id) != null)
                {
                    r.Done.Add(d.Name.ToString());
                    if (!state.AppliedTweakIds.Contains(d.Id)) state.AppliedTweakIds.Add(d.Id);
                }
                else r.Failed.Add(d.Name.ToString());
            }
        }

        await Task.Delay(2500); // Speicher wird erst nach kurzer Zeit freigegeben
        var after = await SampleAsync();
        r.After = after.snap;
        state.OptimizedTotal += r.Done.Count;
        state.LastRun = DateTime.Now; state.Before = before; state.After = after.snap;
        Save();
        Log.Info($"Hintergrund-Optimierung: {r.Done.Count} erledigt, {r.Failed.Count} fehlgeschlagen, {r.Skipped.Count} uebersprungen.");
        return r;
    }

    /// <summary>Schliesst alle Prozesse einer App in der Benutzersitzung: erst hoeflich (Fenster schliessen), dann beenden. Geschuetzte Prozesse werden uebersprungen.</summary>
    public static (bool ok, string message, string? path) CloseGroup(string name)
    {
        var session = Process.GetCurrentProcess().SessionId;
        var procs = Process.GetProcessesByName(name);
        if (procs.Length == 0) return (true, "", null);
        string? path = null; int closed = 0; string? err = null;
        // Sicherheitspruefung erneut mit aktuellem Zustand
        var g = new ProcGroup { Name = name, MinSession = procs.Min(p => SafeSession(p)), AnyProtected = ProcessMonitor.ProtectedNames.Contains(name) };
        try { g.Path = procs[0].MainModule?.FileName ?? ""; } catch { }
        Judge(g);
        if (g.Category == ProcCategory.Launcher && AnyGameRunning()) ProtectLauncher(g);
        if (!g.CanEnd || g.Verdict == ProcVerdict.Required) { foreach (var p in procs) p.Dispose(); return (false, "skip", null); }
        foreach (var p in procs)
        {
            using (p)
            {
                try
                {
                    if (SafeSession(p) != session) continue;
                    try { path ??= p.MainModule?.FileName; } catch { }
                    if (p.MainWindowHandle != IntPtr.Zero && p.CloseMainWindow() && p.WaitForExit(3000)) { closed++; continue; }
                    if (!p.HasExited) { p.Kill(); p.WaitForExit(2000); }
                    closed++;
                }
                catch (InvalidOperationException) { closed++; } // bereits beendet
                catch (Exception ex) { err = ex.Message; }
            }
        }
        if (closed > 0) Log.Info($"Hintergrund-Optimierer: {name} geschlossen ({closed} Prozesse).");
        return closed > 0 || err == null ? (true, "", path) : (false, err ?? "", path);
    }

    private static int SafeSession(Process p) { try { return p.SessionId; } catch { return 0; } }

    // ------------------------------------------------------------------ Wiederherstellen
    public static bool HasChanges => State.AppliedTweakIds.Any(id => TweakEngine.Instance.RecordFor(id) != null) || State.ClosedApps.Any(c => c.Relaunch);

    public static async Task<(int reverted, int relaunched)> RestoreAsync(bool relaunchApps)
    {
        var state = State;
        int reverted = 0, relaunched = 0;
        foreach (var id in state.AppliedTweakIds.ToList())
        {
            var rec = TweakEngine.Instance.RecordFor(id);
            if (rec == null) { state.AppliedTweakIds.Remove(id); continue; }
            if (await Views.Pages.TweakUi.RevertAsync(rec)) { reverted++; state.AppliedTweakIds.Remove(id); }
        }
        if (relaunchApps)
        {
            foreach (var app in state.ClosedApps.Where(a => a.Relaunch && File.Exists(a.Path)))
            {
                if (Process.GetProcessesByName(app.Name).Length > 0) continue;
                try
                {
                    // Tray-Apps moeglichst minimiert starten (viele verstehen --minimized / --start-minimized nicht, daher ohne Argumente)
                    Process.Start(new ProcessStartInfo(app.Path) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(app.Path) });
                    relaunched++;
                }
                catch (Exception ex) { Log.Warn($"{app.Name} nicht neu gestartet: {ex.Message}"); }
            }
        }
        state.ClosedApps.Clear();
        Save();
        return (reverted, relaunched);
    }
}
