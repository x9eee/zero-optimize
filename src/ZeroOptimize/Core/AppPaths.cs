namespace ZeroOptimize.Core;

/// <summary>
/// Zentrale Pfadverwaltung. Standard: %LOCALAPPDATA%\ZeroOptimize.
/// Portabler Modus: liegt eine Datei "zero.portable" neben der EXE, werden alle Daten in .\ZeroData gespeichert.
/// </summary>
public static class AppPaths
{
    public static string ExeDir { get; } = AppContext.BaseDirectory.TrimEnd('\\', '/');
    public static string ExePath { get; } = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "ZeroOptimize.exe");
    public static bool Portable { get; private set; }
    public static string DataDir { get; private set; } = "";

    public static string Logs => Path.Combine(DataDir, "logs");
    public static string Backups => Path.Combine(DataDir, "backups");
    public static string State => Path.Combine(DataDir, "state");
    public static string Profiles => Path.Combine(DataDir, "profiles");
    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string TweakStateFile => Path.Combine(State, "tweaks.json");
    public static string JournalFile => Path.Combine(State, "pending-journal.json");
    public static string ChangeLogFile => Path.Combine(State, "changelog.jsonl");
    public static string BenchmarkFile => Path.Combine(State, "benchmarks.json");
    public static string GamesFile => Path.Combine(State, "games.json");
    public static string GameSessionJournal => Path.Combine(State, "gamemode-session.json");
    public static string AnalysisFile => Path.Combine(State, "last-analysis.json");

    public static void Init()
    {
        Portable = File.Exists(Path.Combine(ExeDir, "zero.portable"));
        DataDir = Portable
            ? Path.Combine(ExeDir, "ZeroData")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZeroOptimize");
        foreach (var d in new[] { DataDir, Logs, Backups, State, Profiles })
            Directory.CreateDirectory(d);
    }

    public static string NewBackupFolder(string tag)
    {
        var safe = new string(tag.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '.' ? c : '_').ToArray());
        var dir = Path.Combine(Backups, $"{DateTime.Now:yyyyMMdd-HHmmss}_{safe}");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
