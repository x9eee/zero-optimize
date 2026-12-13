using System.Diagnostics;
using Microsoft.Win32;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Games;

public enum GameModeState { Idle, Launching, Running, Restoring }

public sealed class GameSessionJournal
{
    public DateTime Started { get; set; } = DateTime.Now;
    public string GameKey { get; set; } = "";
    public string GameName { get; set; } = "";
    public string? OriginalPowerScheme { get; set; }
    public int? OriginalToasts { get; set; }
    public bool ToastsChanged { get; set; }
    public List<string> ClosedApps { get; set; } = new();
    /// <summary>Temporaer geaenderte Prozessprioritaeten (werden nach Spielende exakt zurueckgesetzt).</summary>
    public List<PriorityChange> Priorities { get; set; } = new();
    public bool Auto { get; set; }
}

public sealed class PriorityChange
{
    public int Pid { get; set; }
    public string Name { get; set; } = "";
    public long StartTicks { get; set; }
    public int Original { get; set; }
}

public sealed class SessionSummary
{
    public string Game { get; set; } = "";
    public DateTime Start { get; set; }
    public TimeSpan Duration { get; set; }
    public double? AvgFps { get; set; }
    public double? Low1 { get; set; }
    public double AvgCpu { get; set; }
    public double? AvgGpu { get; set; }
    public double? MaxCpuTemp { get; set; }
    public double? MaxGpuTemp { get; set; }
    public double? AvgPing { get; set; }
    public int ClosedApps { get; set; }
}

public sealed record CandidateApp(string Name, string? Path, long RamBytes, string Title);

/// <summary>
/// ZERO GAME MODE: startet ein Spiel, wendet temporaere Optimierungen an (Energieplan, Prioritaet, Benachrichtigungen,
/// Schliessen freigegebener Apps), ueberwacht das System und stellt nach Spielende alles wieder her.
/// Wichtige Windows-Prozesse und Sicherheitssoftware werden niemals beendet. Crash-sicher durch Journal.
/// </summary>
public sealed class GameModeService
{
    public static GameModeService Instance { get; } = new();
    public GameModeState State { get; private set; } = GameModeState.Idle;
    public GameInfo? Game { get; private set; }
    public LiveSnapshot? Live { get; private set; }
    public FpsReading? Fps { get; private set; }
    public double? Ping { get; private set; }
    public string StatusText { get; private set; } = "";
    public SessionSummary? LastSummary { get; private set; }
    public event Action? Changed;

    private CancellationTokenSource? _cts;
    private int _gamePid;
    private readonly List<double> _fps = new(), _low = new(), _cpu = new(), _gpu = new(), _ping = new();
    private double? _maxCpuT, _maxGpuT;
    private DateTime _start;

    private const string ToastKey = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";

    /// <summary>Laufende Benutzer-Apps, die optional geschlossen werden duerfen (nie System, Sicherheit, Treiber, Anti-Cheat).</summary>
    public static List<CandidateApp> CandidateApps(string? exceptExe = null)
    {
        var list = new List<CandidateApp>();
        foreach (var p in ProcessMonitor.Sample().Where(p => !p.Protected && p.SessionId != 0 && p.Status == ProcStatus.App)
                     .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (exceptExe != null && Path.GetFileNameWithoutExtension(exceptExe).Equals(p.Key, StringComparison.OrdinalIgnoreCase)) continue;
            if (Tweaks.StartupManager.Classify(p.Key, "") is Tweaks.StartupKind.Security or Tweaks.StartupKind.Hardware) continue;
            if (p.Key.Equals("ZeroOptimize", StringComparison.OrdinalIgnoreCase)) continue;
            string? path = null;
            try { using var proc = Process.GetProcessById(p.First().Pid); path = proc.MainModule?.FileName; } catch { }
            list.Add(new CandidateApp(p.Key, path, p.Sum(x => x.RamBytes), p.FirstOrDefault(x => x.WindowTitle != "")?.WindowTitle ?? ""));
        }
        return list.OrderByDescending(a => a.RamBytes).ToList();
    }

    public void RecoverOnStartup()
    {
        if (!File.Exists(AppPaths.GameSessionJournal)) return;
        var j = JsonStore.Load<GameSessionJournal?>(AppPaths.GameSessionJournal, () => null);
        if (j != null) { Log.Warn("Unterbrochene Game-Mode-Sitzung gefunden - stelle temporaere Aenderungen wieder her."); Restore(j, relaunch: false); }
        try { File.Delete(AppPaths.GameSessionJournal); } catch { }
    }

