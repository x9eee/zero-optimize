using System.Diagnostics;
using System.Net.NetworkInformation;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Monitoring;

public sealed class LiveSnapshot
{
    public DateTime Time { get; init; } = DateTime.Now;
    public double CpuUsage { get; init; } = double.NaN;
    public double CpuMhz { get; init; }
    public double? CpuTemp { get; init; }
    public string CpuTempSource { get; init; } = "";
    public double RamUsedBytes { get; init; }
    public double RamTotalBytes { get; init; }
    public double RamPct => RamTotalBytes > 0 ? 100 * RamUsedBytes / RamTotalBytes : double.NaN;
    public GpuSample Gpu { get; init; } = new();
    public double NetDownBps { get; init; }
    public double NetUpBps { get; init; }
    public double VramPct => Gpu.VramTotalBytes > 0 ? 100 * Gpu.VramUsedBytes / Gpu.VramTotalBytes : double.NaN;
}

/// <summary>
/// Gemeinsamer Live-Monitor (1 Hz). Laeuft nur, solange mindestens ein Verbraucher angemeldet ist
/// (Dashboard sichtbar, Overlay aktiv, Game Mode) - keine unnoetige Hintergrundlast.
/// </summary>
public sealed class LiveMonitor : IDisposable
{
    public static LiveMonitor Instance { get; } = new();
    public event Action<LiveSnapshot>? Updated;
    public LiveSnapshot? Last { get; private set; }

    public const int HistoryLength = 60;
    private readonly Queue<double> _cpuH = new(), _gpuH = new(), _ramH = new(), _downH = new(), _upH = new();
    private static double[] H(Queue<double> q) { lock (q) return q.ToArray(); }
    public double[] CpuHistory => H(_cpuH);
    public double[] GpuHistory => H(_gpuH);
    public double[] RamHistory => H(_ramH);
    public double[] DownHistory => H(_downH);
    public double[] UpHistory => H(_upH);

    private readonly object _gate = new();
    private readonly HashSet<object> _subscribers = new();
    private int _perProcessSubscribers;
    private Timer? _timer;
    private GpuMonitor? _gpu;
    private long _pIdle, _pKernel, _pUser;
    private PerformanceCounter? _perfPct;
    private List<PerformanceCounter>? _thermal;
    private bool _thermalTried;
    private long _pRx, _pTx; private DateTime _pNet;
    private int _busy;
    private volatile bool _warm;
    private Task? _warmTask;

