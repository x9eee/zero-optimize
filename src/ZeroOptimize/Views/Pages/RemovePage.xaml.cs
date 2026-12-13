using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ZeroOptimize.Tweaks;
using ZeroOptimize.Tweaks.Actions;
using ZeroOptimize.UI;

namespace ZeroOptimize.Views.Pages;

public sealed record ActionRowVM(string Description, string Original, string Current, Brush CurrentBrush);
public sealed record HistoryRow(string Date, string Name, string Detail, string Status, Brush Brush);
public sealed record LogRow(string Date, string Action, string Name, string Detail, string User, Brush Brush);

public sealed class RecordVM : Observable
{
    public TweakRecord Rec { get; }
    public RecordVM(TweakRecord r) { Rec = r; }
    public string Name => Rec.Name;
    public string Meta => Loc.F("Remove.Meta", Fmt.Date(Rec.AppliedAt), Txt.Category(Rec.Category), Rec.User, Txt.Risk(Rec.Risk));
    public List<ActionRowVM> Actions { get; private set; } = new();
    private string _status = Loc.T("Status.Checking");
    public string StatusText { get => _status; private set => Set(ref _status, value); }
    private Brush _sb = UiRes.Brush("Brush.Text3");
    public Brush StatusBrush { get => _sb; private set => Set(ref _sb, value); }
    private bool _drifted, _busy;
    public bool IsDrifted { get => _drifted; private set => Set(ref _drifted, value); }
    public bool Busy { get => _busy; set => Set(ref _busy, value); }

    public ICommand RestoreCommand => new RelayCommand(async () => { Busy = true; try { await TweakUi.RevertAsync(Rec); } finally { Busy = false; } });
    public ICommand ForgetCommand => new RelayCommand(() =>
    {
        if (ZeroDialog.Confirm(Loc.T("Revert.Forget"), Loc.T("Revert.ForgetConfirm")).Ok) { TweakEngine.Instance.Forget(Rec.RecordId); Notifier.Show(Loc.T("Revert.Forgotten")); }
    });
    public ICommand OpenBackupCommand => new RelayCommand(() =>
    {
        if (Rec.BackupDir != null && Directory.Exists(Rec.BackupDir)) Shell.OpenFolder(Rec.BackupDir); else Notifier.Warn(Loc.T("Remove.NoBackup"));
    });

    public async Task LoadAsync()
    {
        var rows = new List<ActionRowVM>();
        var drift = false; var missing = false;
        await Task.Run(() =>
        {
            foreach (var ar in Rec.Actions)
            {
                var desc = Loc.Instance.Language == "en" ? ar.DescriptionEn : ar.DescriptionDe;
                try
                {
                    var a = TweakAction.FromRecord(ar);
                    var cur = a.Read();
                    var orig = new ActState(ar.Original);
                    var applied = new ActState(ar.Applied);
                    string brush = "Brush.Success";
                    if (cur.Missing) { missing = true; brush = "Brush.Danger"; }
                    else if (!a.Matches(cur, applied)) { if (a.Matches(cur, orig)) brush = "Brush.Text2"; else { drift = true; brush = "Brush.Warning"; } }
                    rows.Add(new ActionRowVM(desc, a.Format(orig), a.Format(cur), UiRes.Brush(brush)));
                }
                catch (Exception ex) { rows.Add(new ActionRowVM(desc, "?", ex.Message, UiRes.Brush("Brush.Danger"))); missing = true; }
            }
        });
        Actions = rows; Raise(nameof(Actions));
        IsDrifted = drift || missing;
        (StatusText, StatusBrush) = Rec.Status == RecordStatus.Partial ? (Loc.T("Status.Partial"), UiRes.Brush("Brush.Warning"))
            : missing ? (Loc.T("Remove.TargetMissing"), UiRes.Brush("Brush.Danger"))
            : drift ? (Loc.T("Status.Drifted"), UiRes.Brush("Brush.Warning"))
            : (Loc.T("Status.Applied"), UiRes.Brush("Brush.Success"));
    }
}