    /// <summary>True, wenn die laufende Sitzung automatisch fuer ein bereits gestartetes Spiel aktiviert wurde.</summary>
    public bool IsAuto { get; private set; }

    private GameSessionJournal Begin(GameInfo game, bool auto)
    {
        Game = game; State = GameModeState.Launching; _cts = new CancellationTokenSource(); IsAuto = auto;
        _fps.Clear(); _low.Clear(); _cpu.Clear(); _gpu.Clear(); _ping.Clear(); _maxCpuT = _maxGpuT = null; Fps = null;
        var j = new GameSessionJournal { GameKey = game.Key, GameName = game.Name, Auto = auto };
        Status(Loc.T("GM.Preparing"));
        JsonStore.Save(AppPaths.GameSessionJournal, j);
        return j;
    }

    public async Task StartAsync(GameInfo game)
    {
        if (State != GameModeState.Idle) return;
        var j = Begin(game, false);
        try
        {
            await PrepareAsync(j, attach: false);

            // 4) Spiel starten
            Status(Loc.F("GM.Launching", game.Name));
            Launch(game);
            var exeName = Path.GetFileNameWithoutExtension(game.ExeName);
            var sw = Stopwatch.StartNew();
            while (_gamePid == 0 && sw.Elapsed.TotalSeconds < 240 && !_cts!.IsCancellationRequested)
            {
                var proc = string.IsNullOrEmpty(exeName) ? null : Process.GetProcessesByName(exeName).FirstOrDefault();
                if (proc != null) { _gamePid = proc.Id; proc.Dispose(); break; }
                await Task.Delay(1000, _cts.Token);
            }
            if (_gamePid == 0) { Status(Loc.T("GM.NotDetected")); await EndAsync(); return; }
            GameAutoWatcher.MarkHandled(_gamePid);
            await BeginRunningAsync(j);
        }
        catch (OperationCanceledException) { await EndAsync(); }
        catch (Exception ex) { Log.Error("Game Mode Start fehlgeschlagen", ex); Status(ex.Message); await EndAsync(); }
    }

    /// <summary>Aktiviert den Gaming-Modus fuer ein bereits laufendes Spiel (manuell oder durch die automatische Erkennung).</summary>
    public async Task AttachAsync(GameInfo game, int pid, bool auto)
    {
        if (State != GameModeState.Idle) return;
        var j = Begin(game, auto);
        try
        {
            _gamePid = pid;
            GameAutoWatcher.MarkHandled(pid);
            await PrepareAsync(j, attach: true);
            await BeginRunningAsync(j);
        }
        catch (OperationCanceledException) { await EndAsync(); }
        catch (Exception ex) { Log.Error("Game Mode (laufendes Spiel) fehlgeschlagen", ex); Status(ex.Message); await EndAsync(); }
    }

