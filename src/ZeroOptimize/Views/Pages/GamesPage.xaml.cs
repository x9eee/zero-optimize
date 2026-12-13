using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ZeroOptimize.Analysis;
using ZeroOptimize.Games;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;

namespace ZeroOptimize.Views.Pages;

public sealed class GameCardVM : Observable
{
    public GameInfo Game { get; }
    public GameCardVM(GameInfo g)
    {
        Game = g;
        var hue = (uint)g.Name.Aggregate(17, (h, c) => h * 31 + c) % 360;
        Gradient = new LinearGradientBrush(FromHsv(hue, 0.65, 0.55), FromHsv((hue + 50) % 360, 0.75, 0.22), new Point(0, 0), new Point(1, 1));
        Gradient.Freeze();
    }
    public string Name => Game.Name;
    public string Launcher => Game.Launcher;
    public string Initials => string.Concat(Game.Name.Split(' ', ':', '-').Where(p => p.Length > 0 && char.IsLetterOrDigit(p[0])).Take(2).Select(p => char.ToUpperInvariant(p[0])));
    public LinearGradientBrush Gradient { get; }
    private ImageSource? _cover, _icon;
    public ImageSource? Cover { get => _cover; set { Set(ref _cover, value); Raise(nameof(HasCover)); } }
    public bool HasCover => _cover != null;
    public ImageSource? ExeIcon { get => _icon; set => Set(ref _icon, value); }
    private string _status = "";
    public string StatusText { get => _status; set => Set(ref _status, value); }
    private Brush _sb = Brushes.Gray;
    public Brush StatusBrush { get => _sb; set => Set(ref _sb, value); }

    private static Color FromHsv(double h, double s, double v)
    {
        var c = v * s; var x = c * (1 - Math.Abs(h / 60 % 2 - 1)); var m = v - c;
        var (r, g, b) = h < 60 ? (c, x, 0d) : h < 120 ? (x, c, 0d) : h < 180 ? (0d, c, x) : h < 240 ? (0d, x, c) : h < 300 ? (x, 0d, c) : (c, 0d, x);
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }

    public void LoadImages()
    {
        try
        {
            if (Game.CoverPath != null && File.Exists(Game.CoverPath))
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 360; bi.UriSource = new Uri(Game.CoverPath); bi.EndInit(); bi.Freeze();
                Cover = bi;
            }
        }
        catch { }
        try
        {
            if (Game.ExePath != null && File.Exists(Game.ExePath))
            {
                using var ico = System.Drawing.Icon.ExtractAssociatedIcon(Game.ExePath);
                if (ico != null)
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    ExeIcon = src;
                }
            }
        }
        catch { }
    }

    public void UpdateStatus()
    {
        var defs = TweakEngine.Instance.Definitions.Where(d => d.GameKey == Game.Key).ToList();
        var applied = defs.Count(d => TweakEngine.Instance.RecordFor(d.Id) != null);
        StatusText = defs.Count == 0 ? Loc.T("Game.NoProfile") : Loc.F("Game.Optimized", applied, defs.Count);
        StatusBrush = UiRes.Brush(defs.Count == 0 ? "Brush.Text3" : applied > 0 ? "Brush.Success" : "Brush.Warning");
    }
}

public sealed record ReqRow(string Key, string Value, Brush Brush);

public partial class GamesPage : PageBase, INavigable
{
    private List<GameCardVM> _all = new();
    public ObservableCollection<GameCardVM> Cards { get; } = new();
    private string _search = "", _launcher = "";
    public string Search { get => _search; set { if (Set(ref _search, value)) Filter(); } }
    public string CountText { get; private set; } = "";
    public bool Empty => Cards.Count == 0;
    private GameCardVM? _sel;
    public GameCardVM? Selected { get => _sel; set { Set(ref _sel, value); Raise(nameof(HasSelection)); Raise(nameof(DetailWidth)); _ = LoadDetail(); } }
    public bool HasSelection => _sel != null;
    public GridLength DetailWidth => _sel != null ? new GridLength(440) : new GridLength(0);
    public string DetailInfo { get; private set; } = "";
    public List<ReqRow> ReqRows { get; private set; } = new();
    public List<ReqRow> Issues { get; private set; } = new();
    public ObservableCollection<TweakItemVM> BoostItems { get; } = new();
    public bool NoBoost => BoostItems.Count == 0;
    private bool _loaded;

    public GamesPage()
    {
        InitializeComponent();
        TweakEngine.Instance.Changed += () => Ui(() => { foreach (var c in _all) c.UpdateStatus(); RefreshBoost(); });
    }

    public override async void OnShown()
    {
        if (!_loaded) { _loaded = true; await Load(false); }
    }

