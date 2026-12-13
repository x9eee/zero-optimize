using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ZeroOptimize.Monitoring;
using ZeroOptimize.UI;

namespace ZeroOptimize.Views.Pages;

public sealed class DriveVM
{
    public DriveUsage D { get; init; } = new();
    public string Title => D.IsSystem ? $"{D.Name.TrimEnd('\\')} · Windows" : D.Name.TrimEnd('\\') + (string.IsNullOrEmpty(D.Label) ? "" : " · " + D.Label);
    public string Sub => Loc.F("Sto.DriveSub", Fmt.Bytes(D.Used), Fmt.Bytes(D.Total));
    public double Pct => D.Pct;
    public string PctText => $"{D.Pct:0} %";
    public Brush PctBrush => UiRes.Brush(D.Pct >= 90 ? "Brush.Danger" : D.Pct >= 75 ? "Brush.Warning" : "Brush.Success");
    public string FreeText => Loc.F("Sto.Free", Fmt.Bytes(D.Free));
}

public sealed class KnownVM
{
    public SpaceItem Item { get; init; } = new();
    public double Ratio { get; init; }
    public string Name => Item.Name.ToString();
    public string Hint => Item.Hint + (Item.Denied ? " " + Loc.T("Sto.PartlyDenied") : "");
    public string Size => Fmt.Bytes(Item.Bytes);
    public string DriveText => Item.OpenPath.Length >= 2 && Item.OpenPath[1] == ':' ? Item.OpenPath[..2].ToUpperInvariant() : "";
    public string FilesText => Item.Files == 1 ? "" : Loc.F("Sto.Files", Item.Files.ToString("N0"));
    public string KindText => Loc.T("Sto.Kind." + Item.Kind);
    public Brush KindFg => UiRes.Brush(Item.Kind switch { SpaceKind.Cleanable => "Brush.Success", SpaceKind.System => "Brush.Warning", SpaceKind.Game => "Brush.Accent", _ => "Brush.Info" });
    public Brush KindBg => UiRes.Brush(Item.Kind switch { SpaceKind.Cleanable => "Brush.SuccessSoft", SpaceKind.System => "Brush.WarningSoft", SpaceKind.Game => "Brush.AccentSoft", _ => "Brush.InfoSoft" });
    public Brush BarBrush => KindFg;
}

public sealed class FolderVM
{
    public FolderNode Node { get; init; } = new();
    public double Ratio { get; init; }
    public string Name => Node.IsRest ? Loc.T("Sto.Rest") : Node.Name;
    public string Size => Fmt.Bytes(Node.Bytes);
    public bool Denied => Node.Denied;
    public bool CanOpen => !Node.IsRest && Node.Children.Count > 0;
}

public sealed class FileVM
{
    public FileEntry F { get; init; } = new("", 0, default);
    public string Path => F.Path;
    public string Name => System.IO.Path.GetFileName(F.Path);
    public string Folder => System.IO.Path.GetDirectoryName(F.Path) ?? "";
    public string Size => Fmt.Bytes(F.Bytes);
}

/// <summary>Speicher-Analyse: zeigt, wo am meisten Platz verloren geht. Loescht nichts selbst.</summary>
public partial class StoragePage : PageBase
{
    private CancellationTokenSource? _knownCts, _deepCts;
    private List<SpaceItem> _known = new();
    private FolderNode? _root, _current;
    private readonly DispatcherTimer _progressTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private ScanProgress? _prog;
    private bool _loaded;

    public List<DriveVM> Drives { get; private set; } = new();
    public List<KnownVM> Known { get; private set; } = new();
    public List<FolderVM> Folders { get; private set; } = new();
    public List<FileVM> LargestFiles { get; private set; } = new();

    public StoragePage()
    {
        InitializeComponent();
        _progressTimer.Tick += (_, _) => { Raise(nameof(ProgressText)); Raise(nameof(ProgressPath)); };
    }

    public override FrameworkElement? HeaderActions
    {
        get
        {
            var sp = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var b1 = new System.Windows.Controls.Button { Content = Loc.T("Sto.StorageSense"), Style = (Style)FindResource("Btn.Secondary"), Margin = new Thickness(0, 0, 10, 0) };
            b1.Click += (_, _) => Launch("ms-settings:storagesense");
            var b2 = new System.Windows.Controls.Button { Content = Loc.T("Sto.Cleanmgr"), Style = (Style)FindResource("Btn.Secondary") };
            b2.Click += (_, _) => Launch("cleanmgr.exe");
            sp.Children.Add(b1); sp.Children.Add(b2);
            return sp;
        }
    }