    /// <summary>Langsame Leistungsindikatoren (Takt, Thermalzonen, GPU-Zaehler) im Hintergrund vorbereiten,
    /// damit CPU/RAM/Netzwerk sofort angezeigt werden.</summary>
    private void WarmUp()
    {
        try { _perfPct = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true); _perfPct.NextValue(); }
        catch { _perfPct = null; }
        try { ReadThermal(); } catch { }
        try { _gpu ??= new GpuMonitor(); _gpu.Sample(false); } catch (Exception ex) { Log.Warn("GPU-Monitor: " + ex.Message); }
        _warm = true;
    }

    public void Subscribe(object owner, bool perProcessGpu = false)
    {
        lock (_gate)
        {
            if (_subscribers.Add(owner) && perProcessGpu) _perProcessSubscribers++;
            if (_timer == null)
            {
                _warmTask ??= Task.Run(WarmUp);
                if (Win32.GetSystemTimes(out var i0, out var k0, out var u0)) { _pIdle = i0; _pKernel = k0; _pUser = u0; }
                _timer = new Timer(_ => Tick(), null, 400, 1000);
                Log.Debug("Live-Monitor gestartet.");
            }
        }
    }

    public void Unsubscribe(object owner, bool perProcessGpu = false)
    {
        lock (_gate)
        {
            if (_subscribers.Remove(owner) && perProcessGpu) _perProcessSubscribers = Math.Max(0, _perProcessSubscribers - 1);
            if (_subscribers.Count == 0 && _timer != null)
            {
                _timer.Dispose(); _timer = null;
                Log.Debug("Live-Monitor pausiert (keine Verbraucher).");
            }
        }
    }

    private void Tick()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            // CPU
            double cpu = double.NaN;
            if (Win32.GetSystemTimes(out var idle, out var kernel, out var user))
            {
                if (_pKernel != 0)
                {
                    var dIdle = idle - _pIdle; var dTotal = (kernel - _pKernel) + (user - _pUser);
                    if (dTotal > 0) cpu = Math.Clamp(100.0 * (dTotal - dIdle) / dTotal, 0, 100);
                }
                _pIdle = idle; _pKernel = kernel; _pUser = user;
            }
            var hw = HardwareInfo.Cached;
            double mhz = hw?.CpuBaseMhz ?? 0;
            double? temp = null; string tsrc = "";
            var gpu = new GpuSample();
            if (_warm)
            {
                try
                {
                    if (_perfPct != null)
                    {
                        var p = _perfPct.NextValue();
                        if (p > 0 && mhz > 0) mhz = mhz * p / 100.0;
                    }
                }
                catch { _perfPct = null; }
                (temp, tsrc) = ReadThermal();
                if (_gpu != null) gpu = _gpu.Sample(_perProcessSubscribers > 0);
            }
            else mhz = 0;
            var mem = Win32.Memory();

            // Netzwerk
            long rx = 0, tx = 0;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                    var st = ni.GetIPStatistics();
                    rx += st.BytesReceived; tx += st.BytesSent;
                }
            }
            catch { }
            double down = 0, up = 0;
            var now = DateTime.UtcNow;
            if (_pNet != default)
            {
                var dt = (now - _pNet).TotalSeconds;
                if (dt > 0) { down = Math.Max(0, (rx - _pRx) / dt); up = Math.Max(0, (tx - _pTx) / dt); }
            }
            _pRx = rx; _pTx = tx; _pNet = now;

            var snap = new LiveSnapshot
            {
                CpuUsage = cpu, CpuMhz = mhz, CpuTemp = temp, CpuTempSource = tsrc,
                RamTotalBytes = mem.ullTotalPhys, RamUsedBytes = mem.ullTotalPhys - mem.ullAvailPhys,
                Gpu = gpu, NetDownBps = down, NetUpBps = up,
            };
            Push(_cpuH, cpu); Push(_gpuH, gpu.Usage); Push(_ramH, snap.RamPct); Push(_downH, down); Push(_upH, up);
            Last = snap;
            Updated?.Invoke(snap);
        }
        catch (Exception ex) { Log.Warn("Live-Monitor Fehler: " + ex.Message); }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    private static void Push(Queue<double> q, double v)
    {
        lock (q) { q.Enqueue(double.IsNaN(v) ? 0 : v); while (q.Count > HistoryLength) q.Dequeue(); }
    }

    /// <summary>ACPI-Thermalzonen ueber Windows-Leistungsindikatoren (keine Kernel-Treiber noetig).</summary>
    private (double?, string) ReadThermal()
    {
        try
        {
            if (!_thermalTried)
            {
                _thermalTried = true;
                if (PerformanceCounterCategory.Exists("Thermal Zone Information"))
                {
                    var cat = new PerformanceCounterCategory("Thermal Zone Information");
                    _thermal = cat.GetInstanceNames().Select(n => new PerformanceCounter("Thermal Zone Information", "Temperature", n, true)).ToList();
                }
            }
            if (_thermal is { Count: > 0 })
            {
                var vals = _thermal.Select(c => { try { return c.NextValue() - 273.15; } catch { return double.NaN; } })
                                   .Where(v => !double.IsNaN(v) && v > 5 && v < 115).ToList();
                if (vals.Count > 0) return (vals.Max(), "ACPI");
            }
        }
        catch { _thermal = null; }
        return (null, "");
    }

    public void Dispose()
    {
        lock (_gate) { _timer?.Dispose(); _timer = null; }
        _gpu?.Dispose();
    }
}
