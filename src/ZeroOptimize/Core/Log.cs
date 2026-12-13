using System.Collections.Concurrent;

namespace ZeroOptimize.Core;

public enum LogLevel { Debug, Info, Warn, Error }

public sealed record LogEntry(DateTime Time, LogLevel Level, string Message);

/// <summary>Einfacher, threadsicherer Datei-Logger (taegliche Datei, 14 Tage Aufbewahrung).</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static readonly ConcurrentQueue<LogEntry> Recent = new();
    public static event Action<LogEntry>? Written;

    public static IReadOnlyList<LogEntry> RecentEntries => Recent.ToArray();

    public static void Info(string msg) => Write(LogLevel.Info, msg);
    public static void Warn(string msg) => Write(LogLevel.Warn, msg);
    public static void Debug(string msg) => Write(LogLevel.Debug, msg);
    public static void Error(string msg, Exception? ex = null) =>
        Write(LogLevel.Error, ex == null ? msg : $"{msg} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");

    public static string CurrentFile => Path.Combine(AppPaths.Logs, $"zero-{DateTime.Now:yyyyMMdd}.log");

    private static void Write(LogLevel level, string msg)
    {
        var e = new LogEntry(DateTime.Now, level, msg);
        Recent.Enqueue(e);
        while (Recent.Count > 600 && Recent.TryDequeue(out _)) { }
        try
        {
            if (string.IsNullOrEmpty(AppPaths.DataDir)) return;
            lock (Gate)
                File.AppendAllText(CurrentFile, $"{e.Time:HH:mm:ss.fff} [{level.ToString().ToUpperInvariant(),-5}] {msg}{Environment.NewLine}");
        }
        catch { /* Logging darf niemals die App beenden */ }
        try { Written?.Invoke(e); } catch { }
    }

    public static void Cleanup()
    {
        try
        {
            foreach (var f in Directory.GetFiles(AppPaths.Logs, "zero-*.log"))
                if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-14)) File.Delete(f);
        }
        catch { }
    }
}