    private async Task Load(bool rescan)
    {
        var ctx = SystemContext.Current ?? await SystemContext.BuildAsync();
        if (rescan)
        {
            await Task.Run(() => GameScanner.Scan(true));
            ctx = await SystemContext.BuildAsync();
            await Task.Run(() => TweakEngine.Instance.Rebuild(ctx));
        }
        else if (TweakEngine.Instance.Definitions.Count == 0) await Task.Run(() => TweakEngine.Instance.Rebuild(ctx));
        _all = ctx.Games.Select(g => new GameCardVM(g)).ToList();
        foreach (var c in _all) c.UpdateStatus();
        Filter();
        TrySelectPending();
        await Task.Run(() => { foreach (var c in _all) c.LoadImages(); });
    }

    // Direktsprung aus dem Dashboard (Spiel-Kachel)
    private string? _pendingKey;
    public void NavigateTo(object arg)
    {
        if (arg is string k) { _pendingKey = k; TrySelectPending(); }
    }
    private void TrySelectPending()
    {
        if (_pendingKey == null) return;
        var c = _all.FirstOrDefault(x => x.Game.Key == _pendingKey);
        if (c != null) { Selected = c; _pendingKey = null; }
    }

    private void Filter()
    {
        IEnumerable<GameCardVM> q = _all;
        if (!string.IsNullOrWhiteSpace(_search)) q = q.Where(c => c.Name.Contains(_search, StringComparison.OrdinalIgnoreCase));
        if (_launcher == "*") q = q.Where(c => c.Launcher is not ("Steam" or "Epic Games" or "Riot Games"));
        else if (_launcher != "") q = q.Where(c => c.Launcher == _launcher);
        Cards.Clear();
        foreach (var c in q) Cards.Add(c);
        CountText = Loc.F("Game.Count", Cards.Count, _all.Count);
        Raise(nameof(CountText)); Raise(nameof(Empty));
    }

