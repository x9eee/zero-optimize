using System.Runtime.InteropServices;
using ZeroOptimize.Games;

namespace ZeroOptimize.Monitoring;

public sealed class DriveUsage
{
    public string Name { get; init; } = "";
    public string Label { get; init; } = "";
    public long Total { get; init; }
    public long Free { get; init; }
    public long Used => Total - Free;
    public double Pct => Total > 0 ? 100.0 * Used / Total : 0;
    public bool IsSystem { get; init; }
}

public enum SpaceKind { Cleanable, System, UserData, Game }

/// <summary>Ein bekannter Platzfresser (Temp, Update-Cache, Shader-Cache, Spiele, Downloads ...).</summary>
public sealed class SpaceItem
{
    public string Key { get; init; } = "";
    public LText Name { get; init; } = new("", "");
    public LText Hint { get; init; } = new("", "");
    public SpaceKind Kind { get; init; }
    public string OpenPath { get; init; } = "";
    public long Bytes { get; set; }
    public long Files { get; set; }
    public bool Denied { get; set; }
}

public sealed class FolderNode
{
    public string Path { get; init; } = "";
    public string Name { get; init; } = "";
    public long Bytes { get; set; }
    public long Files { get; set; }
    public bool Denied { get; set; }
    public bool IsRest { get; init; }
    public List<FolderNode> Children { get; set; } = new();
    public FolderNode? Parent { get; set; }
}

public sealed record FileEntry(string Path, long Bytes, DateTime Modified);

public sealed class ScanProgress
{
    public long Files;
    public long Bytes;
    public volatile string Current = "";
}

/// <summary>
/// Speicher-Analyse: zeigt nur an, loescht nichts. Folgt keinen Verknuepfungen/Junctions (keine Doppelzaehlung),
/// zaehlt reine Cloud-Platzhalter (OneDrive "nur online") nicht mit, ueberspringt Ordner ohne Zugriff.
/// </summary>
public static class StorageAnalyzer
{
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const int KeepChildren = 40;
    private const long MinChildBytes = 1L << 20;

    private static readonly EnumerationOptions Opts = new()
    {
        IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0, ReturnSpecialDirectories = false,
    };