    public override void OnShown()
    {
        LoadDrives();
        if (!_loaded) { _loaded = true; _ = ScanKnownAsync(); }
    }

    private void LoadDrives()
    {
        var keep = ScanDrive?.D.Name;
        Drives = StorageAnalyzer.Drives().Select(d => new DriveVM { D = d }).ToList();
        Raise(nameof(Drives));
        ScanDrive = Drives.FirstOrDefault(d => d.D.Name == keep) ?? Drives.FirstOrDefault();
    }

    // ---------------------------------------------------------------- bekannte Platzfresser
    private bool _knownBusy;
    public bool KnownBusy { get => _knownBusy; set { if (Set(ref _knownBusy, value)) { Raise(nameof(KnownIdle)); Raise(nameof(KnownEmpty)); } } }
    public bool KnownIdle => !_knownBusy;
    public bool KnownEmpty => _knownBusy && Known.Count == 0;
    public string KnownSub => _known.Count == 0 ? Loc.T("Sto.KnownSubEmpty")
        : Loc.F("Sto.KnownSub", Fmt.Bytes(_known.Where(k => k.Kind == SpaceKind.Cleanable).Sum(k => k.Bytes)), Fmt.Bytes(_known.Where(k => k.Kind == SpaceKind.Game).Sum(k => k.Bytes)));

    private async Task ScanKnownAsync()
    {
        _knownCts?.Cancel();
        _knownCts = new CancellationTokenSource();
        KnownBusy = true;
        try
        {
            _known = await StorageAnalyzer.ScanKnownAsync(_knownCts.Token);
            ApplyFilter();
            Log.Info($"Speicher-Analyse: {_known.Count} Bereiche, {Fmt.Bytes(_known.Sum(k => k.Bytes))} gesamt.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Warn("Speicher-Analyse: " + ex.Message); }
        finally { KnownBusy = false; Raise(nameof(KnownSub)); }
    }

    private string _filter = "all";
    private void SetFilter(string f) { _filter = f; foreach (var n in new[] { nameof(FAll), nameof(FClean), nameof(FGames), nameof(FUser) }) Raise(n); ApplyFilter(); }
    public bool FAll { get => _filter == "all"; set { if (value) SetFilter("all"); } }
    public bool FClean { get => _filter == "clean"; set { if (value) SetFilter("clean"); } }
    public bool FGames { get => _filter == "games"; set { if (value) SetFilter("games"); } }
    public bool FUser { get => _filter == "user"; set { if (value) SetFilter("user"); } }

    private void ApplyFilter()
    {
        IEnumerable<SpaceItem> q = _filter switch
        {
            "clean" => _known.Where(k => k.Kind == SpaceKind.Cleanable),
            "games" => _known.Where(k => k.Kind == SpaceKind.Game),
            "user" => _known.Where(k => k.Kind is SpaceKind.UserData or SpaceKind.System),
            _ => _known,
        };
        var list = q.ToList();
        var max = Math.Max(1, list.Count > 0 ? list.Max(k => k.Bytes) : 1);
        Known = list.Select(k => new KnownVM { Item = k, Ratio = Math.Max(0.01, (double)k.Bytes / max) }).ToList();
        Raise(nameof(Known)); Raise(nameof(KnownEmpty)); Raise(nameof(KnownSub));
    }

    private void RefreshKnown_Click(object sender, RoutedEventArgs e) { LoadDrives(); _ = ScanKnownAsync(); }

    private void OpenKnown_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is KnownVM k) Launch(k.Item.OpenPath.StartsWith("shell:") ? k.Item.OpenPath : k.Item.OpenPath, explorer: true);
    }

