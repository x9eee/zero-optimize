using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace ZeroOptimize.Monitoring;

public enum FpsState { Stopped, Running, NeedsAdmin, Failed }

public readonly record struct FpsReading(double Fps, double Low1Pct, double FrameTimeMs, int Pid);

/// <summary>
/// FPS-Messung ueber Event Tracing for Windows (Present-Ereignisse von DXGI/D3D9, Fallback DxgKrnl) - das gleiche
/// Prinzip wie PresentMon. Keine Injektion in Spiele, daher anti-cheat-sicher. Benoetigt Administratorrechte.
/// </summary>
public sealed class FpsMonitor : IDisposable
{
    public static FpsMonitor Instance { get; } = new();

    private static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    private static readonly Guid DxgKrnl = new("802EC45A-1E99-4B83-9920-87C98277BA9D");
    private const string SessionName = "ZeroOptimize-FPS";

    private TraceEventSession? _session;
    private readonly object _gate = new();
    private readonly Dictionary<int, List<double>> _presents = new();
    private readonly Dictionary<int, double> _lastApiPresent = new();
    private readonly HashSet<object> _subs = new();
    private readonly int _selfPid = Environment.ProcessId;
    private double _now;

    public FpsState State { get; private set; } = FpsState.Stopped;

    public void Subscribe(object owner)
    {
        lock (_gate)
        {
            _subs.Add(owner);
            if (State is FpsState.Stopped or FpsState.Failed) Start();
        }
    }

    public void Unsubscribe(object owner)
    {
        lock (_gate)
        {
            _subs.Remove(owner);
            if (_subs.Count == 0) Stop();
        }
    }

    private void Start()
    {
        if (!Elevation.IsElevated) { State = FpsState.NeedsAdmin; return; }
        try
        {
            _session = new TraceEventSession(SessionName) { StopOnDispose = true };
            _session.EnableProvider(Dxgi, TraceEventLevel.Informational);
            _session.EnableProvider(D3D9, TraceEventLevel.Informational);
            _session.EnableProvider(DxgKrnl, TraceEventLevel.Informational, 0x8000000 | 0x1);
            _session.Source.AllEvents += OnEvent;
            var s = _session;
            var t = new Thread(() =>
            {
                try { s.Source.Process(); }
                catch (Exception ex) { Log.Warn("ETW-Verarbeitung beendet: " + ex.Message); }
            }) { IsBackground = true, Name = "ZERO FPS ETW" };
            t.Start();
            State = FpsState.Running;
            Log.Info("FPS-Monitor (ETW) gestartet.");
        }
        catch (Exception ex)
        {
            State = FpsState.Failed;
            Log.Error("FPS-Monitor konnte nicht starten", ex);
            try { _session?.Dispose(); } catch { }
            _session = null;
        }
    }

    private void Stop()
    {
        try { _session?.Dispose(); } catch { }
        _session = null;
        lock (_presents) { _presents.Clear(); _lastApiPresent.Clear(); }
        if (State == FpsState.Running) { State = FpsState.Stopped; Log.Info("FPS-Monitor gestoppt."); }
        else if (State != FpsState.NeedsAdmin) State = FpsState.Stopped;
    }

    private void OnEvent(TraceEvent e)
    {
        var pid = e.ProcessID;
        if (pid == _selfPid || pid <= 4) return;
        var id = (int)e.ID;
        var g = e.ProviderGuid;
        var ts = e.TimeStampRelativeMSec;
        bool api = (g == Dxgi && (id == 42 || id == 55)) || (g == D3D9 && id == 1);
        bool krnl = g == DxgKrnl && id == 184;
        if (!api && !krnl) return;
        lock (_presents)
        {
            _now = Math.Max(_now, ts);
            if (api) _lastApiPresent[pid] = ts;
            else if (_lastApiPresent.TryGetValue(pid, out var last) && ts - last < 2000) return; // API-Ereignisse bevorzugen
            if (!_presents.TryGetValue(pid, out var list)) _presents[pid] = list = new List<double>(512);
            list.Add(ts);
            if (list.Count > 4000) list.RemoveRange(0, list.Count - 3000);
        }
    }

    /// <summary>FPS der letzten Sekunde, 1%-Low aus den letzten ~10 s.</summary>
    public FpsReading? Read(int pid)
    {
        lock (_presents)
        {
            if (!_presents.TryGetValue(pid, out var list) || list.Count < 2) return null;
            var end = _now;
            var recent = list.Where(t => t > end - 1000).Count();
            if (end - list[^1] > 1500) return null;
            var window = list.Where(t => t > end - 10000).ToList();
            var intervals = new List<double>(window.Count);
            for (int i = 1; i < window.Count; i++) intervals.Add(window[i] - window[i - 1]);
            double low = double.NaN, ft = double.NaN;
            if (intervals.Count > 20)
            {
                intervals.Sort();
                var p99 = intervals[(int)(intervals.Count * 0.99) - 1];
                low = p99 > 0 ? 1000 / p99 : double.NaN;
                ft = intervals.Average();
            }
            return new FpsReading(recent, low, ft, pid);
        }
    }

    /// <summary>Prozess mit den meisten Present-Aufrufen (z. B. fuer das Overlay, wenn kein Fokus-Prozess misst).</summary>
    public int? BusiestPid()
    {
        lock (_presents)
        {
            var end = _now;
            return _presents.Select(kv => (kv.Key, n: kv.Value.Count(t => t > end - 1000))).Where(x => x.n > 0).OrderByDescending(x => x.n).Select(x => (int?)x.Key).FirstOrDefault();
        }
    }

    public void Dispose() => Stop();
}
