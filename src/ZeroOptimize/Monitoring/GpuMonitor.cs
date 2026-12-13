using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZeroOptimize.Monitoring;

public sealed class GpuSample
{
    public double Usage = double.NaN;
    public double? Temperature;
    public double VramUsedBytes = double.NaN;
    public double VramTotalBytes = double.NaN;
    public double? CoreClockMhz;
    public double? PowerWatts;
    public string Source = "";
    public Dictionary<int, double> PerProcess = new();
}

/// <summary>
/// GPU-Telemetrie: NVIDIA ueber die offizielle NVML-Bibliothek des Treibers, alle Hersteller ueber die
/// Windows-Leistungsindikatoren "GPU Engine" / "GPU Adapter Memory". Temperaturen anderer Hersteller sind
/// ohne Kernel-Treiber nicht verfuegbar und werden ehrlich als "nicht verfuegbar" angezeigt.
/// </summary>
public sealed class GpuMonitor : IDisposable
{
    #region NVML
    [StructLayout(LayoutKind.Sequential)] private struct NvmlUtil { public uint Gpu, Memory; }
    [StructLayout(LayoutKind.Sequential)] private struct NvmlMem { public ulong Total, Free, Used; }
    [DllImport("nvml.dll")] private static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] private static extern int nvmlShutdown();
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetCount_v2(out uint count);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetHandleByIndex_v2(uint idx, out IntPtr dev);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetUtilizationRates(IntPtr dev, out NvmlUtil u);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetTemperature(IntPtr dev, int sensor, out uint t);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetMemoryInfo(IntPtr dev, out NvmlMem m);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetClockInfo(IntPtr dev, int type, out uint mhz);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetPowerUsage(IntPtr dev, out uint mw);
    #endregion

    private IntPtr _nvDevice = IntPtr.Zero;
    private bool _nvmlOk;
    private readonly Dictionary<string, CounterSample> _prevEngine = new();
    private bool _countersOk = true;

    public bool NvmlAvailable => _nvmlOk;

    public GpuMonitor()
    {
        try
        {
            if (nvmlInit_v2() == 0 && nvmlDeviceGetCount_v2(out var n) == 0 && n > 0 && nvmlDeviceGetHandleByIndex_v2(0, out _nvDevice) == 0)
            {
                _nvmlOk = true;
                Log.Info("NVML verfuegbar (NVIDIA-Telemetrie aktiv).");
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        catch (Exception ex) { Log.Warn("NVML-Init fehlgeschlagen: " + ex.Message); }
    }

    public GpuSample Sample(bool perProcess)
    {
        var s = new GpuSample();
        if (_nvmlOk)
        {
            try
            {
                if (nvmlDeviceGetUtilizationRates(_nvDevice, out var u) == 0) s.Usage = u.Gpu;
                if (nvmlDeviceGetTemperature(_nvDevice, 0, out var t) == 0) s.Temperature = t;
                if (nvmlDeviceGetMemoryInfo(_nvDevice, out var m) == 0) { s.VramUsedBytes = m.Used; s.VramTotalBytes = m.Total; }
                if (nvmlDeviceGetClockInfo(_nvDevice, 0, out var c) == 0) s.CoreClockMhz = c;
                if (nvmlDeviceGetPowerUsage(_nvDevice, out var p) == 0) s.PowerWatts = p / 1000.0;
                s.Source = "NVML";
            }
            catch (Exception ex) { Log.Warn("NVML-Abfrage fehlgeschlagen: " + ex.Message); _nvmlOk = false; }
        }
        if (_countersOk && (perProcess || double.IsNaN(s.Usage) || double.IsNaN(s.VramUsedBytes)))
            SampleCounters(s, perProcess);
        return s;
    }

    private void SampleCounters(GpuSample s, bool perProcess)
    {
        try
        {
            if (!PerformanceCounterCategory.Exists("GPU Engine")) { _countersOk = false; return; }
            var data = new PerformanceCounterCategory("GPU Engine").ReadCategory();
            var util = data["Utilization Percentage"];
            if (util != null)
            {
                var perLuid3d = new Dictionary<string, double>();
                var procs = new Dictionary<int, double>();
                var seen = new HashSet<string>();
                foreach (InstanceData inst in util.Values)
                {
                    var name = inst.InstanceName;
                    seen.Add(name);
                    if (_prevEngine.TryGetValue(name, out var prev))
                    {
                        var v = CounterSample.Calculate(prev, inst.Sample);
                        if (v > 0 && !float.IsNaN(v))
                        {
                            var luidIdx = name.IndexOf("_luid_", StringComparison.Ordinal);
                            var phys = name.IndexOf("_phys_", StringComparison.Ordinal);
                            var luid = luidIdx >= 0 && phys > luidIdx ? name.Substring(luidIdx, phys - luidIdx) : "x";
                            var engType = name[(name.LastIndexOf("engtype_", StringComparison.Ordinal) + 8)..];
                            var key = luid + "|" + engType;
                            perLuid3d[key] = perLuid3d.GetValueOrDefault(key) + v;
                            if (perProcess && name.StartsWith("pid_"))
                            {
                                var us = name.IndexOf('_', 4);
                                if (us > 4 && int.TryParse(name.AsSpan(4, us - 4), out var pid))
                                    procs[pid] = Math.Max(procs.GetValueOrDefault(pid), Math.Min(100, v));
                            }
                        }
                    }
                    _prevEngine[name] = inst.Sample;
                }
                foreach (var k in _prevEngine.Keys.Where(k => !seen.Contains(k)).ToList()) _prevEngine.Remove(k);
                if (double.IsNaN(s.Usage) && perLuid3d.Count > 0) s.Usage = Math.Min(100, perLuid3d.Values.Max());
                if (perProcess) s.PerProcess = procs;
                if (s.Source == "") s.Source = "PerfCounter";
            }
            if (double.IsNaN(s.VramUsedBytes) && PerformanceCounterCategory.Exists("GPU Adapter Memory"))
            {
                var mem = new PerformanceCounterCategory("GPU Adapter Memory").ReadCategory();
                var ded = mem["Dedicated Usage"];
                if (ded != null)
                {
                    double max = 0;
                    foreach (InstanceData inst in ded.Values) max = Math.Max(max, inst.RawValue);
                    s.VramUsedBytes = max;
                    var total = HardwareInfo.Cached?.PrimaryGpu?.VramBytes ?? 0;
                    if (total > 0) s.VramTotalBytes = total;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn("GPU-Leistungsindikatoren nicht verfuegbar: " + ex.Message);
            _countersOk = false;
        }
    }

    public void Dispose()
    {
        try { if (_nvmlOk) nvmlShutdown(); } catch { }
        _nvmlOk = false;
    }
}
