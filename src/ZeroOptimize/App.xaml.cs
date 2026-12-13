using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ZeroOptimize.Analysis;
using ZeroOptimize.Auth;
using ZeroOptimize.Games;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Overlay;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;
using ZeroOptimize.UI.Themes;
using ZeroOptimize.Views;

namespace ZeroOptimize;

public partial class App : Application
{
    private Mutex? _single;
    private EventWaitHandle? _activate;
    public static bool StartMinimized { get; private set; }
    public static string? StartPage { get; private set; }
    private static bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var sw = Stopwatch.StartNew();
        AppPaths.Init();
        Log.Info($"===== ZERO OPTIMIZE {UpdateChecker.Current} startet (Admin: {Elevation.IsElevated}, Portabel: {AppPaths.Portable}) =====");
        Log.Cleanup();
        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log.Error("Unbehandelte Ausnahme", ev.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ev) => { Log.Error("Unbeobachtete Task-Ausnahme", ev.Exception); ev.SetObserved(); };

        AppSettings.Load();
        Loc.Instance.SetLanguage(AppSettings.Current.Language);
        ThemeManager.Apply(AppSettings.Current.Theme);
        StartMinimized = e.Args.Contains("--minimized");

#if DEBUG
        var st = Array.IndexOf(e.Args, "--selftest");
        if (st >= 0)
        {
            IsSelfTest = true;
            var dir = st + 1 < e.Args.Length ? e.Args[st + 1] : Path.Combine(AppPaths.ExeDir, "selftest");
            _ = SelfTest.RunAsync(dir);
            return;
        }
#endif
        // Eine Instanz: zweiter Start holt das vorhandene Fenster nach vorne
        var elevatedRestart = e.Args.Contains("--elevated");
        _single = new Mutex(true, "ZeroOptimize.SingleInstance.v1", out var isNew);
        if (!isNew)
        {
            var got = false;
            if (elevatedRestart)
            {
                try { got = _single.WaitOne(TimeSpan.FromSeconds(8)); } catch (AbandonedMutexException) { got = true; }
            }
            if (!got)
            {
                try { EventWaitHandle.OpenExisting("ZeroOptimize.Activate.v1").Set(); } catch { }
                Shutdown(0);
                return;
            }
        }
        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, "ZeroOptimize.Activate.v1");
        new Thread(() =>
        {
            while (_activate.WaitOne()) Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.BringToFront());
        }) { IsBackground = true, Name = "ZERO Activate" }.Start();

        TweakEngine.Instance.Load();
        GameModeService.Instance.RecoverOnStartup();
        if (!IsSelfTest) GameAutoWatcher.Init();
        _ = HardwareInfo.GetAsync(); // Vorladen im Hintergrund

        TrayService.Instance.OpenRequested += () => Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.BringToFront());
        TrayService.Instance.ExitRequested += () => Dispatcher.BeginInvoke(ExitApp);

        if (elevatedRestart && Elevation.ConsumeHandoff() is { } h && AuthService.RestoreHandoff(h))
        {
            StartPage = h.Page;
            OpenMain();
        }
        else if (AuthService.TryRestoreSession())
            OpenMain();
        else if (AppSettings.Current.RememberLicense && StartMinimized && AuthService.LoadRemembered() is { } lic && AuthService.LoginLicense(lic, true).ok)
            OpenMain();
        else
            ShowLogin();
        Log.Info($"Start abgeschlossen in {sw.ElapsedMilliseconds} ms");
    }

    public static bool IsSelfTest { get; private set; }

    public static void ShowLogin()
    {
        var w = new LoginWindow();
        Current.MainWindow = w;
        w.Show();
    }

    public static void OpenMain()
    {
        var main = new MainWindow();
        Current.MainWindow = main;
        TrayService.Instance.Init();
        OverlayService.Instance.Init();
        main.Show();
        if (StartMinimized && (AppSettings.Current.MinimizeToTray || AppSettings.Current.RunInBackground)) main.Hide();
        else if (StartMinimized) main.WindowState = WindowState.Minimized;
        _ = PostLoginAsync();
    }

    private static async Task PostLoginAsync()
    {
        try
        {
            var ctx = await SystemContext.BuildAsync();
            TweakEngine.Instance.Rebuild(ctx);
            if (AppSettings.Current.AutoAnalysis) _ = AnalysisEngine.RunAsync(null, includeNetwork: false);
            var cur = UpdateChecker.Current.ToString(3);
            if (!IsSelfTest && AppSettings.Current.LastRunVersion != cur)
            {
                var prev = AppSettings.Current.LastRunVersion != "" ? AppSettings.Current.LastRunVersion : AppSettings.Current.LastSeenVersion;
                if (prev != "") Notifier.Success(Loc.F("Update.Done", cur));
                AppSettings.Current.LastRunVersion = cur; AppSettings.Save();
            }
            if (AppSettings.Current.CheckForUpdates && await UpdateChecker.CheckAsync() is { State: UpdateChecker.State.Available } u)
                Notifier.Show(Loc.F("Update.AvailableToast", u.Version), ToastKind.Info);
        }
        catch (Exception ex) { Log.Error("Initialisierung nach Login fehlgeschlagen", ex); }
    }

    public static void Logout()
    {
        OverlayService.Instance.Shutdown();
        AuthService.Logout();
        var old = Current.MainWindow;
        ShowLogin();
        old?.Close();
    }

    public static void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        Log.Info("ZERO OPTIMIZE wird beendet.");
        try { GameModeService.Instance.Stop(); } catch { }
        try { OverlayService.Instance.Shutdown(); } catch { }
        try { FpsMonitor.Instance.Dispose(); } catch { }
        try { LiveMonitor.Instance.Dispose(); } catch { }
        try { HotkeyManager.Instance.Dispose(); } catch { }
        try { TrayService.Instance.Dispose(); } catch { }
        Current.Shutdown(0);
    }

    private void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("UI-Fehler", e.Exception);
        e.Handled = true;
        try { Notifier.Error(Loc.T("Common.UnexpectedError") + " " + e.Exception.Message); } catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _single?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}