    /// <summary>Schritte 1-3: freigegebene Apps schliessen, Energieplan, Benachrichtigungen. Alles wird vorher im Journal festgehalten.</summary>
    private async Task PrepareAsync(GameSessionJournal j, bool attach)
    {
        var s = AppSettings.Current;
        {
            // 1) Freigegebene Apps schliessen (erst hoeflich, dann nach Zeitlimit beenden)
            var toClose = s.GameModeCloseApps.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var name in toClose)
            {
                if (ProcessMonitor.ProtectedNames.Contains(name)) continue;
                // Laeuft das Spiel bereits, bleiben Launcher offen: Steam, Epic & Co. halten oft die Verbindung zum Spiel.
                if (attach && BackgroundOptimizer.Categorize(new ProcGroup { Name = name, MinSession = 1 }) is ProcCategory.Launcher or ProcCategory.Game) continue;
                foreach (var p in Process.GetProcessesByName(name))
                {
                    using (p)
                    {
                        try
                        {
                            if (p.SessionId == 0) continue;
                            var path = p.MainModule?.FileName;
                            if (path != null && !j.ClosedApps.Contains(path)) j.ClosedApps.Add(path);
                            if (!p.CloseMainWindow() || !await Task.Run(() => p.WaitForExit(4000))) p.Kill();
                            Log.Info($"Game Mode: {name} geschlossen.");
                        }
                        catch (Exception ex) { Log.Warn($"Game Mode: {name} nicht geschlossen: {ex.Message}"); }
                    }
                }
            }
            // 2) Energieplan
            if (s.GameModePowerPlan)
            {
                var cur = PowerApi.Active();
                if (cur != PowerApi.HighPerformance && PowerApi.Schemes().Contains(PowerApi.HighPerformance) && PowerApi.Set(PowerApi.HighPerformance))
                    j.OriginalPowerScheme = cur.ToString();
            }
            // 3) Benachrichtigungen pausieren
            if (s.GameModePauseNotifications)
            {
                using var k = Registry.CurrentUser.CreateSubKey(ToastKey, true);
                j.OriginalToasts = k.GetValue("ToastEnabled") as int?;
                k.SetValue("ToastEnabled", 0, RegistryValueKind.DWord);
                j.ToastsChanged = true;
            }
            JsonStore.Save(AppPaths.GameSessionJournal, j);
        }
    }

    /// <summary>Schritt 5+: Spiel priorisieren, Hintergrund entlasten, Ueberwachung starten.</summary>
    private Task BeginRunningAsync(GameSessionJournal j)
    {
        var s = AppSettings.Current;
        var game = Game!;
        // 5) Prioritaet des Spiels (nur ohne Anti-Cheat - geschuetzte Spiele werden gar nicht angefasst)
        if (s.GameModePriority && !game.HasAntiCheat)
        {
            try
            {
                using var gp = Process.GetProcessById(_gamePid);
                var orig = gp.PriorityClass;
                if (orig is ProcessPriorityClass.Normal or ProcessPriorityClass.AboveNormal)
                {
                    j.Priorities.Add(new PriorityChange { Pid = gp.Id, Name = gp.ProcessName, StartTicks = gp.StartTime.Ticks, Original = (int)orig });
                    JsonStore.Save(AppPaths.GameSessionJournal, j);
                    gp.PriorityClass = ProcessPriorityClass.High;
                }
            }
            catch (Exception ex) { Log.Warn("Prioritaet nicht setzbar: " + ex.Message); }
        }
        // 6) Hintergrund entlasten: unnoetige Hintergrundprozesse (Updater, Browser ohne Fenster, Cloud-Sync, Windows-Hintergrund-Apps)
        //    bekommen voruebergehend niedrigere Prioritaet. Nie System, Sicherheit, Treiber, Anti-Cheat, Voice-Chat, Aufnahme oder Audio.
        if (s.GameModeLowerBackground) LowerBackground(j);
        if (s.GameModeShowOverlay && !Overlay.OverlayService.Instance.IsVisible)
            System.Windows.Application.Current.Dispatcher.Invoke(() => Overlay.OverlayService.Instance.Show());

        State = GameModeState.Running; _start = DateTime.Now;
        Status(Loc.F(IsAuto ? "GM.RunningAuto" : "GM.Running", game.Name));
        LiveMonitor.Instance.Subscribe(this);
        FpsMonitor.Instance.Subscribe(this);
        LiveMonitor.Instance.Updated += OnLive;
        _ = MonitorLoop(_cts!.Token);
        return Task.CompletedTask;
    }

    private void LowerBackground(GameSessionJournal j)
    {
        try
        {
            var groups = BackgroundOptimizer.Group(ProcessMonitor.Sample());
            foreach (var g in groups.Where(g => g.CanEnd && !g.HasWindow && g.Category is ProcCategory.Updater or ProcCategory.Browser or ProcCategory.CloudSync or ProcCategory.WindowsApp))
            {
                foreach (var pid in g.Pids)
                {
                    try
                    {
                        using var p = Process.GetProcessById(pid);
                        var orig = p.PriorityClass;
                        if (orig != ProcessPriorityClass.Normal) continue;
                        j.Priorities.Add(new PriorityChange { Pid = pid, Name = p.ProcessName, StartTicks = p.StartTime.Ticks, Original = (int)orig });
                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                    }
                    catch { }
                }
            }
            JsonStore.Save(AppPaths.GameSessionJournal, j);
            if (j.Priorities.Count > 0) Log.Info($"Game Mode: {j.Priorities.Count} Prioritaeten voruebergehend angepasst.");
        }
        catch (Exception ex) { Log.Warn("Hintergrund entlasten: " + ex.Message); }
    }

    private static void Launch(GameInfo g)
    {
        if (!string.IsNullOrEmpty(g.LaunchUri))
        {
            if (g.LaunchUri.StartsWith('"'))
            {
                var end = g.LaunchUri.IndexOf('"', 1);
                Process.Start(new ProcessStartInfo(g.LaunchUri[1..end], g.LaunchUri[(end + 1)..].Trim()) { UseShellExecute = true });
            }
            else Process.Start(new ProcessStartInfo(g.LaunchUri) { UseShellExecute = true });
        }
        else if (!string.IsNullOrEmpty(g.ExePath))
            Process.Start(new ProcessStartInfo(g.ExePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(g.ExePath) });
        else throw new InvalidOperationException(Loc.T("GM.NoExe"));
    }

    private async Task MonitorLoop(CancellationToken ct)
    {
        int missing = 0;
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(1000);
            bool alive;
            try { using var p = Process.GetProcessById(_gamePid); alive = !p.HasExited; } catch { alive = false; }
            if (!alive)
            {
                // Spiele mit Startprogramm: nach neuem Prozess gleichen Namens suchen
                var p2 = string.IsNullOrEmpty(Game?.ExeName) ? null : Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Game.ExeName)).FirstOrDefault();
                if (p2 != null) { _gamePid = p2.Id; p2.Dispose(); missing = 0; continue; }
                if (++missing >= 8) break;
            }
            else missing = 0;
            if (_gamePid != 0 && FpsMonitor.Instance.Read(_gamePid) is { } f)
            {
                Fps = f; _fps.Add(f.Fps);
                if (!double.IsNaN(f.Low1Pct)) _low.Add(f.Low1Pct);
            }
            if ((DateTime.Now - _start).TotalSeconds % 3 < 1)
            {
                try
                {
                    using var ping = new System.Net.NetworkInformation.Ping();
                    var r = await ping.SendPingAsync("1.1.1.1", 1000);
                    Ping = r.Status == System.Net.NetworkInformation.IPStatus.Success ? r.RoundtripTime : null;
                    if (Ping.HasValue) _ping.Add(Ping.Value);
                }
                catch { }
            }
            Changed?.Invoke();
        }
        await EndAsync();
    }

    private void OnLive(LiveSnapshot s)
    {
        Live = s;
        if (State != GameModeState.Running) return;
        if (!double.IsNaN(s.CpuUsage)) _cpu.Add(s.CpuUsage);
        if (!double.IsNaN(s.Gpu.Usage)) _gpu.Add(s.Gpu.Usage);
        if (s.CpuTemp.HasValue) _maxCpuT = Math.Max(_maxCpuT ?? 0, s.CpuTemp.Value);
        if (s.Gpu.Temperature.HasValue) _maxGpuT = Math.Max(_maxGpuT ?? 0, s.Gpu.Temperature.Value);
    }

    public void Stop()
    {
        if (_gamePid != 0) GameAutoWatcher.MarkHandled(_gamePid);
        _cts?.Cancel();
    }

    private async Task EndAsync()
    {
        if (State == GameModeState.Idle || State == GameModeState.Restoring) return;
        State = GameModeState.Restoring;
        Status(Loc.T("GM.Restoring"));
        LiveMonitor.Instance.Updated -= OnLive;
        LiveMonitor.Instance.Unsubscribe(this);
        FpsMonitor.Instance.Unsubscribe(this);
        var j = JsonStore.Load<GameSessionJournal?>(AppPaths.GameSessionJournal, () => null);
        if (j != null) await Task.Run(() => Restore(j, AppSettings.Current.GameModeRelaunchApps));
        try { File.Delete(AppPaths.GameSessionJournal); } catch { }
        if (_start != default && Game != null)
        {
            LastSummary = new SessionSummary
            {
                Game = Game.Name, Start = _start, Duration = DateTime.Now - _start,
                AvgFps = _fps.Count > 0 ? _fps.Average() : null, Low1 = _low.Count > 0 ? _low.Average() : null,
                AvgCpu = _cpu.Count > 0 ? _cpu.Average() : 0, AvgGpu = _gpu.Count > 0 ? _gpu.Average() : null,
                MaxCpuTemp = _maxCpuT, MaxGpuTemp = _maxGpuT, AvgPing = _ping.Count > 0 ? _ping.Average() : null, ClosedApps = j?.ClosedApps.Count ?? 0,
            };
            Log.Info($"Game-Mode-Sitzung beendet: {Game.Name}, {LastSummary.Duration}, FPS {LastSummary.AvgFps:0}");
        }
        _gamePid = 0; _start = default; IsAuto = false;
        State = GameModeState.Idle;
        Status(Loc.T("GM.Restored"));
    }

    private static void Restore(GameSessionJournal j, bool relaunch)
    {
        foreach (var pc in j.Priorities)
        {
            try
            {
                // Nur derselbe Prozess (PID + Name + Startzeit), damit nie ein spaeter gestarteter Prozess mit wiederverwendeter PID veraendert wird
                using var p = Process.GetProcessById(pc.Pid);
                if (p.HasExited || !p.ProcessName.Equals(pc.Name, StringComparison.OrdinalIgnoreCase) || p.StartTime.Ticks != pc.StartTicks) continue;
                p.PriorityClass = (ProcessPriorityClass)pc.Original;
            }
            catch { }
        }
        try { if (j.OriginalPowerScheme != null && Guid.TryParse(j.OriginalPowerScheme, out var g)) PowerApi.Set(g); } catch (Exception ex) { Log.Warn("Energieplan-Wiederherstellung: " + ex.Message); }
        try
        {
            if (j.ToastsChanged)
            {
                using var k = Registry.CurrentUser.CreateSubKey(ToastKey, true);
                if (j.OriginalToasts.HasValue) k.SetValue("ToastEnabled", j.OriginalToasts.Value, RegistryValueKind.DWord);
                else k.DeleteValue("ToastEnabled", false);
            }
        }
        catch (Exception ex) { Log.Warn("Benachrichtigungen-Wiederherstellung: " + ex.Message); }
        if (relaunch)
            foreach (var app in j.ClosedApps.Where(File.Exists))
            {
                try { Process.Start(new ProcessStartInfo(app) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app) }); } catch { }
            }
        Log.Info("Game Mode: temporaere Aenderungen wiederhergestellt.");
    }

    private void Status(string text) { StatusText = text; Changed?.Invoke(); }
}