    public static List<DriveUsage> Drives()
    {
        var sys = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";
        var list = new List<DriveUsage>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                list.Add(new DriveUsage { Name = d.Name, Label = d.VolumeLabel, Total = d.TotalSize, Free = d.AvailableFreeSpace, IsSystem = d.Name.Equals(sys, StringComparison.OrdinalIgnoreCase) });
            }
            catch { }
        }
        return list.OrderByDescending(d => d.IsSystem).ThenBy(d => d.Name).ToList();
    }

    private static bool CountsOnDisk(FileSystemInfo f) =>
        (f.Attributes & (RecallOnDataAccess | RecallOnOpen | FileAttributes.Offline)) == 0;

    /// <summary>Groesse eines Ordners inkl. Unterordnern (ohne Junctions/Symlinks).</summary>
    public static (long bytes, long files, bool denied) DirSize(string path, CancellationToken ct)
    {
        long bytes = 0, files = 0; var denied = false;
        if (!Directory.Exists(path)) return (0, 0, false);
        var stack = new Stack<string>(); stack.Push(path);
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = stack.Pop();
            try
            {
                foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos("*", Opts))
                {
                    if (e is FileInfo fi) { if (CountsOnDisk(fi)) { bytes += fi.Length; files++; } }
                    else if ((e.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push(e.FullName);
                }
            }
            catch (UnauthorizedAccessException) { denied = true; }
            catch (IOException) { }
        }
        return (bytes, files, denied);
    }

    // ------------------------------------------------------------------ Bekannte Platzfresser
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHQueryRecycleBin(string? root, ref SHQUERYRBINFO info);

    public static Task<List<SpaceItem>> ScanKnownAsync(CancellationToken ct) => Task.Run(() =>
    {
        var la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var ra = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var sysRoot = Path.GetPathRoot(win) ?? "C:\\";
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var items = new List<SpaceItem>();

        void Add(string key, SpaceKind kind, LText name, LText hint, params string[] paths)
        {
            var ex = paths.Where(Directory.Exists).ToList();
            if (ex.Count == 0) return;
            var it = new SpaceItem { Key = key, Kind = kind, Name = name, Hint = hint, OpenPath = ex[0] };
            foreach (var p in ex) { var (b, f, d) = DirSize(p, ct); it.Bytes += b; it.Files += f; it.Denied |= d; }
            items.Add(it);
        }
        IEnumerable<string> Sub(string root, string pattern, params string[] tail)
        {
            if (!Directory.Exists(root)) yield break;
            string[] dirs; try { dirs = Directory.GetDirectories(root, pattern); } catch { yield break; }
            foreach (var d in dirs) foreach (var t in tail) yield return Path.Combine(d, t);
        }

        var clean = new LText("Kann gefahrlos geleert werden (Windows-Speicheroptimierung / Datenträgerbereinigung).", "Safe to clear (Windows Storage Sense / Disk Cleanup).");
        Add("temp", SpaceKind.Cleanable, new("Temporäre Dateien", "Temporary files"), clean, Path.GetTempPath(), Path.Combine(win, "Temp"));
        Add("wu", SpaceKind.Cleanable, new("Windows-Update-Cache", "Windows Update cache"),
            new("Bereits installierte Update-Pakete. Leeren über Datenträgerbereinigung → „Windows Update-Bereinigung“.", "Already installed update packages. Clear via Disk Cleanup → 'Windows Update Cleanup'."),
            Path.Combine(win, "SoftwareDistribution", "Download"));
        Add("do", SpaceKind.Cleanable, new("Übermittlungsoptimierung", "Delivery Optimization"),
            new("Update-Daten zum Teilen mit anderen PCs. Leeren über Datenträgerbereinigung.", "Update data shared with other PCs. Clear via Disk Cleanup."),
            Path.Combine(win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"));
        Add("shader", SpaceKind.Cleanable, new("Shader-Cache (Grafiktreiber)", "Shader cache (graphics driver)"),
            new("Wird automatisch neu aufgebaut; nach dem Leeren laden Spiele beim ersten Start etwas länger.", "Rebuilt automatically; games load a bit longer on first start after clearing."),
            Path.Combine(la, @"NVIDIA\DXCache"), Path.Combine(la, @"NVIDIA\GLCache"), Path.Combine(la, @"AMD\DxCache"), Path.Combine(la, @"AMD\DxcCache"),
            Path.Combine(la, @"AMD\VkCache"), Path.Combine(la, "D3DSCache"), Path.Combine(la, @"Intel\ShaderCache"));
        var browser = Sub(Path.Combine(la, @"Google\Chrome\User Data"), "*", "Cache", "Code Cache")
            .Concat(Sub(Path.Combine(la, @"Microsoft\Edge\User Data"), "*", "Cache", "Code Cache"))
            .Concat(Sub(Path.Combine(la, @"BraveSoftware\Brave-Browser\User Data"), "*", "Cache", "Code Cache"))
            .Concat(Sub(Path.Combine(la, @"Mozilla\Firefox\Profiles"), "*", "cache2"))
            .Concat(new[] { Path.Combine(la, @"Opera Software\Opera GX Stable\Cache"), Path.Combine(ra, @"Opera Software\Opera GX Stable\Cache") }).ToArray();
        Add("browser", SpaceKind.Cleanable, new("Browser-Cache", "Browser cache"),
            new("Zwischengespeicherte Webseiten. Leeren im Browser (Strg+Umschalt+Entf) – Anmeldungen bleiben erhalten.", "Cached web pages. Clear in the browser (Ctrl+Shift+Del) – sign-ins are kept."), browser);
        Add("discord", SpaceKind.Cleanable, new("Discord-Cache", "Discord cache"),
            new("Zwischengespeicherte Bilder/Videos. Discord baut ihn neu auf.", "Cached images/videos. Discord rebuilds it."),
            Path.Combine(ra, @"discord\Cache"), Path.Combine(ra, @"discord\Code Cache"));
        Add("dumps", SpaceKind.Cleanable, new("Absturzberichte & Speicherabbilder", "Crash reports & memory dumps"),
            new("Nur für Fehleranalysen nötig. Leeren über Datenträgerbereinigung.", "Only needed for troubleshooting. Clear via Disk Cleanup."),
            Path.Combine(la, "CrashDumps"), Path.Combine(win, "Minidump"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\WER"));
        Add("driverleft", SpaceKind.Cleanable, new("Treiber-Installationsreste", "Driver installer leftovers"),
            new("Entpackte Treiber-Installer (C:\\NVIDIA, C:\\AMD). Nach der Installation nicht mehr nötig.", "Extracted driver installers (C:\\NVIDIA, C:\\AMD). Not needed after installation."),
            Path.Combine(sysRoot, "NVIDIA"), Path.Combine(sysRoot, "AMD"));
        Add("winold", SpaceKind.Cleanable, new("Vorherige Windows-Installation (Windows.old)", "Previous Windows installation (Windows.old)"),
            new("Nur für ein Zurücksetzen auf die alte Windows-Version nötig. Entfernen über Datenträgerbereinigung → „Vorherige Windows-Installationen“.", "Only needed to roll back Windows. Remove via Disk Cleanup → 'Previous Windows installations'."),
            Path.Combine(sysRoot, "Windows.old"));

        // Papierkorb (alle Laufwerke)
        try
        {
            var rb = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
            if (SHQueryRecycleBin(null, ref rb) == 0 && rb.i64Size > 0)
                items.Add(new SpaceItem { Key = "recycle", Kind = SpaceKind.Cleanable, Name = new("Papierkorb", "Recycle Bin"), Bytes = rb.i64Size, Files = rb.i64NumItems,
                    Hint = new("Gelöschte Dateien belegen weiter Platz, bis der Papierkorb geleert wird.", "Deleted files keep using space until the Recycle Bin is emptied."), OpenPath = "shell:RecycleBinFolder" });
        }
        catch { }

        // Systemdateien im Laufwerksstamm (Groesse aus dem Verzeichniseintrag - die Dateien sind gesperrt)
        try
        {
            foreach (var f in new DirectoryInfo(sysRoot).EnumerateFiles("*.sys", Opts))
            {
                var n = f.Name.ToLowerInvariant();
                if (n == "hiberfil.sys")
                    items.Add(new SpaceItem { Key = "hiber", Kind = SpaceKind.System, Name = new("Ruhezustandsdatei (hiberfil.sys)", "Hibernation file (hiberfil.sys)"), Bytes = f.Length, Files = 1, OpenPath = sysRoot,
                        Hint = new("Für Ruhezustand und Schnellstart. Wer beides nicht nutzt, kann sie mit „powercfg /h off“ (Admin) entfernen.", "Used for hibernation and Fast Startup. If you use neither, remove it with 'powercfg /h off' (admin).") });
                else if (n is "pagefile.sys" or "swapfile.sys")
                {
                    var ex = items.FirstOrDefault(i => i.Key == "page");
                    if (ex != null) { ex.Bytes += f.Length; ex.Files++; continue; }
                    items.Add(new SpaceItem { Key = "page", Kind = SpaceKind.System, Name = new("Auslagerungsdatei (pagefile.sys)", "Page file (pagefile.sys)"), Bytes = f.Length, Files = 1, OpenPath = sysRoot,
                        Hint = new("Von Windows verwaltet – nicht löschen oder abschalten, sonst drohen Abstürze bei vollem RAM.", "Managed by Windows – don't delete or disable it, or programs may crash when RAM is full.") });
                }
            }
        }
        catch { }

        // Eigene Ordner
        var mine = new LText("Deine Dateien – prüfe selbst, was du noch brauchst.", "Your files – check yourself what you still need.");
        Add("downloads", SpaceKind.UserData, new("Downloads", "Downloads"), new("Alte Installer und ZIP-Archive sammeln sich hier oft an.", "Old installers and ZIP archives often pile up here."), Path.Combine(user, "Downloads"));
        Add("videos", SpaceKind.UserData, new("Videos", "Videos"), new("Aufnahmen (z. B. Clips von Medal, OBS oder Xbox Game Bar) landen oft hier.", "Recordings (e.g. clips from Medal, OBS or Xbox Game Bar) often end up here."), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        Add("pictures", SpaceKind.UserData, new("Bilder", "Pictures"), mine, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        Add("documents", SpaceKind.UserData, new("Dokumente", "Documents"), mine, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        Add("desktop", SpaceKind.UserData, new("Desktop", "Desktop"), mine, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        Add("music", SpaceKind.UserData, new("Musik", "Music"), mine, Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));

        // Spiele (erkannte Installationen)
        try
        {
            var games = GameScanner.Cached.Count > 0 ? GameScanner.Cached : GameScanner.Scan();
            foreach (var g in games.Where(g => !string.IsNullOrEmpty(g.InstallDir) && Directory.Exists(g.InstallDir))
                                   .GroupBy(g => g.InstallDir.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase).Select(x => x.First()))
            {
                ct.ThrowIfCancellationRequested();
                var root = Path.GetPathRoot(g.InstallDir);
                if (string.Equals(g.InstallDir.TrimEnd('\\') + "\\", root, StringComparison.OrdinalIgnoreCase)) continue; // nie ganze Laufwerke
                // Spiele, deren "Ordner" ein eigener Ordner ist (z. B. EXE direkt in Downloads), nicht doppelt zaehlen
                var gd = g.InstallDir.TrimEnd('\\');
                if (items.Any(i => i.Kind == SpaceKind.UserData && i.OpenPath.TrimEnd('\\').Equals(gd, StringComparison.OrdinalIgnoreCase))
                    || gd.Equals(user.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                Add("game:" + g.Key, SpaceKind.Game, new(g.Name, g.Name),
                    new("Spiel-Installation. Deinstallieren über den Launcher (" + g.Launcher + ").", "Game installation. Uninstall via the launcher (" + g.Launcher + ")."), g.InstallDir);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { }

        return items.Where(i => i.Bytes > 0).OrderByDescending(i => i.Bytes).ToList();
    }, ct);

    // ------------------------------------------------------------------ Ordner-Analyse
    public static Task<(FolderNode root, List<FileEntry> largest)> ScanFolderAsync(string rootPath, ScanProgress prog, CancellationToken ct) => Task.Run(() =>
    {
        var top = new TopFiles(60);
        var root = new FolderNode { Path = rootPath, Name = rootPath };
        List<FileSystemInfo> entries;
        try { entries = new DirectoryInfo(rootPath).EnumerateFileSystemInfos("*", Opts).ToList(); }
        catch (Exception ex) { throw new IOException(ex.Message, ex); }
        foreach (var f in entries.OfType<FileInfo>().Where(CountsOnDisk))
        {
            root.Bytes += f.Length; root.Files++; top.Offer(f);
            Interlocked.Add(ref prog.Bytes, f.Length); Interlocked.Increment(ref prog.Files);
        }
        var dirs = entries.OfType<DirectoryInfo>().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0).ToList();
        var nodes = new FolderNode[dirs.Count];
        Parallel.For(0, dirs.Count, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, i =>
        {
            nodes[i] = ScanDir(dirs[i], root, top, prog, ct);
        });
        var rootFiles = root.Bytes; var rootCount = root.Files;
        foreach (var n in nodes) { root.Bytes += n.Bytes; root.Files += n.Files; root.Denied |= n.Denied; }
        root.Children = Prune(nodes.ToList(), root, rootFiles, rootCount);
        return (root, top.Sorted());
    }, ct);

    private static FolderNode ScanDir(DirectoryInfo dir, FolderNode parent, TopFiles top, ScanProgress prog, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var node = new FolderNode { Path = dir.FullName, Name = dir.Name, Parent = parent };
        var kids = new List<FolderNode>();
        long fb = 0, fc = 0;
        prog.Current = dir.FullName;
        try
        {
            foreach (var e in dir.EnumerateFileSystemInfos("*", Opts))
            {
                if (e is FileInfo f)
                {
                    if (!CountsOnDisk(f)) continue;
                    node.Bytes += f.Length; node.Files++; fb += f.Length; fc++;
                    top.Offer(f);
                    Interlocked.Add(ref prog.Bytes, f.Length); Interlocked.Increment(ref prog.Files);
                }
                else if (e is DirectoryInfo d && (d.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    var c = ScanDir(d, node, top, prog, ct);
                    node.Bytes += c.Bytes; node.Files += c.Files; node.Denied |= c.Denied;
                    kids.Add(c);
                }
            }
        }
        catch (UnauthorizedAccessException) { node.Denied = true; }
        catch (IOException) { node.Denied = true; }
        node.Children = Prune(kids, node, fb, fc);
        return node;
    }

    /// <summary>Haelt den Baum klein: nur die groessten Unterordner bleiben einzeln, der Rest wird zusammengefasst.</summary>
    private static List<FolderNode> Prune(List<FolderNode> kids, FolderNode parent, long directFiles = 0, long directCount = 0)
    {
        var sorted = kids.OrderByDescending(k => k.Bytes).ToList();
        var keep = sorted.Take(KeepChildren).Where(k => k.Bytes >= MinChildBytes).ToList();
        var rest = sorted.Except(keep).ToList();
        // Dateien direkt in diesem Ordner + zusammengefasste kleine Unterordner
        var r = new FolderNode { Path = parent.Path, Name = "", IsRest = true, Parent = parent, Bytes = rest.Sum(x => x.Bytes) + directFiles, Files = rest.Sum(x => x.Files) + directCount };
        if (r.Bytes > 0 && keep.Count > 0) keep.Add(r);
        return keep;
    }

    /// <summary>Die N groessten Dateien (thread-sicher, Sperre nur fuer Kandidaten).</summary>
    private sealed class TopFiles
    {
        private readonly int _n;
        private readonly PriorityQueue<FileEntry, long> _q = new();
        private long _min;
        public TopFiles(int n) => _n = n;
        public void Offer(FileInfo f)
        {
            var len = f.Length;
            if (len <= Interlocked.Read(ref _min)) return;
            lock (_q)
            {
                _q.Enqueue(new FileEntry(f.FullName, len, SafeTime(f)), len);
                if (_q.Count > _n) { _q.Dequeue(); Interlocked.Exchange(ref _min, _q.TryPeek(out _, out var m) ? m : 0); }
            }
        }
        public List<FileEntry> Sorted() { lock (_q) return _q.UnorderedItems.Select(x => x.Element).OrderByDescending(x => x.Bytes).ToList(); }
        private static DateTime SafeTime(FileInfo f) { try { return f.LastWriteTime; } catch { return default; } }
    }
}