public partial class RemovePage : PageBase
{
    public ObservableCollection<TileVM> Tiles { get; } = new(TweakPage.Order.Select(o => new TileVM { Kind = o.Kind, Category = o.Cat }));
    public ObservableCollection<RecordVM> Records { get; } = new();
    public List<HistoryRow> History { get; private set; } = new();
    public List<LogRow> LogEntries { get; private set; } = new();
    private bool _tabTweaks = true, _tabHistory, _tabLog, _inCat;
    public bool TabTweaks { get => _tabTweaks; set { if (Set(ref _tabTweaks, value) && value) { _tabHistory = _tabLog = false; Refresh(); } } }
    public bool TabHistory { get => _tabHistory; set { if (Set(ref _tabHistory, value) && value) { _tabTweaks = _tabLog = false; Refresh(); } } }
    public bool TabLog { get => _tabLog; set { if (Set(ref _tabLog, value) && value) { _tabTweaks = _tabHistory = false; Refresh(); } } }
    public bool ShowTiles => _tabTweaks && !_inCat;
    public bool ShowCategory => _tabTweaks && _inCat;
    private TweakCategory _cat;
    public string CatTitle { get; private set; } = "";
    public string EmptyText { get; private set; } = "";
    public string Summary { get; private set; } = "";
    public bool HasApplied => TweakEngine.Instance.Applied.Count > 0;

    public RemovePage()
    {
        InitializeComponent();
        TweakEngine.Instance.Changed += () => Ui(Refresh);
    }

    public override void OnShown() => Refresh();

    private void Refresh()
    {
        foreach (var t in Tiles)
        {
            t.Applied = TweakEngine.Instance.Applied.Count(r => r.Category == t.Category);
            t.Refresh();
        }
        Summary = Loc.F("Remove.Summary", TweakEngine.Instance.Applied.Count);
        if (_tabTweaks && _inCat) _ = LoadCategory();
        if (_tabHistory)
            History = TweakEngine.Instance.History.Select(r => new HistoryRow(Fmt.Date(r.RevertedAt ?? r.AppliedAt), r.Name, r.Error ?? Txt.Category(r.Category),
                Loc.T("Record." + r.Status), UiRes.Brush(r.Status switch { RecordStatus.Failed => "Brush.Danger", RecordStatus.Reverted => "Brush.Success", _ => "Brush.Text2" }))).ToList();
        if (_tabLog)
            LogEntries = TweakEngine.ReadChangeLog().Select(e => new LogRow(Fmt.Date(e.Time), Loc.T("Log." + e.Action), e.Name, e.Detail, e.User,
                UiRes.Brush(e.Action switch { "Apply" => "Brush.Accent", "Fail" or "RevertFail" => "Brush.Danger", "Revert" or "RevertForced" => "Brush.Success", _ => "Brush.Text2" }))).ToList();
        foreach (var n in new[] { nameof(Summary), nameof(HasApplied), nameof(History), nameof(LogEntries), nameof(ShowTiles), nameof(ShowCategory), nameof(TabTweaks), nameof(TabHistory), nameof(TabLog) }) Raise(n);
    }

    private async Task LoadCategory()
    {
        CatTitle = Loc.T("Tile." + TweakPage.Order.First(o => o.Cat == _cat).Kind + ".Title") + " " + Loc.T("Remove.Suffix");
        var recs = TweakEngine.Instance.Applied.Where(r => r.Category == _cat).OrderByDescending(r => r.AppliedAt).ToList();
        Records.Clear();
        foreach (var r in recs) Records.Add(new RecordVM(r));
        EmptyText = Records.Count == 0 ? Loc.T("Remove.Empty") : "";
        Raise(nameof(CatTitle)); Raise(nameof(EmptyText));
        foreach (var r in Records.ToList()) await r.LoadAsync();
    }

    private void Open(string kind)
    {
        _cat = TweakPage.Order.First(o => o.Kind == kind).Cat;
        _inCat = true;
        Refresh();
    }

    private void Tile_Click(object sender, MouseButtonEventArgs e) { if ((sender as FrameworkElement)?.Tag is string k) Open(k); }
    private void TileOpen_Click(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.Tag is string k) Open(k); }
    private void Back_Click(object sender, RoutedEventArgs e) { _inCat = false; Refresh(); }

    private async void RevertAll_Click(object sender, RoutedEventArgs e) => await TweakUi.RevertManyAsync(TweakEngine.Instance.Applied.ToList());
    private async void RevertCategory_Click(object sender, RoutedEventArgs e) => await TweakUi.RevertManyAsync(TweakEngine.Instance.Applied.Where(r => r.Category == _cat).ToList());
    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        if (File.Exists(AppPaths.ChangeLogFile)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", Shell.Quote(AppPaths.ChangeLogFile)) { UseShellExecute = true });
        else Shell.OpenFolder(AppPaths.State);
    }
}
