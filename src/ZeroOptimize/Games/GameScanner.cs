using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ZeroOptimize.Games;

public sealed class GameInfo
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Launcher { get; set; } = "";
    public string InstallDir { get; set; } = "";
    public string? ExePath { get; set; }
    public string? LaunchUri { get; set; }
    public string? CoverPath { get; set; }
    /// <summary>Breites Artwork (Steam library_hero/header) fuer Kacheln.</summary>
    public string? HeroPath { get; set; }
    public int? SteamId { get; set; }
    public bool Manual { get; set; }
    public KnownGame? Known => KnownGames.Match(Name, ExePath, SteamId);
    public string? AntiCheat => Known?.AntiCheat;
    public bool HasAntiCheat => !string.IsNullOrEmpty(AntiCheat);
    public string ExeName => ExePath == null ? "" : Path.GetFileName(ExePath);
    public bool IsRunning => !string.IsNullOrEmpty(ExeName) && Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName)).Length > 0;
}

public sealed class ManualGame { public string Name { get; set; } = ""; public string ExePath { get; set; } = ""; }
public sealed class GamesFile { public List<ManualGame> Manual { get; set; } = new(); public List<string> Hidden { get; set; } = new(); }

/// <summary>Erkennt installierte Spiele lokal (ohne Internet) ueber die Bibliotheksdateien der Launcher.</summary>
public static class GameScanner
{
    private static List<GameInfo>? _cache;
    private static readonly object Gate = new();
    public static IReadOnlyList<GameInfo> Cached => _cache ?? new List<GameInfo>();

