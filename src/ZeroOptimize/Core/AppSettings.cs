namespace ZeroOptimize.Core;

public enum BackgroundMode { Animated, Static, Particles, Off }
public enum OverlayPosition { TopLeft, TopCenter, TopRight, MiddleLeft, Center, MiddleRight, BottomLeft, BottomCenter, BottomRight }
public enum OverlayStyle { Clean, Glass, Box, Minimal, Neon }
public enum RestorePointPolicy { Always, MajorChanges, Never }
public enum BenchmarkDuration { Short, Standard, Thorough }

public sealed class OverlaySettings
{
    public bool Enabled { get; set; }
    public OverlayPosition Position { get; set; } = OverlayPosition.TopLeft;
    public OverlayStyle Style { get; set; } = OverlayStyle.Glass;
    public double FontSize { get; set; } = 14;
    public double Opacity { get; set; } = 0.92;
    public string Color { get; set; } = "#FFFFFF";
    public string AccentColor { get; set; } = "#7C5CFF";
    public double Margin { get; set; } = 16;
    public double Padding { get; set; } = 10;
    public bool Horizontal { get; set; }
    public bool ShowFps { get; set; } = true;
    public bool ShowFrameTime { get; set; }
    public bool ShowCpu { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowCpuTemp { get; set; } = true;
    public bool ShowGpuTemp { get; set; } = true;
    public bool ShowRam { get; set; } = true;
    public bool ShowVram { get; set; } = true;
    public bool ShowPing { get; set; }
    public bool ShowClock { get; set; }
    public string PingHost { get; set; } = "1.1.1.1";
    public string Hotkey { get; set; } = "Ctrl+Shift+F10";
}

public sealed class AppSettings
{
    // Darstellung
    public string Theme { get; set; } = "DefaultDark";
    public string CustomAccent { get; set; } = "#7C5CFF";
    public string CustomAccent2 { get; set; } = "#23D5FF";
    public string CustomBackground { get; set; } = "#07090D";
    public string LogoColor { get; set; } = "Theme";
    public string CustomLogoColor { get; set; } = "#7C5CFF";
    public BackgroundMode Background { get; set; } = BackgroundMode.Animated;
    public bool ReduceAnimations { get; set; }
    /// <summary>Zuletzt angewendetes Performance-Profil (nur Anzeige).</summary>
    public string LastPreset { get; set; } = "";

    // Allgemein
    public string Language { get; set; } = "de";
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool RunInBackground { get; set; }
    public bool MinimizeToTray { get; set; }
    public bool CheckForUpdates { get; set; }
    public string UpdateRepository { get; set; } = UpdateChecker.DefaultRepository;
    /// <summary>Zuletzt gestartete Version (fuer die Meldung "Update erfolgreich").</summary>
    public string LastRunVersion { get; set; } = "";
    public bool AutoAnalysis { get; set; } = true;
    public bool Notifications { get; set; } = true;
    public RestorePointPolicy RestorePoints { get; set; } = RestorePointPolicy.MajorChanges;
    public bool ConfirmMajorChanges { get; set; } = true;

    // Benchmark
    public BenchmarkDuration BenchmarkDuration { get; set; } = BenchmarkDuration.Standard;
    public bool BenchmarkGpu { get; set; } = true;
    public bool BenchmarkDisk { get; set; } = true;
    public string BenchmarkPingHost { get; set; } = "1.1.1.1";

    // Admin
    public bool AllowHighRiskForUsers { get; set; }
    public string AdminDisplayName { get; set; } = "Administrator";

    // Overlay & Game Mode
    public OverlaySettings Overlay { get; set; } = new();
    public List<string> GameModeCloseApps { get; set; } = new();
    public bool GameModePowerPlan { get; set; } = true;
    public bool GameModePriority { get; set; } = true;
    public bool GameModePauseNotifications { get; set; } = true;
    public bool GameModeRelaunchApps { get; set; } = true;
    public bool GameModeShowOverlay { get; set; }
    /// <summary>Unnoetige Hintergrundprozesse waehrend des Spiels voruebergehend niedriger priorisieren.</summary>
    public bool GameModeLowerBackground { get; set; } = true;
    /// <summary>Gaming-Modus automatisch aktivieren, sobald ein erkanntes Spiel startet.</summary>
    public bool GameModeAuto { get; set; }

    // Login-Komfort
    public bool RememberLicense { get; set; }
    /// <summary>Angemeldet bleiben (Lizenz und Admin).</summary>
    public bool KeepSignedIn { get; set; }
    /// <summary>Zuletzt gesehene Version (fuer den Neuigkeiten-Dialog).</summary>
    public string LastSeenVersion { get; set; } = "";
    /// <summary>Gewaehltes mitgeliefertes Cover je Kachel (Index).</summary>
    public Dictionary<string, int> CoverChoice { get; set; } = new();

    public static AppSettings Current { get; private set; } = new();
    public static event Action? Changed;

    public static void Load() => Current = JsonStore.Load(AppPaths.SettingsFile, () => new AppSettings());

    public static void Save()
    {
        try { JsonStore.Save(AppPaths.SettingsFile, Current); }
        catch (Exception ex) { Log.Error("Einstellungen konnten nicht gespeichert werden", ex); }
        Changed?.Invoke();
    }
}