/// <summary>
/// Automatische Aktivierung: prueft alle 5 Sekunden (nur Prozessnamen, keine Zugriffe auf Spielprozesse), ob ein bekanntes
/// oder erkanntes Spiel laeuft, und startet dann den Gaming-Modus. Nach Spielende wird alles wiederhergestellt.
/// Hat der Nutzer eine Sitzung manuell beendet, wird dasselbe Spiel bis zu seinem Neustart nicht erneut erfasst.
/// </summary>
public static class GameAutoWatcher
{
    private static Timer? _timer;
    private static readonly HashSet<int> Handled = new();
    private static int _busy;
    public static bool Armed { get; private set; }
    public static event Action? Changed;

    public static void Init()
    {
        if (!AppSettings.Current.GameModeAuto) return;
        _ = Task.Run(() => { try { GameScanner.Scan(); } catch { } }); // erkannte Spiele (Steam, Epic ...) fuer die Erkennung laden
        Arm();
    }

    public static void Arm()
    {
        Armed = true;
        _timer ??= new Timer(Tick, null, 1500, 5000);
        Changed?.Invoke();
    }

    public static void Disarm()
    {
        Armed = false;
        _timer?.Dispose(); _timer = null;
        Changed?.Invoke();
    }

    private static void Tick(object? _)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            if (!Armed || GameModeService.Instance.State != GameModeState.Idle) return;
            var (game, pid) = FindRunningGame();
            lock (Handled)
            {
                Handled.RemoveWhere(p => { try { using var x = Process.GetProcessById(p); return x.HasExited; } catch { return true; } });
                if (game == null || !Handled.Add(pid)) return;
            }
            Log.Info($"Gaming-Modus: {game.Name} erkannt (PID {pid}) - wird automatisch aktiviert.");
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(async () =>
            {
                UI.Notifier.Show(Loc.F("GM.AutoDetected", game.Name));
                await GameModeService.Instance.AttachAsync(game, pid, auto: true);
            });
        }
        catch (Exception ex) { Log.Warn("Spielerkennung: " + ex.Message); }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    /// <summary>Merkt ein laufendes Spiel als erledigt (z. B. nach manuellem Beenden), damit es nicht sofort wieder erfasst wird.</summary>
    public static void MarkHandled(int pid) { lock (Handled) Handled.Add(pid); }

    public static (GameInfo? game, int pid) FindRunningGame()
    {
        var names = BackgroundOptimizer.KnownGameProcessNames();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    var n = p.ProcessName;
                    var isMc = n.Equals("javaw", StringComparison.OrdinalIgnoreCase) && p.MainWindowTitle.Contains("Minecraft", StringComparison.OrdinalIgnoreCase);
                    if (!isMc && !names.Contains(n)) continue;
                    var cached = GameScanner.Cached.FirstOrDefault(g => Path.GetFileNameWithoutExtension(g.ExeName).Equals(n, StringComparison.OrdinalIgnoreCase));
                    if (cached != null) return (cached, p.Id);
                    var known = KnownGames.All.FirstOrDefault(k => k.Exes.Any(e => Path.GetFileNameWithoutExtension(e).Equals(n, StringComparison.OrdinalIgnoreCase)));
                    if (known == null) continue;
                    // Kein MainModule-Zugriff: Spiele mit Anti-Cheat verweigern ihn - der Name genuegt.
                    return (new GameInfo { Key = known.Id, Name = known.Name, ExePath = n + ".exe" }, p.Id);
                }
                catch { }
            }
        }
        return (null, 0);
    }
}