    // ---------------------------------------------------------------- Ordner-Analyse
    private DriveVM? _scanDrive;
    public DriveVM? ScanDrive { get => _scanDrive; set { if (Set(ref _scanDrive, value) && value != null) _scanPath = value.D.Name; } }
    private string _scanPath = "";
    private bool _deepBusy;
    public bool DeepBusy { get => _deepBusy; set { if (Set(ref _deepBusy, value)) Raise(nameof(DeepIdle)); } }
    public bool DeepIdle => !_deepBusy;
    public bool HasResult => _current != null;
    public bool NoResult => _current == null && !_deepBusy;
    private string _deepHint = Loc.T("Sto.DeepHint");
    public string DeepHint { get => _deepHint; set => Set(ref _deepHint, value); }
    public string ProgressText => _prog == null ? "" : Loc.F("Sto.Progress", _prog.Files.ToString("N0"), Fmt.Bytes(Interlocked.Read(ref _prog.Bytes)));
    public string ProgressPath => _prog?.Current ?? "";
    public string CurrentPath => _current?.Path ?? "";
    public string CurrentSub => _current == null ? "" : Loc.F("Sto.CurrentSub", Fmt.Bytes(_current.Bytes), _current.Files.ToString("N0"));
    public bool CanUp => _current?.Parent != null;

    private void PickFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("Sto.PickFolder") };
        if (dlg.ShowDialog() == true) { _scanPath = dlg.FolderName; _ = ScanAsync(); }
    }

    private void Scan_Click(object sender, RoutedEventArgs e) { if (ScanDrive != null) _scanPath = ScanDrive.D.Name; _ = ScanAsync(); }
    private void Cancel_Click(object sender, RoutedEventArgs e) => _deepCts?.Cancel();

    private async Task ScanAsync()
    {
        if (DeepBusy || string.IsNullOrEmpty(_scanPath)) return;
        _deepCts = new CancellationTokenSource();
        _prog = new ScanProgress();
        _root = _current = null;
        DeepBusy = true; RaiseDeep();
        _progressTimer.Start();
        var sw = Stopwatch.StartNew();
        try
        {
            var (root, files) = await StorageAnalyzer.ScanFolderAsync(_scanPath, _prog, _deepCts.Token);
            _root = root;
            LargestFiles = files.Take(40).Select(f => new FileVM { F = f }).ToList();
            Show(root);
            Log.Info($"Ordner-Analyse {_scanPath}: {Fmt.Bytes(root.Bytes)} in {root.Files:N0} Dateien ({sw.Elapsed.TotalSeconds:0.0} s).");
        }
        catch (OperationCanceledException) { DeepHint = Loc.T("Sto.Cancelled"); }
        catch (Exception ex) { DeepHint = ex.Message; }
        finally
        {
            _progressTimer.Stop();
            DeepBusy = false;
            Raise(nameof(LargestFiles)); RaiseDeep();
        }
    }

    private void Show(FolderNode node)
    {
        _current = node;
        var max = Math.Max(1, node.Children.Count > 0 ? node.Children.Max(c => c.Bytes) : 1);
        Folders = node.Children.OrderByDescending(c => c.IsRest ? -1 : c.Bytes)
                               .Select(c => new FolderVM { Node = c, Ratio = Math.Max(0.01, (double)c.Bytes / max) }).ToList();
        RaiseDeep();
    }

    private void RaiseDeep()
    {
        foreach (var n in new[] { nameof(Folders), nameof(HasResult), nameof(NoResult), nameof(CurrentPath), nameof(CurrentSub), nameof(CanUp), nameof(ProgressText), nameof(ProgressPath) }) Raise(n);
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is FolderVM f && f.CanOpen) { Show(f.Node); PageScroll.ScrollToVerticalOffset(PageScroll.VerticalOffset); }
    }

    private void Up_Click(object sender, RoutedEventArgs e) { if (_current?.Parent is { } p) Show(p); }
    private void OpenCurrent_Click(object sender, RoutedEventArgs e) { if (_current != null) Launch(_current.Path, explorer: true); }

    private void ShowFile_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string path && File.Exists(path))
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true }); } catch (Exception ex) { Notifier.Warn(ex.Message); }
    }

    private static void Launch(string target, bool explorer = false)
    {
        try
        {
            if (explorer) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
            else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex) { Notifier.Warn(ex.Message); }
    }

    protected override void OnLanguageChanged()
    {
        base.OnLanguageChanged();
        LoadDrives(); ApplyFilter(); if (_current != null) Show(_current);
        Raise(nameof(LargestFiles));
    }
}
