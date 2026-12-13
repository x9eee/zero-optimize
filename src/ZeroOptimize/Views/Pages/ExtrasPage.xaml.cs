using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ZeroOptimize.Analysis;
using ZeroOptimize.Games;
using ZeroOptimize.Input;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Overlay;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;
using ZeroOptimize.UI.Controls;

namespace ZeroOptimize.Views.Pages;

public sealed record DeviceRow(string Name, string Details, Geometry Icon);
public sealed record MeasureTarget(string Label, string Kind, int Index);
public sealed record MeasureRow(string Device, string Rate, string Details);

public sealed class CloseAppVM : Observable
{
    public string Name { get; init; } = "";
    public string Title { get; init; } = "";
    public string Ram { get; init; } = "";
    private bool _sel;
    public bool Selected
    {
        get => _sel;
        set
        {
            if (!Set(ref _sel, value)) return;
            var l = AppSettings.Current.GameModeCloseApps;
            l.RemoveAll(x => x.Equals(Name, StringComparison.OrdinalIgnoreCase));
            if (value) l.Add(Name);
            AppSettings.Save();
        }
    }
    public void Init(bool v) { _sel = v; }
}

public partial class ExtrasPage : PageBase, INavigable
{
    private bool _tabOverlay = true, _tabController, _tabGameMode;
    public bool TabOverlay { get => _tabOverlay; set { if (Set(ref _tabOverlay, value) && value) { _tabController = _tabGameMode = false; TabsChanged(); } } }
    public bool TabController { get => _tabController; set { if (Set(ref _tabController, value) && value) { _tabOverlay = _tabGameMode = false; TabsChanged(); } } }
    public bool TabGameMode { get => _tabGameMode; set { if (Set(ref _tabGameMode, value) && value) { _tabOverlay = _tabController = false; TabsChanged(); } } }
    private bool _shown;

    private static OverlaySettings O => AppSettings.Current.Overlay;
    private void Save(bool rebuild = true)
    {
        AppSettings.Save();
        if (rebuild) { Preview.Rebuild(); OverlayService.Instance.Refresh(); if (LiveMonitor.Instance.Last is { } s) Preview.Update(s, 18); }
        UpdatePreviewPos();
    }

    // ---------------- Overlay
    public bool OverlayEnabled
    {
        get => OverlayService.Instance.IsVisible;
        set { if (value) OverlayService.Instance.Show(); else OverlayService.Instance.Hide(); Raise(); Raise(nameof(FpsStatus)); }
    }
    public string FpsStatus => FpsMonitor.Instance.State switch
    {
        FpsState.Running => Loc.T("Ov.FpsRunning"),
        FpsState.NeedsAdmin => Loc.T("Ov.FpsNeedsAdmin"),
        FpsState.Failed => Loc.T("Ov.FpsFailed"),
        _ => Elevation.IsElevated ? Loc.T("Ov.FpsReady") : Loc.T("Ov.FpsNeedsAdmin"),
    };
    public string HotkeyText => O.Hotkey;
    public string HotkeyStatus { get; private set; } = "";
    public double OvFontSize { get => O.FontSize; set { O.FontSize = Math.Round(value); Raise(); Save(); } }
    public double OverlayOpacity { get => O.Opacity; set { O.Opacity = value; Raise(); Raise(nameof(OpacityPct)); Save(); } }
    public string OpacityPct => $"{O.Opacity * 100:0} %";
    public double MarginPx { get => O.Margin; set { O.Margin = Math.Round(value); Raise(); Save(false); } }
    public double PaddingPx { get => O.Padding; set { O.Padding = Math.Round(value); Raise(); Save(); } }
    public bool Horizontal { get => O.Horizontal; set { O.Horizontal = value; Raise(); Save(); } }
    public bool ShowFps { get => O.ShowFps; set { O.ShowFps = value; Raise(); Save(); } }
    public bool ShowFrameTime { get => O.ShowFrameTime; set { O.ShowFrameTime = value; Raise(); Save(); } }
    public bool ShowCpu { get => O.ShowCpu; set { O.ShowCpu = value; Raise(); Save(); } }
    public bool ShowCpuTemp { get => O.ShowCpuTemp; set { O.ShowCpuTemp = value; Raise(); Save(); } }
    public bool ShowGpu { get => O.ShowGpu; set { O.ShowGpu = value; Raise(); Save(); } }
    public bool ShowGpuTemp { get => O.ShowGpuTemp; set { O.ShowGpuTemp = value; Raise(); Save(); } }
    public bool ShowRam { get => O.ShowRam; set { O.ShowRam = value; Raise(); Save(); } }
    public bool ShowVram { get => O.ShowVram; set { O.ShowVram = value; Raise(); Save(); } }
    public bool ShowPing { get => O.ShowPing; set { O.ShowPing = value; Raise(); Save(); } }
    public bool ShowClock { get => O.ShowClock; set { O.ShowClock = value; Raise(); Save(); } }
    public string PingHost { get => O.PingHost; set { O.PingHost = value.Trim(); Raise(); Save(false); } }
    public Thickness PreviewMargin { get; private set; }
    public HorizontalAlignment PreviewH { get; private set; }
    public VerticalAlignment PreviewV { get; private set; }