    private static readonly Regex ExeExclude = new(@"(unins|setup|redist|vcredist|dxsetup|dxweb|directx|crash|report|launcher|helper|update|install|easyanticheat|battleye|^be_|prereq|dotnet|vc_|cef|uplay|unitycrash|qtwebengine|7z|python|node|errorreporter|benchmark|config|tool|server|editor|sdk|anticheat|overlay|webhelper|ffmpeg|ffprobe|handler|bootstrap|worker|speech|start_protected_game|service|agent|daemon|compiler|converter|wrapper|vulkan|dxgi|d3d|^upc$|^java|^javaw|^notification|^register|^subprocess|^cleanup|^diag)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<GameInfo> Scan(bool force = false)
    {
        lock (Gate)
        {
            if (_cache != null && !force) return _cache;
            var list = new List<GameInfo>();
            void Try(string what, Action a) { try { a(); } catch (Exception ex) { Log.Warn($"Spielesuche {what}: {ex.Message}"); } }
            Try("Steam", () => list.AddRange(Steam()));
            Try("Epic", () => list.AddRange(Epic()));
            Try("Riot", () => list.AddRange(Riot()));
            Try("GOG", () => list.AddRange(Gog()));
            Try("Ubisoft", () => list.AddRange(Ubisoft()));
            Try("Xbox", () => list.AddRange(Xbox()));
            Try("Extra", () => list.AddRange(Extras()));
            var file = JsonStore.Load(AppPaths.GamesFile, () => new GamesFile());
            foreach (var m in file.Manual.Where(m => File.Exists(m.ExePath)))
                list.Add(new GameInfo
                {
                    Key = "manual:" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(m.ExePath.ToLowerInvariant())))[..10],
                    Name = m.Name, Launcher = "Manuell", InstallDir = Path.GetDirectoryName(m.ExePath) ?? "", ExePath = m.ExePath, Manual = true,
                });
            _cache = list.Where(g => !file.Hidden.Contains(g.Key))
                         .GroupBy(g => g.Key).Select(g => g.First())
                         .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            Log.Info($"Spiele erkannt: {_cache.Count} ({string.Join(", ", _cache.Take(12).Select(g => g.Name))}{(_cache.Count > 12 ? ", ..." : "")})");
            return _cache;
        }
    }

    public static void AddManual(string name, string exe)
    {
        var f = JsonStore.Load(AppPaths.GamesFile, () => new GamesFile());
        f.Manual.RemoveAll(m => m.ExePath.Equals(exe, StringComparison.OrdinalIgnoreCase));
        f.Manual.Add(new ManualGame { Name = name, ExePath = exe });
        JsonStore.Save(AppPaths.GamesFile, f);
        Scan(true);
    }

    public static void Remove(GameInfo g)
    {
        var f = JsonStore.Load(AppPaths.GamesFile, () => new GamesFile());
        if (g.Manual) f.Manual.RemoveAll(m => m.ExePath.Equals(g.ExePath, StringComparison.OrdinalIgnoreCase));
        else if (!f.Hidden.Contains(g.Key)) f.Hidden.Add(g.Key);
        JsonStore.Save(AppPaths.GamesFile, f);
        Scan(true);
    }

    public static GameInfo? ByKnownId(string id) => Scan().FirstOrDefault(g => g.Known?.Id == id);

    // ---------------- Steam ----------------
    private static IEnumerable<GameInfo> Steam()
    {
        var steam = (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)?.Replace('/', '\\')
                    ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
        if (steam == null || !Directory.Exists(steam)) yield break;
        var libs = new List<string> { steam };
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
        var skipIds = new HashSet<int> { 228980, 1070560, 1391110, 1628350, 1493710, 250820, 431960, 1007, 2180100, 1826330 };
        foreach (var lib in libs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var acf in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                var t = File.ReadAllText(acf);
                string V(string k) { var m = Regex.Match(t, $"\"{k}\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : ""; }
                if (!int.TryParse(V("appid"), out var id) || skipIds.Contains(id)) continue;
                var name = V("name");
                if (Regex.IsMatch(name, "(Redistributable|Proton|Runtime|Dedicated Server|SDK|Soundtrack|Wallpaper Engine)", RegexOptions.IgnoreCase)) continue;
                var dir = Path.Combine(apps, "common", V("installdir"));
                if (!Directory.Exists(dir)) continue;
                var known = KnownGames.Match(name, null, id);
                yield return new GameInfo
                {
                    Key = "steam:" + id, Name = name, Launcher = "Steam", InstallDir = dir, SteamId = id,
                    ExePath = FindExe(dir, known, name), LaunchUri = $"steam://rungameid/{id}", CoverPath = SteamCover(steam, id), HeroPath = SteamHero(steam, id),
                };
            }
        }
    }

    private static string? SteamCover(string steam, int id)
    {
        try
        {
            var cache = Path.Combine(steam, "appcache", "librarycache");
            var old = Path.Combine(cache, $"{id}_library_600x900.jpg");
            if (File.Exists(old)) return old;
            var dir = Path.Combine(cache, id.ToString());
            if (Directory.Exists(dir))
            {
                var f = Directory.GetFiles(dir, "library_600x900*.jpg", SearchOption.AllDirectories).FirstOrDefault()
                        ?? Directory.GetFiles(dir, "library_capsule*.jpg", SearchOption.AllDirectories).FirstOrDefault()
                        ?? Directory.GetFiles(dir, "header*.jpg", SearchOption.AllDirectories).FirstOrDefault();
                if (f != null) return f;
            }
            var header = Path.Combine(cache, $"{id}_header.jpg");
            return File.Exists(header) ? header : null;
        }
        catch { return null; }
    }

    private static string? SteamHero(string steam, int id)
    {
        try
        {
            var cache = Path.Combine(steam, "appcache", "librarycache");
            foreach (var f in new[] { $"{id}_library_hero.jpg", $"{id}_header.jpg" }.Select(n => Path.Combine(cache, n)))
                if (File.Exists(f)) return f;
            var dir = Path.Combine(cache, id.ToString());
            if (Directory.Exists(dir))
                return Directory.GetFiles(dir, "library_hero*.jpg", SearchOption.AllDirectories).FirstOrDefault()
                       ?? Directory.GetFiles(dir, "header*.jpg", SearchOption.AllDirectories).FirstOrDefault();
        }
        catch { }
        return null;
    }

    // ---------------- Epic ----------------
    private static IEnumerable<GameInfo> Epic()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.GetFiles(dir, "*.item"))
        {
            JsonElement root;
            try { root = JsonDocument.Parse(File.ReadAllText(f)).RootElement; } catch { continue; }
            string S(string k) => root.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            if (root.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True) continue;
            if (root.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array)
            {
                var c = cats.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
                if (!c.Contains("games") || c.Contains("addons") || c.Contains("plugins")) continue;
            }
            var install = S("InstallLocation");
            if (!Directory.Exists(install)) continue;
            var exe = S("LaunchExecutable");
            var full = string.IsNullOrEmpty(exe) ? null : Path.Combine(install, exe);
            var app = S("AppName");
            var ns = S("CatalogNamespace"); var item = S("CatalogItemId");
            var name = S("DisplayName");
            var known = KnownGames.Match(name, full);
            if (known?.Id == "fortnite") full = Path.Combine(install, @"FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe");
            yield return new GameInfo
            {
                Key = "epic:" + app, Name = name, Launcher = "Epic Games", InstallDir = install,
                ExePath = full != null && File.Exists(full) ? full : FindExe(install, known, name),
                LaunchUri = !string.IsNullOrEmpty(ns) && !string.IsNullOrEmpty(item)
                    ? $"com.epicgames.launcher://apps/{ns}%3A{item}%3A{app}?action=launch&silent=true"
                    : $"com.epicgames.launcher://apps/{app}?action=launch&silent=true",
            };
        }
    }

    // ---------------- Riot ----------------
    private static IEnumerable<GameInfo> Riot()
    {
        var meta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata");
        string? client = null;
        try
        {
            var installs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\RiotClientInstalls.json");
            if (File.Exists(installs))
            {
                var r = JsonDocument.Parse(File.ReadAllText(installs)).RootElement;
                if (r.TryGetProperty("rc_default", out var rc)) client = rc.GetString()?.Replace('/', '\\');
            }
        }
        catch { }
        if (!Directory.Exists(meta)) yield break;
        foreach (var d in Directory.GetDirectories(meta, "*.live"))
        {
            var product = Path.GetFileName(d).Replace(".live", "");
            var yaml = Path.Combine(d, Path.GetFileName(d) + ".product_settings.yaml");
            if (!File.Exists(yaml)) continue;
            var m = Regex.Match(File.ReadAllText(yaml), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)\"?");
            if (!m.Success) continue;
            var path = m.Groups[1].Value.Trim().Replace('/', '\\');
            if (!Directory.Exists(path)) continue;
            var (name, exe) = product switch
            {
                "valorant" => ("VALORANT", Path.Combine(path, @"ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe")),
                "league_of_legends" => ("League of Legends", Path.Combine(path, @"Game\League of Legends.exe")),
                "bacon" => ("Legends of Runeterra", Path.Combine(path, "LoR.exe")),
                _ => (product, (string?)null),
            };
            yield return new GameInfo
            {
                Key = "riot:" + product, Name = name, Launcher = "Riot Games", InstallDir = path,
                ExePath = exe != null && File.Exists(exe) ? exe : FindExe(path, null, name),
                LaunchUri = client != null && File.Exists(client) ? $"\"{client}\" --launch-product={product} --launch-patchline=live" : null,
            };
        }
    }

    // ---------------- GOG / Ubisoft / Xbox / Extras ----------------
    private static IEnumerable<GameInfo> Gog()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        foreach (var id in k?.GetSubKeyNames() ?? Array.Empty<string>())
        {
            using var g = k!.OpenSubKey(id);
            var path = g?.GetValue("path")?.ToString(); var exe = g?.GetValue("exe")?.ToString();
            if (path == null || !Directory.Exists(path)) continue;
            yield return new GameInfo { Key = "gog:" + id, Name = g!.GetValue("gameName")?.ToString() ?? id, Launcher = "GOG", InstallDir = path, ExePath = exe != null && File.Exists(exe) ? exe : FindExe(path, null, g!.GetValue("gameName")?.ToString()) };
        }
    }

    private static IEnumerable<GameInfo> Ubisoft()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
        foreach (var id in k?.GetSubKeyNames() ?? Array.Empty<string>())
        {
            using var g = k!.OpenSubKey(id);
            var path = g?.GetValue("InstallDir")?.ToString()?.Replace('/', '\\').TrimEnd('\\');
            if (path == null || !Directory.Exists(path)) continue;
            var name = Path.GetFileName(path);
            yield return new GameInfo { Key = "ubi:" + id, Name = name, Launcher = "Ubisoft Connect", InstallDir = path, ExePath = FindExe(path, KnownGames.Match(name, null), name), LaunchUri = $"uplay://launch/{id}/0" };
        }
    }

    private static IEnumerable<GameInfo> Xbox()
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            var root = Path.Combine(d.RootDirectory.FullName, "XboxGames");
            if (!Directory.Exists(root)) continue;
            foreach (var g in Directory.GetDirectories(root))
            {
                var content = Path.Combine(g, "Content");
                if (!Directory.Exists(content)) continue;
                var name = Path.GetFileName(g);
                if (name.Contains("Launcher", StringComparison.OrdinalIgnoreCase)) continue;
                yield return new GameInfo { Key = "xbox:" + name.ToLowerInvariant(), Name = name, Launcher = "Xbox", InstallDir = content, ExePath = FindExe(content, KnownGames.Match(name, null), name) };
            }
        }
    }

    private static IEnumerable<GameInfo> Extras()
    {
        var mc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
        if (Directory.Exists(mc))
        {
            var launcher = new[]
            {
                @"C:\XboxGames\Minecraft Launcher\Content\Minecraft.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Minecraft Launcher\MinecraftLauncher.exe"),
            }.FirstOrDefault(File.Exists);
            yield return new GameInfo { Key = "extra:minecraft-java", Name = "Minecraft (Java Edition)", Launcher = "Minecraft", InstallDir = mc, ExePath = launcher };
        }
        var rbx = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
        if (Directory.Exists(rbx))
        {
            var exe = Directory.GetDirectories(rbx).Select(v => Path.Combine(v, "RobloxPlayerBeta.exe")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
            if (exe != null) yield return new GameInfo { Key = "extra:roblox", Name = "Roblox", Launcher = "Roblox", InstallDir = Path.GetDirectoryName(exe)!, ExePath = exe };
        }
    }

    /// <summary>Haupt-EXE finden: zuerst bekannte Namen, sonst groesste plausible EXE (Tiefe max. 4).</summary>
    public static string? FindExe(string dir, KnownGame? known, string? name = null)
    {
        try
        {
            var files = new List<FileInfo>();
            void Walk(DirectoryInfo d, int depth)
            {
                if (depth > 4 || files.Count > 400) return;
                try { files.AddRange(d.GetFiles("*.exe")); foreach (var s in d.GetDirectories()) Walk(s, depth + 1); } catch { }
            }
            Walk(new DirectoryInfo(dir), 0);
            if (known != null)
            {
                var k = files.FirstOrDefault(f => known.Exes.Any(e => e.Equals(f.Name, StringComparison.OrdinalIgnoreCase)));
                if (k != null) return k.FullName;
            }
            var cands = files.Where(f => !ExeExclude.IsMatch(Path.GetFileNameWithoutExtension(f.Name))).ToList();
            if (cands.Count == 0) return null;
            return cands.OrderByDescending(f => ScoreExe(f, dir, name)).First().FullName;
        }
        catch { return null; }
    }

    private static string NormName(string s) => Regex.Replace(s.ToLowerInvariant().Replace("-win64-shipping", "").Replace("-wingdk-shipping", ""), "[^a-z0-9]", "");

    /// <summary>Bewertet eine EXE als Haupt-EXE: Namensaehnlichkeit, Unreal-Shipping-Build, Ordnertiefe und Groesse.</summary>
    private static double ScoreExe(FileInfo f, string root, string? gameName)
    {
        var raw = Path.GetFileNameWithoutExtension(f.Name).ToLowerInvariant();
        var n = NormName(raw);
        double s = 0;
        if (raw.EndsWith("-win64-shipping") || raw.EndsWith("-wingdk-shipping")) s += 60;
        foreach (var target in new[] { gameName, new DirectoryInfo(root).Name })
        {
            if (string.IsNullOrEmpty(target)) continue;
            var t = NormName(target);
            if (t.Length == 0 || n.Length < 2) continue;
            if (t == n) { s += 70; break; }
            if (t.Contains(n) || n.Contains(t)) { s += 50; break; }
            var common = 0; while (common < Math.Min(t.Length, n.Length) && t[common] == n[common]) common++;
            if (common >= 4) { s += 25; break; }
        }
        var rel = Path.GetRelativePath(root, f.DirectoryName ?? root);
        var depth = rel == "." ? 0 : rel.Split(Path.DirectorySeparatorChar).Length;
        s -= depth * 4;
        if (rel.Contains("Binaries", StringComparison.OrdinalIgnoreCase) && rel.Contains("Win64", StringComparison.OrdinalIgnoreCase)) s += 10;
        s += Math.Min(40, Math.Log2(f.Length / 1024.0 + 1) * 2);
        return s;
    }
}
