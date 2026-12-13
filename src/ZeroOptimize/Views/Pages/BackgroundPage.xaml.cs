using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ZeroOptimize.Games;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;
using ZeroOptimize.UI.Controls;

namespace ZeroOptimize.Views.Pages;

/// <summary>Eine Zeile der Prozesstabelle (eine App mit allen Prozessen). Wird zwischen den Messungen aktualisiert, nicht neu erzeugt.</summary>
public sealed class BgRow : Observable
{
    public string Name { get; init; } = "";
    private string _countText = "", _title = "", _cat = "", _cpu = "", _ram = "", _disk = "", _verdict = "", _reason = "";
    private Brush? _cpuBrush, _vFg, _vBg; private ImageSource? _icon; private bool _locked;
    public string CountText { get => _countText; set => Set(ref _countText, value); }
    public string Title { get => _title; set => Set(ref _title, value); }
    public string CategoryText { get => _cat; set => Set(ref _cat, value); }
    public string Cpu { get => _cpu; set => Set(ref _cpu, value); }
    public string Ram { get => _ram; set => Set(ref _ram, value); }
    public string Disk { get => _disk; set => Set(ref _disk, value); }
    public string VerdictText { get => _verdict; set => Set(ref _verdict, value); }
    public string Reason { get => _reason; set => Set(ref _reason, value); }
    public Brush? CpuBrush { get => _cpuBrush; set => Set(ref _cpuBrush, value); }
    public Brush? VerdictFg { get => _vFg; set => Set(ref _vFg, value); }
    public Brush? VerdictBg { get => _vBg; set => Set(ref _vBg, value); }
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }
    public bool Locked { get => _locked; set => Set(ref _locked, value); }
    public ProcGroup Group { get; set; } = new();
    public bool IconTried { get; set; }
}

public sealed record BaRow(string Label, string Before, string After, string Delta, Brush DeltaFg, Brush DeltaBg);
public sealed record ResultLine(Geometry Icon, Brush Brush, string Text);

