using System.Net.Http;
using System.Text.Json;
using Microsoft.Win32;

namespace ZeroOptimize.Core;

/// <summary>
/// Update-Pruefung gegen GitHub Releases. Nur nach Klick oder (optional) beim Start - keine erzwungene Online-Verbindung.
/// Installiert wird nur nach Bestaetigung: Setup herunterladen, Groesse und SHA-256 pruefen, Setup starten, ZERO neu starten.
/// </summary>
public static class UpdateChecker
{
    public const string DefaultRepository = "x9eee/zero-optimize";
    public const string InstallerAppId = "{D352ABE5-0288-4670-8371-76B9AC87B1DB}";

    public enum State { UpToDate, Available, NoRelease, Error }

    public sealed record UpdateInfo(State State, string Version, string Url, string Name, string? AssetUrl = null, long AssetSize = 0, string? Sha256 = null, string? Error = null);

    public static Version Current => typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(1, 0, 0);

    public static string Repository
    {
        get
        {
            var r = AppSettings.Current.UpdateRepository.Trim().Trim('/');
            if (r.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) r = r[19..].Trim('/');
            return System.Text.RegularExpressions.Regex.IsMatch(r, @"^[\w.-]+/[\w.-]+$") ? r : DefaultRepository;
        }
    }

    /// <summary>True, wenn ZERO ueber das Setup installiert wurde (dann kann ein Update direkt installiert werden).</summary>
    public static bool IsInstalled
    {
        get
        {
            var key = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{InstallerAppId}_is1";
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var k = root.OpenSubKey(key);
                var loc = k?.GetValue("InstallLocation") as string;
                if (!string.IsNullOrEmpty(loc) && AppPaths.ExePath.StartsWith(loc.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }

    public static async Task<UpdateInfo> CheckAsync()
    {
        var repo = Repository;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ZeroOptimize/" + Current);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await http.GetAsync($"https://api.github.com/repos/{repo}/releases/latest");
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return new UpdateInfo(State.NoRelease, "", $"https://github.com/{repo}/releases", "");
            if (!resp.IsSuccessStatusCode) return new UpdateInfo(State.Error, "", $"https://github.com/{repo}/releases", "", Error: $"GitHub: {(int)resp.StatusCode} {resp.ReasonPhrase}");
            var r = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;
            var tag = r.GetProperty("tag_name").GetString() ?? "";
            var url = r.TryGetProperty("html_url", out var hu) ? hu.GetString() ?? "" : $"https://github.com/{repo}/releases";
            var name = r.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? tag : tag;
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var v)) return new UpdateInfo(State.Error, tag, url, name, Error: $"Tag '{tag}' ist keine Versionsnummer");
            var cur = new Version(Current.Major, Current.Minor, Math.Max(0, Current.Build));
            var latest = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            if (latest <= cur) return new UpdateInfo(State.UpToDate, tag, url, name);
            string? asset = null, sha = null; long size = 0;
            if (r.TryGetProperty("assets", out var assets))
                foreach (var a in assets.EnumerateArray())
                {
                    var an = a.GetProperty("name").GetString() ?? "";
                    if (!an.StartsWith("ZeroOptimize-Setup", StringComparison.OrdinalIgnoreCase) || !an.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    asset = a.GetProperty("browser_download_url").GetString();
                    size = a.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0;
                    if (a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String && dg.GetString() is { } d && d.StartsWith("sha256:")) sha = d[7..];
                    break;
                }
            // Nur Downloads von GitHub selbst akzeptieren
            if (asset != null && !asset.StartsWith($"https://github.com/{repo}/releases/download/", StringComparison.OrdinalIgnoreCase)) asset = null;
            return new UpdateInfo(State.Available, tag, url, name, asset, size, sha);
        }
        catch (Exception ex)
        {
            Log.Info("Update-Pruefung nicht moeglich: " + ex.Message);
            return new UpdateInfo(State.Error, "", $"https://github.com/{repo}/releases", "", Error: ex is TaskCanceledException ? "Zeitüberschreitung / keine Internetverbindung" : ex.Message);
        }
    }

    /// <summary>Laedt das Setup herunter und prueft Groesse und (falls von GitHub angegeben) SHA-256.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo u, IProgress<double> progress, CancellationToken ct)
    {
        if (u.AssetUrl == null) throw new InvalidOperationException("Kein Setup im Release gefunden.");
        var dir = Path.Combine(Path.GetTempPath(), "ZeroOptimize-Update");
        Directory.CreateDirectory(dir);
        foreach (var old in Directory.GetFiles(dir, "*.exe")) { try { File.Delete(old); } catch { } }
        var file = Path.Combine(dir, $"ZeroOptimize-Setup-{u.Version.TrimStart('v', 'V')}.exe");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ZeroOptimize/" + Current);
        using var resp = await http.GetAsync(u.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? u.AssetSize;
        using (var src = await resp.Content.ReadAsStreamAsync(ct))
        using (var dst = File.Create(file))
        using (var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256))
        {
            var buf = new byte[1 << 16]; long done = 0; int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                sha.AppendData(buf, 0, n);
                done += n;
                if (total > 0) progress.Report((double)done / total);
            }
            if (u.AssetSize > 0 && done != u.AssetSize) throw new InvalidDataException($"Download unvollständig ({done} von {u.AssetSize} Byte).");
            var hash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
            if (u.Sha256 != null && !hash.Equals(u.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Prüfsumme stimmt nicht – Download verworfen.");
            Log.Info($"Update {u.Version} heruntergeladen ({done} Byte, SHA-256 {hash}{(u.Sha256 != null ? ", geprueft" : "")}).");
        }
        return file;
    }

    /// <summary>Startet das Setup (aktualisiert die bestehende Installation) nach kurzer Wartezeit, damit ZERO vorher sauber beendet ist.
    /// /relaunch=1 startet ZERO nach dem Update automatisch neu.</summary>
    public static void RunInstaller(string setup)
    {
        var args = $"/c ping -n 4 127.0.0.1 >nul & start \"\" \"{setup}\" /SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /relaunch=1";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", args) { CreateNoWindow = true, UseShellExecute = false });
        Log.Info("Update-Setup gestartet: " + setup);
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