    private void Filter_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string t }) { _launcher = t; if (_loaded) Filter(); }
    }

    private void Card_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) { if ((sender as FrameworkElement)?.Tag is GameCardVM c) Selected = c; }
    private void CloseDetail_Click(object sender, RoutedEventArgs e) => Selected = null;

    private async Task LoadDetail()
    {
        BoostItems.Clear(); ReqRows = new(); Issues = new(); DetailInfo = "";
        var c = _sel;
        if (c == null) { Raise(nameof(ReqRows)); Raise(nameof(Issues)); Raise(nameof(NoBoost)); return; }
        var g = c.Game;
        var ctx = SystemContext.Current;
        var hw = ctx?.Hw ?? HardwareInfo.Cached;
        DetailInfo = $"{g.InstallDir}\n{(g.ExePath != null ? Path.GetFileName(g.ExePath) : Loc.T("Game.NoExe"))}{(g.HasAntiCheat ? " · Anti-Cheat: " + g.AntiCheat : "")}";

        // Hardwareanforderungen (integrierte Richtwerte)
        var k = g.Known;
        var ramGb = (hw?.RamTotal ?? 0) / 1073741824.0;
        var vramGb = (hw?.PrimaryGpu?.VramBytes ?? 0) / 1073741824.0;
        Brush Cmp(double have, int min, int rec) => UiRes.Brush(have + 0.3 >= rec ? "Brush.Success" : have + 0.3 >= min ? "Brush.Warning" : "Brush.Danger");
        var rows = new List<ReqRow>();
        if (k != null)
        {
            rows.Add(new(Loc.F("Game.ReqRam", k.MinRamGb, k.RecRamGb), $"{ramGb:0} GB", Cmp(ramGb, k.MinRamGb, k.RecRamGb)));
            rows.Add(new(Loc.F("Game.ReqVram", k.MinVramGb, k.RecVramGb), $"{vramGb:0} GB", Cmp(vramGb, k.MinVramGb, k.RecVramGb)));
            rows.Add(new(Loc.T("Game.ReqSource"), Loc.T("Game.ReqBuiltIn"), UiRes.Brush("Brush.Text3")));
        }
        else rows.Add(new(Loc.T("Game.ReqUnknown"), "—", UiRes.Brush("Brush.Text3")));
        ReqRows = rows;

        // Moegliche Performance-Probleme
        var issues = new List<ReqRow>();
        var drive = hw?.Drives.FirstOrDefault(d => g.InstallDir.StartsWith(d.Letter, StringComparison.OrdinalIgnoreCase));
        if (drive?.Media == DriveMedia.Hdd) issues.Add(new("", Loc.T("Game.Issue.Hdd"), UiRes.Brush("Brush.Warning")));
        if (drive != null && drive.UsedPct > 92) issues.Add(new("", Loc.F("Game.Issue.Full", drive.Letter), UiRes.Brush("Brush.Warning")));
        if (k != null && ramGb + 0.3 < k.RecRamGb) issues.Add(new("", Loc.T("Game.Issue.Ram"), UiRes.Brush("Brush.Warning")));
        if (k != null && vramGb > 0 && vramGb + 0.3 < k.RecVramGb) issues.Add(new("", Loc.T("Game.Issue.Vram"), UiRes.Brush("Brush.Warning")));
        if (ctx?.HasHybridGpu == true && TweakEngine.Instance.RecordFor($"game:{g.Key}:gpupref") == null) issues.Add(new("", Loc.T("Game.Issue.Hybrid"), UiRes.Brush("Brush.Danger")));
        if (hw?.Displays.Any(d => d.MaxHz > d.CurrentHz) == true) issues.Add(new("", Loc.T("Game.Issue.Refresh"), UiRes.Brush("Brush.Warning")));
        if (g.ExePath == null) issues.Add(new("", Loc.T("Game.Issue.NoExe"), UiRes.Brush("Brush.Text3")));
        if (issues.Count == 0) issues.Add(new("", Loc.T("Game.Issue.None"), UiRes.Brush("Brush.Success")));
        Issues = issues;
        Raise(nameof(DetailInfo)); Raise(nameof(ReqRows)); Raise(nameof(Issues));

        // Gaming-Boost: spielspezifische Tweaks + spielrelevante Systemtweaks
        var defs = TweakEngine.Instance.Definitions.Where(d => d.GameKey == g.Key).ToList();
        foreach (var d in defs) BoostItems.Add(new TweakItemVM(d, TweakEngine.Instance.CachedStatus(d.Id)));
        Raise(nameof(NoBoost));
        if (ctx != null)
            await Task.Run(() => { foreach (var vm in BoostItems.ToList()) { var st = TweakEngine.Instance.ComputeStatus(vm.Def, ctx); Ui(() => vm.Status = st); } });
    }

    private void RefreshBoost()
    {
        foreach (var vm in BoostItems) if (TweakEngine.Instance.CachedStatus(vm.Id) is { } st) vm.Status = st;
    }

    private async void Boost_Click(object sender, RoutedEventArgs e)
    {
        var defs = BoostItems.Where(i => i.IsRecommended && i.CanApply && !i.HighRiskLocked).Select(i => i.Def).ToList();
        if (defs.Count == 0) { Notifier.Show(Loc.T("Ana.NothingToApply")); return; }
        await TweakUi.ApplyManyAsync(defs);
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        var g = _sel?.Game;
        if (g == null) return;
        try
        {
            if (!string.IsNullOrEmpty(g.LaunchUri) && !g.LaunchUri.StartsWith('"')) Process.Start(new ProcessStartInfo(g.LaunchUri) { UseShellExecute = true });
            else if (!string.IsNullOrEmpty(g.LaunchUri))
            {
                var end = g.LaunchUri.IndexOf('"', 1);
                Process.Start(new ProcessStartInfo(g.LaunchUri[1..end], g.LaunchUri[(end + 1)..].Trim()) { UseShellExecute = true });
            }
            else if (g.ExePath != null) Process.Start(new ProcessStartInfo(g.ExePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(g.ExePath) });
            Notifier.Show(Loc.F("GM.Launching", g.Name));
        }
        catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    private void PlayGameMode_Click(object sender, RoutedEventArgs e) { if (_sel != null) MainWindow.Instance?.Navigate("extras", _sel.Game); }

    private void OpenProfile_Click(object sender, RoutedEventArgs e)
    {
        var id = _sel?.Game.Known?.Id;
        MainWindow.Instance?.Navigate("tweak", id switch { "fortnite" => TweakCategory.Fortnite, "valorant" => TweakCategory.Valorant, "gta5" => TweakCategory.Gta, _ => TweakCategory.OtherGame });
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        var g = _sel?.Game;
        if (g == null || !ZeroDialog.Confirm(Loc.T("Game.Remove"), Loc.F("Game.RemoveConfirm", g.Name)).Ok) return;
        GameScanner.Remove(g);
        Selected = null;
        await Load(true);
    }

    private async void Rescan_Click(object sender, RoutedEventArgs e) { await Load(true); Notifier.Success(Loc.F("Game.Count", Cards.Count, _all.Count)); }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Programme (*.exe)|*.exe", Title = Loc.T("Game.AddManual") };
        if (dlg.ShowDialog() != true) return;
        var name = ZeroDialog.Prompt(Loc.T("Game.AddManual"), Loc.T("Game.NamePrompt"), Path.GetFileNameWithoutExtension(dlg.FileName));
        if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(dlg.FileName);
        GameScanner.AddManual(name.Trim(), dlg.FileName);
        await Load(true);
        Notifier.Success(Loc.F("Game.Added", name));
    }

    protected override void OnLanguageChanged()
    {
        foreach (var c in _all) c.UpdateStatus();
        Filter(); _ = LoadDetail();
        base.OnLanguageChanged();
    }
}