    // ---------------- Controller
    public ObservableCollection<DeviceRow> Devices { get; } = new();
    public bool NoDevices => Devices.Count == 0;
    public ObservableCollection<MeasureTarget> MeasureTargets { get; } = new();
    private MeasureTarget? _target;
    public MeasureTarget? MeasureTarget { get => _target; set => Set(ref _target, value); }
    private bool _measuring;
    public bool Measuring { get => _measuring; set { Set(ref _measuring, value); Raise(nameof(NotMeasuring)); Raise(nameof(MeasureButton)); } }
    public bool NotMeasuring => !_measuring;
    public string MeasureButton => _measuring ? Loc.T("Ctrl.Measuring") : Loc.T("Ctrl.Start");
    public ObservableCollection<MeasureRow> Results { get; } = new();
    public string Recommendations { get; private set; } = "";

    // ---------------- Game Mode
    public ObservableCollection<GameInfo> Games { get; } = new();
    private GameInfo? _gmGame;
    public GameInfo? GmGame { get => _gmGame; set { if (Set(ref _gmGame, value)) _ = LoadCloseApps(); } }
    public bool OptPower { get => AppSettings.Current.GameModePowerPlan; set { AppSettings.Current.GameModePowerPlan = value; AppSettings.Save(); Raise(); } }
    public bool OptPriority { get => AppSettings.Current.GameModePriority; set { AppSettings.Current.GameModePriority = value; AppSettings.Save(); Raise(); } }
    public bool OptNotifications { get => AppSettings.Current.GameModePauseNotifications; set { AppSettings.Current.GameModePauseNotifications = value; AppSettings.Save(); Raise(); } }
    public bool OptOverlay { get => AppSettings.Current.GameModeShowOverlay; set { AppSettings.Current.GameModeShowOverlay = value; AppSettings.Save(); Raise(); } }
    public bool OptRelaunch { get => AppSettings.Current.GameModeRelaunchApps; set { AppSettings.Current.GameModeRelaunchApps = value; AppSettings.Save(); Raise(); } }
    public bool OptLowerBackground { get => AppSettings.Current.GameModeLowerBackground; set { AppSettings.Current.GameModeLowerBackground = value; AppSettings.Save(); Raise(); } }
    public bool OptAuto
    {
        get => AppSettings.Current.GameModeAuto;
        set
        {
            AppSettings.Current.GameModeAuto = value; AppSettings.Save();
            if (value) { _ = Task.Run(() => { try { GameScanner.Scan(); } catch { } }); GameAutoWatcher.Arm(); } else GameAutoWatcher.Disarm();
            Raise();
        }
    }
    public ObservableCollection<CloseAppVM> CloseApps { get; } = new();
    public bool NoCloseApps => CloseApps.Count == 0;
    public bool GmIdle => GameModeService.Instance.State == GameModeState.Idle;
    public bool GmRunning => GameModeService.Instance.State == GameModeState.Running;
    public string GmStatus => GameModeService.Instance.StatusText;
    public List<KV> GmLive { get; private set; } = new();
    public bool HasSummary => GameModeService.Instance.LastSummary != null;
    public string SummaryText { get; private set; } = "";

    public ExtrasPage()
    {
        InitializeComponent();
        BuildChoices();
        UpdatePreviewPos();
        OverlayService.Instance.VisibilityChanged += () => Ui(() => { Raise(nameof(OverlayEnabled)); Raise(nameof(FpsStatus)); });
        GameModeService.Instance.Changed += () => Ui(UpdateGameMode);
        HotkeyStatus = OverlayService.Instance.HotkeyOk ? Loc.T("Ov.HotkeyOk") : Loc.T("Ov.HotkeyBusy");
    }

