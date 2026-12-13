using System.Net.Http;
using System.Text.Json;
using Microsoft.Win32;

namespace ZeroOptimize.Core;

/// <summary>Optionale Update-Pruefung gegen GitHub Releases (standardmaessig AUS, keine erzwungene Online-Verbindung, kein Auto-Download).</summary>
public static class UpdateChecker
{
    public sealed record UpdateInfo(string Version, string Url, string Name);

    public static Version Current => typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(1, 0, 0);

    public static async Task<UpdateInfo?> CheckAsync()
    {
        var repo = AppSettings.Current.UpdateRepository.Trim().Trim('/');
        if (string.IsNullOrEmpty(repo) || !System.Text.RegularExpressions.Regex.IsMatch(repo, @"^[\w.-]+/[\w.-]+$")) return null;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ZeroOptimize/" + Current);
            var json = await http.GetStringAsync($"https://api.github.com/repos/{repo}/releases/latest");
            var r = JsonDocument.Parse(json).RootElement;
            var tag = r.GetProperty("tag_name").GetString() ?? "";
            if (Version.TryParse(tag.TrimStart('v', 'V'), out var v) && v > Current)
                return new UpdateInfo(tag, r.GetProperty("html_url").GetString() ?? $"https://github.com/{repo}/releases", r.TryGetProperty("name", out var n) ? n.GetString() ?? tag : tag);
        }
        catch (Exception ex) { Log.Info("Update-Pruefung nicht moeglich: " + ex.Message); }
        return null;
    }
}

/// <summary>"Mit Windows starten" ueber den Run-Schluessel des Benutzers (keine Adminrechte, kein Dienst).</summary>
public static class Autostart
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "ZeroOptimize";

    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        return k?.GetValue(Name) != null;
    }

    public static void Set(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key, true);
            if (on) k.SetValue(Name, $"\"{AppPaths.ExePath}\" --minimized");
            else k.DeleteValue(Name, false);
        }
        catch (Exception ex) { Log.Warn("Autostart konnte nicht gesetzt werden: " + ex.Message); }
    }
}

/// <summary>Wartung: Analyse und Bereinigung temporaerer Dateien (nicht umkehrbar - nur nach Bestaetigung).</summary>
public static class Maintenance
{
    public static IEnumerable<string> TempFolders()
    {
        yield return Path.GetTempPath();
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(local, "CrashDumps");
        yield return Path.Combine(local, @"D3DSCache"); // DirectX-Shadercache: wird von Windows neu erzeugt
    }

    public static (long bytes, int files) Measure()
    {
        long b = 0; int n = 0;
        foreach (var dir in TempFolders().Where(Directory.Exists))
        {
            try
            {
                foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
                {
                    if (f.LastWriteTime > DateTime.Now.AddHours(-24)) continue;
                    b += f.Length; n++;
                }
            }
            catch { }
        }
        return (b, n);
    }

    /// <summary>Loescht nur Dateien, die aelter als 24 h und nicht gesperrt sind.</summary>
    public static (long bytes, int files) Clean()
    {
        long b = 0; int n = 0;
        foreach (var dir in TempFolders().Where(Directory.Exists))
        {
            try
            {
                foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
                {
                    if (f.LastWriteTime > DateTime.Now.AddHours(-24)) continue;
                    try { var len = f.Length; f.Delete(); b += len; n++; } catch { }
                }
                foreach (var d in new DirectoryInfo(dir).EnumerateDirectories("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).OrderByDescending(d => d.FullName.Length))
                {
                    try { if (!d.EnumerateFileSystemInfos().Any()) d.Delete(); } catch { }
                }
            }
            catch { }
        }
        Log.Info($"Temp-Bereinigung: {n} Dateien, {Fmt.Bytes(b)} entfernt.");
        JsonStore.AppendLine(AppPaths.ChangeLogFile, new Tweaks.ChangeLogEntry { Action = "Cleanup", Name = "Temporäre Dateien", Detail = $"{n} Dateien, {Fmt.Bytes(b)}", User = Auth.AuthService.Current?.DisplayName ?? "" });
        return (b, n);
    }
}