public partial class BackgroundPage : PageBase, INavigable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly BackgroundOptimizer.CpuMeter _cpuMeter = new();
    private readonly Dictionary<string, BgRow> _rowMap = new(StringComparer.OrdinalIgnoreCase);
    private List<ProcGroup> _groups = new();
    private BgSnapshot? _snap;
    private BgSnapshot? _beforeRun;
    private bool _sampling, _warmed;
    private int _tweakOps = -1;
    private DateTime? _analyzedAt;

    public ObservableCollection<BgRow> Rows { get; } = new();
    public ObservableCollection<Opportunity> Ops { get; } = new();
    public List<BaRow> BaRows { get; private set; } = new();
    public List<ResultLine> ResultLines { get; private set; } = new();

    public BackgroundPage()
    {
        InitializeComponent();
        _timer.Tick += async (_, _) => await SampleAsync();
        GameModeService.Instance.Changed += () => Ui(RaiseGm);
        GameAutoWatcher.Changed += () => Ui(RaiseGm);
        BackgroundOptimizer.Changed += () => Ui(RaiseState);
        TweakEngine.Instance.Changed += () => Ui(() => Raise(nameof(CanRestore)));
        RaiseState();
    }

    public override void OnShown()
    {
        _timer.Start();
        _ = SampleAsync();
        RaiseGm(); RaiseState();
    }

    public override void OnHidden() => _timer.Stop();

    public void NavigateTo(object arg)
    {
        if (arg is "analysis") TabAnalysis = true;
        else if (arg is "processes") TabProcesses = true;
        else if (arg is "optimize") Optimize_Click(this, new RoutedEventArgs());
    }

    // =========================================================== Messung (alle 2 s, nur solange die Seite sichtbar ist)
    private async Task SampleAsync()
    {
        if (_sampling) return;
        _sampling = true;
        try
        {
            var (groups, snap) = await Task.Run(() =>
            {
                var list = ProcessMonitor.Sample();
                var cpu = _cpuMeter.Next();
                var g = BackgroundOptimizer.Group(list.Where(p => p.Pid != 0));
                return (g, BackgroundOptimizer.Snapshot(g, list.Count, cpu));
            });
            _groups = groups; _snap = snap;
            if (!_warmed) { _warmed = true; _ = WarmOpportunitiesAsync(); }
            UpdateRows();
            RaiseStats();
        }
        catch (Exception ex) { Log.Warn("Hintergrund-Messung: " + ex.Message); }
        finally { _sampling = false; }
    }

    /// <summary>Einmalig im Hintergrund: offene Hintergrund-Einstellungen zaehlen (fuer die Kachel "Moeglichkeiten").</summary>
    private async Task WarmOpportunitiesAsync()
    {
        try
        {
            var ops = await BackgroundOptimizer.AnalyzeAsync(_groups);
            _tweakOps = ops.Count(o => o.Tweak != null);
            RaiseStats();
        }
        catch { }
    }

    private int LiveProcessOps => _groups.Count(g => g.CanEnd && !g.HasWindow &&
        (g.Verdict == ProcVerdict.Unneeded || g.Verdict == ProcVerdict.Optional && (g.Cpu >= 5 || g.Ram >= 400L * 1024 * 1024)));

    private void UpdateRows()
    {
        var f = Filter.Trim();
        IEnumerable<ProcGroup> q = _groups;
        if (FilterBackground) q = q.Where(g => !g.HasWindow && g.MinSession != 0);
        if (f.Length > 0) q = q.Where(g => g.Name.Contains(f, StringComparison.OrdinalIgnoreCase) || g.Title.Contains(f, StringComparison.OrdinalIgnoreCase));
        q = _sort switch
        {
            "ram" => q.OrderByDescending(g => g.Ram),
            "disk" => q.OrderByDescending(g => g.Disk).ThenByDescending(g => g.Cpu),
            "name" => q.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            _ => q.OrderByDescending(g => g.Cpu).ThenByDescending(g => g.Ram),
        };
        var desired = new List<BgRow>();
        var iconBudget = 20; // Programmsymbole schrittweise laden, damit die Oberflaeche nie stockt
        foreach (var g in q)
        {
            if (!_rowMap.TryGetValue(g.Name, out var row)) { row = new BgRow { Name = g.Name }; _rowMap[g.Name] = row; }
            Fill(row, g, ref iconBudget);
            desired.Add(row);
        }
        // Liste synchronisieren statt neu setzen: Scrollposition und Auswahl bleiben erhalten
        var keep = desired.ToHashSet();
        for (int i = Rows.Count - 1; i >= 0; i--) if (!keep.Contains(Rows[i])) Rows.RemoveAt(i);
        for (int i = 0; i < desired.Count; i++)
        {
            var cur = Rows.IndexOf(desired[i]);
            if (cur < 0) Rows.Insert(i, desired[i]);
            else if (cur != i) Rows.Move(cur, i);
        }
        foreach (var k in _rowMap.Keys.Where(k => !_groups.Any(g => g.Name.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList()) _rowMap.Remove(k);
        Raise(nameof(CanEndSelected));
    }

    private static void Fill(BgRow r, ProcGroup g, ref int iconBudget)
    {
        r.Group = g;
        r.CountText = g.Count > 1 ? $"×{g.Count}" : "";
        r.Title = g.Title;
        r.CategoryText = Loc.T("Bg.Cat." + g.Category);
        r.Cpu = $"{g.Cpu:0.0} %";
        r.CpuBrush = UiRes.Brush(g.Cpu >= 25 ? "Brush.Danger" : g.Cpu >= 8 ? "Brush.Warning" : "Brush.Text");
        r.Ram = Fmt.Bytes(g.Ram);
        r.Disk = g.Disk >= 1024 ? Fmt.Bytes(g.Disk) + "/s" : "0";
        r.Reason = g.Reason.ToString();
        r.Locked = !g.CanEnd;
        r.VerdictText = Loc.T("Bg.Verdict." + g.Verdict);
        var (fg, bg) = g.Verdict switch
        {
            ProcVerdict.Required => ("Brush.Text2", "Brush.AccentFaint"),
            ProcVerdict.InUse => ("Brush.Info", "Brush.InfoSoft"),
            ProcVerdict.Optional => ("Brush.Accent", "Brush.AccentSoft"),
            ProcVerdict.Unneeded => ("Brush.Warning", "Brush.WarningSoft"),
            _ => ("Brush.Text3", "Brush.Inset"),
        };
        r.VerdictFg = UiRes.Brush(fg); r.VerdictBg = UiRes.Brush(bg);
        if (r.Icon == null && g.Pids.Count > 0 && iconBudget > 0 && !r.IconTried) { iconBudget--; r.IconTried = true; r.Icon = ProcIcons.Get(g.Pids[0], g.Name); }
    }

    /// <summary>Mausrad ueber Listen scrollt die ganze Seite (die Listen selbst scrollen nicht).</summary>
    private void Nested_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        PageScroll.ScrollToVerticalOffset(PageScroll.VerticalOffset - e.Delta * 0.6);
        e.Handled = true;
    }

    // =========================================================== Kennzahlen
    public string StatProcesses => _snap == null ? "–" : _snap.Processes.ToString();
    public string StatProcessesSub => _snap == null ? "" : Loc.F("Bg.Stat.ProcessesSub", _groups.Count(g => g.HasWindow), _snap.BackgroundApps);
    public string StatCpu => _snap == null || double.IsNaN(_snap.CpuPct) ? "–" : $"{_snap.CpuPct:0} %";
    public double CpuValue => _snap == null || double.IsNaN(_snap.CpuPct) ? 0 : _snap.CpuPct;
    public string StatRam => _snap == null ? "–" : $"{_snap.RamUsedBytes / 1073741824.0:0.0} / {Math.Round(_snap.RamTotalBytes / 1073741824.0):0} GB";
    public double RamValue => _snap?.RamPct ?? 0;
    public string StatLoad => _snap == null ? "–" : $"{_snap.BackgroundCpu:0.0} %";
    public string StatLoadSub => _snap == null ? "" : Loc.F("Bg.Stat.LoadSub", Fmt.Bytes(_snap.BackgroundRam));
    public string StatOpportunities => _snap == null ? "–" : (LiveProcessOps + Math.Max(0, _tweakOps)).ToString();
    public string StatOpportunitiesSub => _analyzedAt is { } t ? Loc.F("Bg.Stat.AnalyzedAt", t.ToString("HH:mm")) : Loc.T(_tweakOps < 0 ? "Bg.Stat.Counting" : "Bg.Stat.Live");
    public string StatOptimized => BackgroundOptimizer.State.OptimizedTotal.ToString();
    public string StatOptimizedSub => BackgroundOptimizer.State.LastRun is { } d ? Loc.F("Bg.Stat.LastRun", Fmt.Date(d)) : Loc.T("Bg.Stat.Never");

    private void RaiseStats()
    {
        foreach (var n in new[] { nameof(StatProcesses), nameof(StatProcessesSub), nameof(StatCpu), nameof(CpuValue), nameof(StatRam), nameof(RamValue),
                                  nameof(StatLoad), nameof(StatLoadSub), nameof(StatOpportunities), nameof(StatOpportunitiesSub) }) Raise(n);
    }

    private void RaiseState()
    {
        var s = BackgroundOptimizer.State;
        var rows = new List<BaRow>();
        if (s.Before is { } b && s.After is { } a)
        {
            rows.Add(Ba(Loc.T("Bg.Stat.Processes"), b.Processes, a.Processes, v => v.ToString("0"), v => v.ToString("+0;-0;0")));
            rows.Add(Ba(Loc.T("Bg.BaRam"), b.RamUsedBytes, a.RamUsedBytes, v => Fmt.Bytes(v), v => (v > 0 ? "+" : v < 0 ? "−" : "") + Fmt.Bytes(Math.Abs(v)), 64L * 1024 * 1024));
            rows.Add(Ba(Loc.T("Bg.BaBgCpu"), b.BackgroundCpu, a.BackgroundCpu, v => $"{v:0.0} %", v => $"{v:+0.0;-0.0;0} %", 0.5));
            rows.Add(Ba(Loc.T("Bg.BaBgApps"), b.BackgroundApps, a.BackgroundApps, v => v.ToString("0"), v => v.ToString("+0;-0;0")));
        }
        BaRows = rows;
        Raise(nameof(BaRows)); Raise(nameof(NoRunYet)); Raise(nameof(BaWhen)); Raise(nameof(StatOptimized)); Raise(nameof(StatOptimizedSub)); Raise(nameof(CanRestore));
    }

    private static BaRow Ba(string label, double before, double after, Func<double, string> fmt, Func<double, string> fmtDelta, double tolerance = 0.5)
    {
        var d = after - before;
        var (fg, bg) = d < -tolerance ? ("Brush.Success", "Brush.SuccessSoft") : d > tolerance ? ("Brush.Warning", "Brush.WarningSoft") : ("Brush.Text2", "Brush.AccentFaint");
        return new BaRow(label, fmt(before), fmt(after), Math.Abs(d) <= tolerance ? "≈ 0" : fmtDelta(d), UiRes.Brush(fg), UiRes.Brush(bg));
    }

    public bool NoRunYet => BackgroundOptimizer.State.Before == null;
    public string BaWhen => BackgroundOptimizer.State.LastRun is { } d ? Loc.F("Bg.BaWhen", Fmt.Date(d)) : "";
    public bool CanRestore => NotBusy && BackgroundOptimizer.HasChanges;

    // =========================================================== Gaming Mode
    private static bool GmRunning => GameModeService.Instance.State != GameModeState.Idle;
    public string GmChip => Loc.T(GmRunning ? "Bg.GmChipOn" : GameAutoWatcher.Armed ? "Bg.GmChipArmed" : "Bg.GmChipOff");
    public Brush GmChipFg => UiRes.Brush(GmRunning ? "Brush.Success" : GameAutoWatcher.Armed ? "Brush.Accent" : "Brush.Text2");
    public Brush GmChipBg => UiRes.Brush(GmRunning ? "Brush.SuccessSoft" : GameAutoWatcher.Armed ? "Brush.AccentSoft" : "Brush.AccentFaint");
    public string GmStatus => GmRunning ? GameModeService.Instance.StatusText : Loc.T(GameAutoWatcher.Armed ? "Bg.GmArmedText" : "Bg.GmIdleText");
    public string GmButton => Loc.T(GmRunning ? "Bg.GmStop" : GameAutoWatcher.Armed ? "Bg.GmDisarm" : "Bg.GmActivate");

    public bool GmAuto
    {
        get => AppSettings.Current.GameModeAuto;
        set
        {
            AppSettings.Current.GameModeAuto = value; AppSettings.Save();
            if (value) { _ = Task.Run(() => { try { GameScanner.Scan(); } catch { } }); GameAutoWatcher.Arm(); }
            else GameAutoWatcher.Disarm();
            Raise(); RaiseGm();
        }
    }

    public bool GmLowerBackground
    {
        get => AppSettings.Current.GameModeLowerBackground;
        set { AppSettings.Current.GameModeLowerBackground = value; AppSettings.Save(); Raise(); }
    }

    private void RaiseGm()
    {
        foreach (var n in new[] { nameof(GmChip), nameof(GmChipFg), nameof(GmChipBg), nameof(GmStatus), nameof(GmButton), nameof(GmAuto) }) Raise(n);
    }

    private async void GameMode_Click(object sender, RoutedEventArgs e)
    {
        var gm = GameModeService.Instance;
        if (GmRunning) { gm.Stop(); return; }
        if (GameAutoWatcher.Armed) { GameAutoWatcher.Disarm(); return; }
        var (game, pid) = await Task.Run(GameAutoWatcher.FindRunningGame);
        if (game != null)
        {
            Notifier.Show(Loc.F("GM.AutoDetected", game.Name));
            await gm.AttachAsync(game, pid, auto: false);
        }
        else
        {
            _ = Task.Run(() => { try { GameScanner.Scan(); } catch { } });
            GameAutoWatcher.Arm();
            Notifier.Show(Loc.T("Bg.GmArmedToast"));
        }
        RaiseGm();
    }

    private void GmSettings_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("extras", "gamemode");

    // =========================================================== Tabs / Filter / Sortierung
    private bool _tabProcesses = true;
    public bool TabProcesses { get => _tabProcesses; set { if (_tabProcesses == value) return; _tabProcesses = value; Raise(); Raise(nameof(TabAnalysis)); } }
    public bool TabAnalysis { get => !_tabProcesses; set => TabProcesses = !value; }

    private string _filter = "";
    public string Filter { get => _filter; set { if (Set(ref _filter, value)) UpdateRows(); } }
    private bool _filterBackground;
    public bool FilterAll { get => !_filterBackground; set { if (value) { _filterBackground = false; Raise(nameof(FilterBackground)); Raise(); UpdateRows(); } } }
    public bool FilterBackground { get => _filterBackground; set { if (value) { _filterBackground = true; Raise(nameof(FilterAll)); Raise(); UpdateRows(); } } }
    private string _sort = "cpu";
    private void SetSort(string s) { _sort = s; Raise(nameof(SortCpu)); Raise(nameof(SortRam)); Raise(nameof(SortDisk)); Raise(nameof(SortName)); UpdateRows(); }
    public bool SortCpu { get => _sort == "cpu"; set { if (value) SetSort("cpu"); } }
    public bool SortRam { get => _sort == "ram"; set { if (value) SetSort("ram"); } }
    public bool SortDisk { get => _sort == "disk"; set { if (value) SetSort("disk"); } }
    public bool SortName { get => _sort == "name"; set { if (value) SetSort("name"); } }

    private BgRow? _selected;
    public BgRow? Selected { get => _selected; set { Set(ref _selected, value); Raise(nameof(CanEndSelected)); } }
    public bool CanEndSelected => _selected?.Group.CanEnd == true;

    private async void End_Click(object sender, RoutedEventArgs e)
    {
        var row = _selected;
        if (row == null || !row.Group.CanEnd) return;
        var g = row.Group;
        var text = Loc.F("Bg.EndText", g.Name, g.Count) + (g.HasWindow ? " " + Loc.T("Bg.EndUnsaved") : "");
        if (!ZeroDialog.Confirm(Loc.T("Bg.EndTitle"), text, new[] { g.Reason.ToString() }, Loc.T("Info.EndProcess"), null, null, false, danger: true).Ok) return;
        var (ok, msg, _) = await Task.Run(() => BackgroundOptimizer.CloseGroup(g.Name));
        if (ok)
        {
            JsonStore.AppendLine(AppPaths.ChangeLogFile, new ChangeLogEntry { Action = "ProcessClosed", Name = g.Name, Detail = Loc.T("Bg.ManualEnd"), User = Auth.AuthService.Current?.DisplayName ?? "" });
            Notifier.Success(Loc.F("Bg.Ended", g.Name));
        }
        else Notifier.Warn(msg == "skip" ? Loc.T("Proc.Protected") : msg);
        await SampleAsync();
    }

    // =========================================================== Analyse und Optimierung
    private enum Mode { Empty, Review, Result }
    private Mode _mode = Mode.Empty;
    private void SetMode(Mode m) { _mode = m; Raise(nameof(ShowEmpty)); Raise(nameof(ShowReview)); Raise(nameof(ShowResult)); }
    public bool ShowEmpty => _mode == Mode.Empty;
    public bool ShowReview => _mode == Mode.Review;
    public bool ShowResult => _mode == Mode.Result;
    private string _emptyText = Loc.T("Bg.EmptyStart");
    public string EmptyText { get => _emptyText; set => Set(ref _emptyText, value); }
    public string ReviewTitle => Loc.F("Bg.ReviewTitle", Ops.Count);
    public bool HasOps => Ops.Count > 0 && _mode == Mode.Review;
    public string OpsCount => Ops.Count.ToString();
    public int SelectedCount => Ops.Count(o => o.IsChecked);
    public string ApplyText => Loc.F("Bg.ApplySelection", SelectedCount);
    public bool CanApplySelection => NotBusy && SelectedCount > 0;
    public string ResultTitle { get; private set; } = "";
    public string ResultSub { get; private set; } = "";

    private bool _busy;
    public bool Busy { get => _busy; set { if (Set(ref _busy, value)) { Raise(nameof(NotBusy)); Raise(nameof(CanApplySelection)); Raise(nameof(CanRestore)); } } }
    public bool NotBusy => !_busy;

    private void Optimize_Click(object sender, RoutedEventArgs e) => _ = RunAnalysisAsync(preselect: true);
    private void Analyze_Click(object sender, RoutedEventArgs e) => _ = RunAnalysisAsync(preselect: false);

    private async Task RunAnalysisAsync(bool preselect)
    {
        if (Busy) return;
        Busy = true;
        TabAnalysis = true;
        EmptyText = Loc.T("Bg.Analyzing"); SetMode(Mode.Empty);
        try
        {
            var (groups, snap) = await BackgroundOptimizer.SampleAsync();
            _beforeRun = snap; _groups = groups; _snap = snap;
            var ops = await BackgroundOptimizer.AnalyzeAsync(groups);
            if (!preselect) foreach (var o in ops) o.IsChecked = false;
            foreach (var o in Ops) o.PropertyChanged -= OnOpChanged;
            Ops.Clear();
            foreach (var o in ops) { o.PropertyChanged += OnOpChanged; Ops.Add(o); }
            _tweakOps = ops.Count(o => o.Tweak != null);
            _analyzedAt = DateTime.Now;
            if (Ops.Count == 0) { EmptyText = Loc.T("Bg.AllClean"); SetMode(Mode.Empty); }
            else SetMode(Mode.Review);
            _ = Dispatcher.BeginInvoke(() => AnalysisPanel.BringIntoView(), DispatcherPriority.Loaded);
            Log.Info($"Hintergrund-Analyse: {ops.Count} Moeglichkeiten ({ops.Count(o => o.Preselected)} empfohlen).");
        }
        catch (Exception ex) { Log.Error("Hintergrund-Analyse", ex); EmptyText = ex.Message; SetMode(Mode.Empty); }
        finally
        {
            Busy = false;
            RaiseOps(); RaiseStats(); UpdateRows();
        }
    }

    /// <summary>Selbsttest: Analyse mit Vorauswahl anzeigen, ohne etwas auszufuehren.</summary>
    internal Task AnalyzeForTestAsync() => RunAnalysisAsync(preselect: true);

    private void OnOpChanged(object? s, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(Opportunity.IsChecked)) RaiseOps(); }
    private void RaiseOps()
    {
        foreach (var n in new[] { nameof(ReviewTitle), nameof(HasOps), nameof(OpsCount), nameof(SelectedCount), nameof(ApplyText), nameof(CanApplySelection) }) Raise(n);
    }

    private void SelectRecommended_Click(object sender, RoutedEventArgs e) { foreach (var o in Ops) o.IsChecked = o.Preselected; }
    private void SelectNone_Click(object sender, RoutedEventArgs e) { foreach (var o in Ops) o.IsChecked = false; }
    private void CancelReview_Click(object sender, RoutedEventArgs e) { EmptyText = Loc.T("Bg.EmptyStart"); SetMode(Mode.Empty); RaiseOps(); }

    private async void ApplySelection_Click(object sender, RoutedEventArgs e)
    {
        var sel = Ops.Where(o => o.IsChecked).ToList();
        if (sel.Count == 0 || _beforeRun == null) return;
        var hasTweaks = sel.Any(o => o.Tweak != null);
        var rpText = hasTweaks && Elevation.IsElevated && AppSettings.Current.RestorePoints != RestorePointPolicy.Never ? Loc.T("Restore.Checkbox") : null;
        var details = sel.Select(o => $"{o.KindText}: {o.Title}").ToList();
        var r = ZeroDialog.Confirm(Loc.T("Bg.ConfirmTitle"), Loc.F("Bg.ConfirmText", sel.Count), details, Loc.T("Bg.ConfirmButton"), null, rpText, true);
        if (!r.Ok) return;
        Busy = true;
        try
        {
            var res = await BackgroundOptimizer.ExecuteAsync(sel, _beforeRun, rpText != null && r.Checked);
            var lines = new List<ResultLine>();
            lines.AddRange(res.Done.Select(t => new ResultLine(Icons.Check, UiRes.Brush("Brush.Success"), t)));
            lines.AddRange(res.Skipped.Select(t => new ResultLine(Icons.Lock, UiRes.Brush("Brush.Text2"), Loc.F("Bg.SkippedLine", t))));
            lines.AddRange(res.Failed.Select(t => new ResultLine(Icons.Warning, UiRes.Brush("Brush.Warning"), t)));
            ResultLines = lines;
            ResultTitle = Loc.F("Bg.ResultTitle", res.Done.Count);
            ResultSub = res.After == null ? "" : Loc.F("Bg.ResultSub",
                Fmt.Bytes(Math.Max(0, res.Before!.RamUsedBytes - res.After.RamUsedBytes)),
                Math.Max(0, res.Before.BackgroundCpu - res.After.BackgroundCpu).ToString("0.0"),
                Math.Max(0, res.Before.Processes - res.After.Processes));
            Raise(nameof(ResultLines)); Raise(nameof(ResultTitle)); Raise(nameof(ResultSub));
            SetMode(Mode.Result);
            _ = Dispatcher.BeginInvoke(() => AnalysisPanel.BringIntoView(), DispatcherPriority.Loaded);
            if (res.Done.Count > 0) Notifier.Success(ResultTitle);
        }
        catch (Exception ex) { Log.Error("Hintergrund-Optimierung", ex); ZeroDialog.Error(Loc.T("Bg.ConfirmTitle"), ex.Message); }
        finally
        {
            Busy = false;
            RaiseOps(); RaiseState();
            _ = WarmOpportunitiesAsync();
            await SampleAsync();
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        var s = BackgroundOptimizer.State;
        var recs = s.AppliedTweakIds.Select(id => TweakEngine.Instance.RecordFor(id)).Where(r => r != null).Select(r => r!).ToList();
        var apps = s.ClosedApps.Where(a => a.Relaunch && File.Exists(a.Path)).ToList();
        if (recs.Count == 0 && apps.Count == 0) { ZeroDialog.Info(Loc.T("Bg.Restore"), Loc.T("Bg.NothingToRestore")); RaiseState(); return; }
        var details = recs.Select(r => Loc.T("Bg.RestoreSetting") + ": " + r.Name).Concat(apps.Select(a => Loc.T("Bg.RestoreApp") + ": " + a.Name)).ToList();
        var r = ZeroDialog.Confirm(Loc.T("Bg.Restore"), Loc.T("Bg.RestoreText"), details, Loc.T("Bg.RestoreButton"), null,
                                   apps.Count > 0 ? Loc.F("Bg.RelaunchApps", apps.Count) : null, true);
        if (!r.Ok) return;
        Busy = true;
        try
        {
            var (reverted, relaunched) = await BackgroundOptimizer.RestoreAsync(apps.Count > 0 && r.Checked);
            Notifier.Success(Loc.F("Bg.Restored", reverted, relaunched));
        }
        finally { Busy = false; RaiseState(); _ = WarmOpportunitiesAsync(); }
    }

    protected override void OnLanguageChanged()
    {
        base.OnLanguageChanged();
        foreach (var g in _groups) BackgroundOptimizer.Judge(g);
        UpdateRows(); RaiseState();
    }
}