    public void NavigateTo(object arg)
    {
        if (arg is string s) { if (s == "gamemode") TabGameMode = true; else if (s == "controller") TabController = true; else TabOverlay = true; }
        else if (arg is GameInfo g) { TabGameMode = true; FillGames(); GmGame = Games.FirstOrDefault(x => x.Key == g.Key) ?? GmGame; }
    }

    public override void OnShown()
    {
        _shown = true;
        LiveMonitor.Instance.Updated += OnLive;
        LiveMonitor.Instance.Subscribe(this);
        FillGames();
        TabsChanged();
        UpdateGameMode();
    }

    public override void OnHidden()
    {
        _shown = false;
        LiveMonitor.Instance.Updated -= OnLive;
        LiveMonitor.Instance.Unsubscribe(this);
    }

    private void TabsChanged()
    {
        Raise(nameof(TabOverlay)); Raise(nameof(TabController)); Raise(nameof(TabGameMode));
        if (_tabController && Devices.Count == 0) RefreshDevices();
        if (_tabGameMode) _ = LoadCloseApps();
    }

    private void OnLive(LiveSnapshot s) => Ui(() => { if (_shown && _tabOverlay) Preview.Update(s, 18); });

    private void BuildChoices()
    {
        var positions = Enum.GetValues<OverlayPosition>();
        foreach (var p in positions)
        {
            var rb = new RadioButton { Style = (Style)FindResource("ChoiceTile"), GroupName = "ovpos", Tag = p, Width = 70, Height = 44, Margin = new Thickness(0, 0, 8, 8), IsChecked = O.Position == p, ToolTip = Loc.T("Pos." + p) };
            rb.Content = new Border { Width = 14, Height = 8, CornerRadius = new CornerRadius(2), Background = (Brush)FindResource("Brush.Accent"),
                HorizontalAlignment = (int)p % 3 == 0 ? HorizontalAlignment.Left : (int)p % 3 == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right,
                VerticalAlignment = (int)p / 3 == 0 ? VerticalAlignment.Top : (int)p / 3 == 1 ? VerticalAlignment.Center : VerticalAlignment.Bottom };
            rb.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            rb.Checked += (_, _) => { O.Position = (OverlayPosition)rb.Tag; Save(false); };
            PosGrid.Children.Add(rb);
        }
        foreach (var st in Enum.GetValues<OverlayStyle>())
        {
            var rb = new RadioButton { Style = (Style)FindResource("ChoiceTile"), GroupName = "ovstyle", Tag = st, IsChecked = O.Style == st, Padding = new Thickness(14, 8, 14, 8),
                Content = new TextBlock { Text = st.ToString().ToUpperInvariant(), FontWeight = FontWeights.SemiBold, FontSize = 12 } };
            rb.Checked += (_, _) => { O.Style = (OverlayStyle)rb.Tag; Save(); };
            StyleWrap.Children.Add(rb);
        }
        void Swatches(WrapPanel panel, string[] colors, Func<string> get, Action<string> set)
        {
            foreach (var c in colors)
            {
                var col = (Color)ColorConverter.ConvertFromString(c);
                var rb = new RadioButton { Style = (Style)FindResource("ChoiceTile"), GroupName = panel.Name, Padding = new Thickness(4), IsChecked = string.Equals(get(), c, StringComparison.OrdinalIgnoreCase),
                    Content = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(col) }, ToolTip = c };
                rb.Checked += (_, _) => { set(c); Save(); };
                panel.Children.Add(rb);
            }
        }
        Swatches(ColorWrap, new[] { "#FFFFFF", "#E8F0FF", "#7CFFB2", "#FFE066", "#FF9F43", "#00E5FF" }, () => O.Color, v => O.Color = v);
        Swatches(AccentWrap, new[] { "#7C5CFF", "#2E7BFF", "#00F0FF", "#FF3B55", "#22E58B", "#FCEE0A" }, () => O.AccentColor, v => O.AccentColor = v);
    }

    private void UpdatePreviewPos()
    {
        var p = O.Position; var m = O.Margin * 1.6;
        PreviewH = (int)p % 3 == 0 ? HorizontalAlignment.Left : (int)p % 3 == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        PreviewV = (int)p / 3 == 0 ? VerticalAlignment.Top : (int)p / 3 == 1 ? VerticalAlignment.Center : VerticalAlignment.Bottom;
        PreviewMargin = new Thickness(m);
        Raise(nameof(PreviewH)); Raise(nameof(PreviewV)); Raise(nameof(PreviewMargin));
    }

    private void Hotkey_KeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;
        var parts = new List<string>();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(key.ToString());
        if (parts.Count < 2 && !(key >= Key.F1 && key <= Key.F24)) { HotkeyStatus = Loc.T("Ov.HotkeyNeedMod"); Raise(nameof(HotkeyStatus)); return; }
        var old = O.Hotkey;
        O.Hotkey = string.Join("+", parts);
        OverlayService.Instance.RegisterHotkey();
        if (!OverlayService.Instance.HotkeyOk) { O.Hotkey = old; OverlayService.Instance.RegisterHotkey(); HotkeyStatus = Loc.T("Ov.HotkeyBusy"); }
        else HotkeyStatus = Loc.T("Ov.HotkeyOk");
        AppSettings.Save();
        Raise(nameof(HotkeyText)); Raise(nameof(HotkeyStatus));
    }

    // ---------------- Controller
    private void RefreshDevices()
    {
        Devices.Clear(); MeasureTargets.Clear();
        foreach (var x in InputDevices.XInputPads())
        {
            Devices.Add(new DeviceRow($"XInput-Controller #{x.Index + 1}", $"{x.Connection} · {Loc.T("Ctrl.Battery")}: {x.Battery}", Icons.Gamepad));
            MeasureTargets.Add(new MeasureTarget($"XInput-Controller #{x.Index + 1}", "xinput", x.Index));
        }
        var hid = InputDevices.Enumerate();
        foreach (var d in hid.Where(d => d.Kind == "Gamepad"))
            Devices.Add(new DeviceRow(d.Name, $"HID · {d.Connection} · VID {d.VendorId:X4} / PID {d.ProductId:X4}", Icons.Gamepad));
        if (hid.Any(d => d.Kind == "Gamepad")) MeasureTargets.Add(new MeasureTarget(Loc.T("Ctrl.HidPads"), "hid", 0));
        foreach (var d in hid.Where(d => d.Kind == "Mouse"))
            Devices.Add(new DeviceRow(d.Name, $"{Loc.T("Ctrl.Mouse")} · {d.Connection}", Icons.Mouse));
        MeasureTargets.Add(new MeasureTarget(Loc.T("Ctrl.MouseTarget"), "mouse", 0));
        MeasureTarget = MeasureTargets.FirstOrDefault();
        var bt = hid.Any(d => d.Kind == "Gamepad" && d.Connection == "Bluetooth");
        Recommendations = string.Join("\n", new[]
        {
            bt ? Loc.T("Ctrl.Rec.Bluetooth") : null,
            Loc.T("Ctrl.Rec.Port"),
            Loc.T("Ctrl.Rec.Usb"),
            Loc.T("Ctrl.Rec.Vendor"),
        }.Where(x => x != null));
        Raise(nameof(NoDevices)); Raise(nameof(Recommendations));
    }

    private void CtrlRefresh_Click(object sender, RoutedEventArgs e) => RefreshDevices();

    private async void Measure_Click(object sender, RoutedEventArgs e)
    {
        var t = MeasureTarget;
        if (t == null) return;
        Measuring = true; Results.Clear();
        try
        {
            const double seconds = 5;
            if (t.Kind == "xinput")
            {
                var r = await InputDevices.MeasureXInputAsync(t.Index, seconds, CancellationToken.None);
                AddResult(r, t.Label);
            }
            else
            {
                using var meter = new RawInputMeter();
                meter.Start(t.Kind == "mouse", t.Kind == "hid");
                await Task.Delay(TimeSpan.FromSeconds(seconds));
                meter.Stop();
                var names = InputDevices.Enumerate().ToDictionary(d => d.Handle, d => d.Name);
                foreach (var (h, times) in meter.Results())
                    AddResult(InputDevices.Analyze(names.TryGetValue(h, out var n) ? n : $"Device {h}", times), null);
            }
            if (Results.Count == 0) Results.Add(new MeasureRow(t.Label, "—", Loc.T("Ctrl.NoData")));
        }
        catch (Exception ex) { Log.Error("Pollingmessung", ex); Notifier.Error(ex.Message); }
        finally { Measuring = false; }
    }

    private void AddResult(PollingResult? r, string? fallbackName)
    {
        if (r == null) { if (fallbackName != null) Results.Add(new MeasureRow(fallbackName, "—", Loc.T("Ctrl.NoData"))); return; }
        var ci = Loc.Instance.Culture;
        Results.Add(new MeasureRow(r.Device, $"{r.RateHz:0} Hz",
            Loc.F("Ctrl.ResultDetails", r.AvgIntervalMs.ToString("0.00", ci), r.JitterMs.ToString("0.00", ci), r.P99IntervalMs.ToString("0.00", ci), r.Samples)));
    }

    private void UsbTweak_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("tweak", TweakCategory.Wasd);

    // ---------------- Game Mode
    private void FillGames()
    {
        var sel = _gmGame?.Key;
        Games.Clear();
        foreach (var g in (SystemContext.Current?.Games ?? GameScanner.Scan()).Where(g => g.ExePath != null || g.LaunchUri != null)) Games.Add(g);
        _gmGame = Games.FirstOrDefault(g => g.Key == sel) ?? Games.FirstOrDefault();
        Raise(nameof(GmGame));
    }

    private async Task LoadCloseApps()
    {
        var apps = await Task.Run(() => GameModeService.CandidateApps(_gmGame?.ExePath));
        CloseApps.Clear();
        var selected = AppSettings.Current.GameModeCloseApps;
        foreach (var a in apps)
        {
            var vm = new CloseAppVM { Name = a.Name, Title = a.Title, Ram = Fmt.Bytes(a.RamBytes) };
            vm.Init(selected.Contains(a.Name, StringComparer.OrdinalIgnoreCase));
            CloseApps.Add(vm);
        }
        Raise(nameof(NoCloseApps));
    }

    private void GmRefreshApps_Click(object sender, RoutedEventArgs e) => _ = LoadCloseApps();

    private void GmStart_Click(object sender, RoutedEventArgs e)
    {
        if (_gmGame == null) { Notifier.Warn(Loc.T("GM.SelectGame")); return; }
        var close = AppSettings.Current.GameModeCloseApps;
        if (close.Count > 0 && !ZeroDialog.Confirm(Loc.T("GM.ConfirmTitle"), Loc.T("GM.ConfirmClose"), close).Ok) return;
        if (!Elevation.IsElevated) Notifier.Show(Loc.T("GM.FpsAdminHint"), ToastKind.Warning);
        _ = GameModeService.Instance.StartAsync(_gmGame);
    }

    private void GmStop_Click(object sender, RoutedEventArgs e) => GameModeService.Instance.Stop();

    private void UpdateGameMode()
    {
        var g = GameModeService.Instance;
        var s = g.Live;
        GmLive = new List<KV>
        {
            new("FPS", g.Fps.HasValue ? $"{g.Fps.Value.Fps:0}" : FpsMonitor.Instance.State == FpsState.NeedsAdmin ? "Admin" : "—"),
            new("1% LOW", g.Fps is { } f && !double.IsNaN(f.Low1Pct) ? $"{f.Low1Pct:0}" : "—"),
            new("CPU", s == null ? "—" : Fmt.Pct(s.CpuUsage)),
            new("GPU", s == null ? "—" : Fmt.Pct(s.Gpu.Usage)),
            new("CPU °C", s?.CpuTemp is { } ct ? $"{ct:0}" : "—"),
            new("GPU °C", s?.Gpu.Temperature is { } gt ? $"{gt:0}" : "—"),
            new("RAM", s == null ? "—" : Fmt.Pct(s.RamPct)),
            new("PING", g.Ping.HasValue ? $"{g.Ping:0} ms" : "—"),
        };
        if (g.LastSummary is { } sum)
            SummaryText = Loc.F("GM.SummaryText", sum.Game, Fmt.Duration(sum.Duration), sum.AvgFps?.ToString("0") ?? "—", sum.Low1?.ToString("0") ?? "—",
                sum.AvgCpu.ToString("0"), sum.AvgGpu?.ToString("0") ?? "—", sum.MaxCpuTemp?.ToString("0") ?? "—", sum.MaxGpuTemp?.ToString("0") ?? "—", sum.AvgPing?.ToString("0") ?? "—", sum.ClosedApps);
        foreach (var n in new[] { nameof(GmLive), nameof(GmIdle), nameof(GmRunning), nameof(GmStatus), nameof(HasSummary), nameof(SummaryText) }) Raise(n);
    }

    protected override void OnLanguageChanged()
    {
        Raise(nameof(FpsStatus)); Raise(nameof(MeasureButton));
        if (_tabController) RefreshDevices();
        UpdateGameMode();
        base.OnLanguageChanged();
    }
}
