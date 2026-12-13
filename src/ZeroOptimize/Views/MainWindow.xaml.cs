using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZeroOptimize.Analysis;
using ZeroOptimize.Auth;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;
using ZeroOptimize.UI.Controls;
using ZeroOptimize.Views.Pages;

namespace ZeroOptimize.Views;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, PageBase> _pages = new();
    private PageBase? _current;
    private string _currentKey = "";
    public static MainWindow? Instance { get; private set; }
    public PageBase? CurrentPage => _current;

    public MainWindow()
    {
        InitializeComponent();
        Instance = this;
        Toasts.ItemsSource = Notifier.Items;
        RefreshUser();
        AuthService.SessionChanged += () => Dispatcher.BeginInvoke(RefreshUser);
        Loc.Instance.LanguageChanged += () => Dispatcher.BeginInvoke(() => UpdateHeader(_currentKey));
        StateChanged += OnStateChanged;
        Closing += OnClosing;
        var v = typeof(App).Assembly.GetName().Version;
        VersionText.Text = v == null ? "v1.0.0" : $"v{v.Major}.{v.Minor}.{v.Build}";
        AnalysisEngine.Completed += () => Dispatcher.BeginInvoke(UpdateStatus);
        TweakEngine.Instance.Changed += () => Dispatcher.BeginInvoke(UpdateStatus);
        Loc.Instance.LanguageChanged += () => Dispatcher.BeginInvoke(UpdateStatus);
        UpdateStatus();
        NavInfo.Tag = NavArt.ForPage("info"); NavTweak.Tag = NavArt.ForPage("tweak"); NavRemove.Tag = NavArt.ForPage("remove"); NavBackground.Tag = NavArt.ForPage("background"); NavStorage.Tag = NavArt.ForPage("storage");
        NavExtras.Tag = NavArt.ForPage("extras"); NavGames.Tag = NavArt.ForPage("games"); NavSettings.Tag = NavArt.ForPage("settings");
        Benchmark.BenchmarkRunner.RunningChanged += OnBenchRunning;
        Benchmark.BenchmarkRunner.StepChanged += OnBenchStep;
        Closed += (_, _) => { Benchmark.BenchmarkRunner.RunningChanged -= OnBenchRunning; Benchmark.BenchmarkRunner.StepChanged -= OnBenchStep; };
        Loaded += async (_, _) =>
        {
            // Neuigkeiten nach einem Versionssprung einmalig anzeigen
            var ver = UpdateChecker.Current.ToString(2);
            if (!App.IsSelfTest && AppSettings.Current.LastSeenVersion != ver)
            {
                AppSettings.Current.LastSeenVersion = ver; AppSettings.Save();
                await Task.Delay(1200);
                ZeroDialog.Info(Loc.F("New.Title", UpdateChecker.Current.ToString(3)), Loc.T("New.Text"),
                    new[] { Loc.T("New.1"), Loc.T("New.2"), Loc.T("New.3"), Loc.T("New.4"), Loc.T("New.5"), Loc.T("New.6") });
            }
        };
        Loaded += (_, _) =>
        {
            var start = App.StartPage ?? "info";
            (start switch { "tweak" => NavTweak, "background" => NavBackground, "storage" => NavStorage, "remove" => NavRemove, "extras" => NavExtras, "games" => NavGames, "settings" => NavSettings, _ => NavInfo }).IsChecked = true;
        };
    }

    public void RefreshUser()
    {
        var s = AuthService.Current;
        if (s == null) return;
        UserName.Text = s.DisplayName;
        UserType.Text = Loc.T(s.IsAdmin ? "User.AdminAccount" : "User.LicenseAccount");
        UserRole.Text = s.AccountType;
        UserCrown.Visibility = s.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        UserAvatar.NameText = s.DisplayName;
        UserAvatar.ImagePath = AuthService.AvatarPath(s);
        UserAvatar.Reload();
        ElevIcon.Foreground = UiRes.Brush(Elevation.IsElevated ? "Brush.Success" : "Brush.Text2");
        ElevIcon.ToolTip = Loc.T(Elevation.IsElevated ? "Common.Elevated" : "Common.Standard");
        ElevateButton.Visibility = Elevation.IsElevated ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        var key = sender == NavTweak ? "tweak" : sender == NavBackground ? "background" : sender == NavStorage ? "storage" : sender == NavRemove ? "remove" : sender == NavExtras ? "extras" : sender == NavGames ? "games" : sender == NavSettings ? "settings" : "info";
        ShowPage(key);
    }

    public void Navigate(string key, object? arg = null)
    {
        var rb = key switch { "tweak" => NavTweak, "background" => NavBackground, "storage" => NavStorage, "remove" => NavRemove, "extras" => NavExtras, "games" => NavGames, "settings" => NavSettings, _ => NavInfo };
        if (rb.IsChecked == true) ShowPage(key); else rb.IsChecked = true;
        if (arg != null && _current is INavigable n) n.NavigateTo(arg);
    }

    private void ShowPage(string key)
    {
        if (key == _currentKey) return;
        try
        {
            if (!_pages.TryGetValue(key, out var page))
            {
                page = key switch
                {
                    "tweak" => new TweakPage(),
                    "remove" => new RemovePage(),
                    "background" => new BackgroundPage(),
                    "storage" => new StoragePage(),
                    "extras" => new ExtrasPage(),
                    "games" => new GamesPage(),
                    "settings" => new SettingsPage(),
                    _ => new InfoPage(),
                };
                _pages[key] = page;
            }
            _current?.OnHidden();
            _current = page; _currentKey = key;
            UpdateHeader(key);
            PageHost.Content = page;
            var bar = page.TopBar;
            TopBarHost.Content = bar;
            StatusBanner.Visibility = bar == null ? Visibility.Visible : Visibility.Collapsed;
            PageHeader.Visibility = page.ShowHeader ? Visibility.Visible : Visibility.Collapsed;
            HeaderActionsHost.Content = page.HeaderActions;
            page.OnShown();
            if (!AppSettings.Current.ReduceAnimations)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
                PageShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Seite {key} konnte nicht geladen werden", ex);
            Notifier.Error(ex.Message);
        }
    }

    private void UpdateHeader(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        PageTitle.Text = Loc.T("Page." + key + ".Title");
        PageSubtitle.Text = Loc.T("Page." + key + ".Sub");
        PageIcon.Source = NavArt.ForPage(key);
    }

    // ------------------------------------------------ Statusleiste (aus der letzten ZERO-INTELLIGENCE-Analyse)
    private enum StatusKind { None, Optimal, Potential }
    private StatusKind _status;

    private void UpdateStatus()
    {
        var r = AnalysisEngine.Last;
        string title, text, button; string color; Geometry icon;
        if (r == null)
        {
            _status = StatusKind.None;
            title = Loc.T("Status.NoAnalysis"); text = Loc.T("Status.NoAnalysisText"); button = Loc.T("Status.StartAnalysis");
            color = "Brush.Info"; icon = Icons.InfoCircle;
        }
        else
        {
            var open = r.Recommendations.Count(i => TweakEngine.Instance.CachedStatus(i.Def.Id)?.Status is not (TweakStatus.Applied or TweakStatus.AlreadyOptimal or TweakStatus.NotApplicable));
            if (open == 0)
            {
                _status = StatusKind.Optimal;
                title = Loc.T("Status.Optimal"); text = Loc.F("Status.OptimalText", Fmt.Date(r.Time)); button = Loc.T("Status.Reanalyze");
                color = "Brush.Success"; icon = Icons.Check;
            }
            else
            {
                _status = StatusKind.Potential;
                title = Loc.T("Status.Potential"); text = Loc.F("Status.PotentialText", open); button = Loc.T("Status.ShowRecs");
                color = "Brush.Accent"; icon = Icons.Bolt;
            }
        }
        StatusTitle.Text = title; StatusText.Text = text; StatusButtonText.Text = button;
        StatusIcon.Data = icon;
        var brush = UiRes.Brush(color);
        StatusIcon.Foreground = brush; StatusRing.Stroke = brush;
        StatusRing.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            Color = brush is System.Windows.Media.SolidColorBrush sb ? sb.Color : System.Windows.Media.Colors.MediumPurple, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.65,
        };
    }

    private void StatusButton_Click(object sender, RoutedEventArgs e) => Navigate("info", "analysis");

    public void BringToFront()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate(); Topmost = true; Topmost = false; Focus();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        RootGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        MaxButton.Tag = WindowState == WindowState.Maximized ? Icons.RestoreWin : Icons.Maximize;
        if (WindowState == WindowState.Minimized && AppSettings.Current.MinimizeToTray)
        {
            Hide();
            _current?.OnHidden();
        }
        else if (WindowState != WindowState.Minimized && IsVisible) _current?.OnShown();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (AppSettings.Current.RunInBackground && AuthService.Current != null && !_forceClose)
        {
            e.Cancel = true;
            Hide();
            _current?.OnHidden();
            Notifier.Show(Loc.T("Main.RunningInBackground"));
            return;
        }
        _current?.OnHidden();
        if (!_forceClose && AuthService.Current != null) App.ExitApp();
    }

    private bool _forceClose;
    public void ForceClose() { _forceClose = true; Close(); }

    private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Max_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void UserSettings_Click(object sender, RoutedEventArgs e) => Navigate("settings", "profile");

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (!ZeroDialog.Confirm(Loc.T("Nav.Logout"), Loc.T("Main.LogoutConfirm")).Ok) return;
        _forceClose = true;
        foreach (var p in _pages.Values) p.OnHidden();
        App.Logout();
    }

    private void Elevate_Click(object sender, RoutedEventArgs e) => RequestElevation(_currentKey);

    /// <summary>Neustart mit Administratorrechten (UAC). Die Sitzung wird sicher uebergeben.</summary>
    public static void RequestElevation(string page)
    {
        var s = AuthService.Current;
        if (s == null) return;
        if (!ZeroDialog.Confirm(Loc.T("Main.ElevateTitle"), Loc.T("Main.ElevateText")).Ok) return;
        if (Elevation.RestartElevated(s.IsAdmin ? "Admin" : "User", s.DisplayName, s.LicenseKey, page))
        {
            Instance?.ForceClose();
            App.ExitApp();
        }
        else Notifier.Warn(Loc.T("Main.ElevateDenied"));
    }

    // ---------------- Benchmark-Modus: nichts Eigenes animieren oder zeichnen, damit nur das System gemessen wird
    private void OnBenchRunning(bool running) => Dispatcher.Invoke(() =>
    {
        BenchOverlay.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        PageHost.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Backdrop.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        if (!running) { BenchOverlayBar.Width = 0; BenchOverlayStep.Text = ""; }
    });

    private void OnBenchStep(double pct, string step) => Dispatcher.BeginInvoke(() =>
    {
        BenchOverlayStep.Text = step;
        BenchOverlayBar.Width = 492 * Math.Clamp(pct, 0, 100) / 100;
    });

    private void BenchOverlayCancel_Click(object sender, RoutedEventArgs e) => Benchmark.BenchmarkRunner.CancelCurrent();
}

/// <summary>Seiten, die gezielt angesprungen werden koennen (z. B. Tweak-Kategorie aus der Analyse).</summary>
public interface INavigable { void NavigateTo(object arg); }
