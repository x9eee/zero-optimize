using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using ZeroOptimize.Core.Native;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Network;
using ZeroOptimize.Tweaks;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Benchmark;

public enum BenchKind { Before, After }

public sealed class BenchMetric
{
    public string Key { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Unit { get; set; } = "";
    public double? Value { get; set; }
    public bool HigherIsBetter { get; set; } = true;
    public string? Unavailable { get; set; }
    public string Group { get; set; } = "";
    /// <summary>Gemessene Streuung zwischen den Durchlaeufen in % (fuer die Messtoleranz).</summary>
    public double Noise { get; set; }
    public string Name => Loc.Instance.Language == "en" ? NameEn : NameDe;
}

public sealed class BenchConditions
{
    public bool OnAc { get; set; }
    public string PowerPlan { get; set; } = "";
    public double IdleCpu { get; set; }
    public double IdleRamPct { get; set; }
    public int AppliedTweaks { get; set; }
    public string Windows { get; set; } = "";
    public string GpuDriver { get; set; } = "";
    public string Duration { get; set; } = "";
    public bool Elevated { get; set; }
    /// <summary>Angewendete Tweaks, die erst nach einem Neustart vollstaendig wirken und seit dem letzten Windows-Start angewendet wurden.</summary>
    public int RestartPending { get; set; }
    /// <summary>Messmethode (fehlt in alten Dateien = 1).</summary>
    public int Version { get; set; } = 1;
}

public sealed class BenchRun
{
    public BenchKind Kind { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
    public BenchConditions Conditions { get; set; } = new();
    public List<BenchMetric> Metrics { get; set; } = new();
}

public sealed class BenchStore { public BenchRun? Before { get; set; } public BenchRun? After { get; set; } public List<BenchRun> History { get; set; } = new(); }

/// <summary>
/// Reproduzierbarer Vorher/Nachher-Benchmark. Alle Werte werden gemessen; was nicht messbar ist, wird als "nicht verfuegbar"
/// mit Grund gekennzeichnet - nichts wird geschaetzt oder erfunden. Gleiche Tests, gleiche Dauer, gleiche Reihenfolge.
/// </summary>
public static class BenchmarkRunner
{
    public static BenchStore Load() => JsonStore.Load(AppPaths.BenchmarkFile, () => new BenchStore());

    // ---------------- Laufstatus (MainWindow schaltet waehrenddessen alle eigenen Animationen ab)
    public static bool IsRunning { get; private set; }
    public static event Action<bool>? RunningChanged;
    public static event Action<double, string>? StepChanged;
    private static CancellationTokenSource? _cts;
    public static void CancelCurrent() { try { _cts?.Cancel(); } catch { } }

    public static async Task<BenchRun> RunAsync(BenchKind kind, IProgress<(double pct, string step)> progress, CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ct = _cts.Token;
        IsRunning = true; RunningChanged?.Invoke(true);
        try { return await RunCore(kind, progress, ct); }
        finally { IsRunning = false; RunningChanged?.Invoke(false); _cts.Dispose(); _cts = null; }
    }

    private static async Task<BenchRun> RunCore(BenchKind kind, IProgress<(double pct, string step)> progress, CancellationToken ct)
    {
        var s = AppSettings.Current;
        double dur = s.BenchmarkDuration switch { BenchmarkDuration.Short => 1.2, BenchmarkDuration.Thorough => 3, _ => 2 };
        int idleSec = s.BenchmarkDuration switch { BenchmarkDuration.Short => 6, BenchmarkDuration.Thorough => 14, _ => 9 };
        var run = new BenchRun { Kind = kind };
        var m = run.Metrics;
        int step = 0; const int steps = 12;
        void P(string de, string en)
        {
            var txt = Loc.Instance.Language == "en" ? en : de;
            var pct = 100.0 * step++ / steps;
            progress.Report((pct, txt)); StepChanged?.Invoke(pct, txt);
        }

        // Ruhephase: eigene Oberflaeche ist jetzt statisch, Windows soll sich beruhigen
        P("System kommt zur Ruhe …", "Letting the system settle …");
        await Task.Delay(2500, ct);

        // Bedingungen + Grundlast (ohne die Last von ZERO OPTIMIZE selbst)
        P("Grundlast messen (ohne ZERO)", "Measuring idle load (excluding ZERO)");
        var hw = await HardwareInfo.GetAsync();
        var idle = await MeasureIdle(idleSec, ct);
        Win32.GetSystemPowerStatus(out var ps);
        var bootedAt = DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64);
        run.Conditions = new BenchConditions
        {
            OnAc = ps.ACLineStatus != 0, PowerPlan = PowerApi.Name(PowerApi.Active()), IdleCpu = idle.cpu, IdleRamPct = idle.ram,
            AppliedTweaks = TweakEngine.Instance.Applied.Count, Windows = $"{hw.OsBuild}.{hw.OsUbr}", GpuDriver = hw.PrimaryGpu?.DriverVersion ?? "",
            Duration = s.BenchmarkDuration.ToString(), Elevated = Elevation.IsElevated, Version = 2,
            RestartPending = TweakEngine.Instance.Applied.Count(r => r.Status == RecordStatus.Applied && r.Restart is RestartKind.Reboot or RestartKind.Logoff && r.AppliedAt > bootedAt),
        };
        Add(m, "idle.cpu", "Hintergrund-CPU-Last (ohne ZERO)", "Background CPU load (excl. ZERO)", "%", idle.cpu, false, "load");
        Add(m, "idle.procs", "Prozesse in deiner Sitzung", "Processes in your session", "", idle.procs, false, "load");
        Add(m, "idle.gpu", "GPU-Grundlast", "Idle GPU load", "%", double.IsNaN(idle.gpu) ? null : idle.gpu, false, "load", double.IsNaN(idle.gpu) ? "GPU-Indikatoren nicht verfügbar" : null);
        Add(m, "idle.ram", "RAM-Auslastung", "RAM usage", "%", idle.ram, false, "load");
        ct.ThrowIfCancellationRequested();

        // Spielrelevant: wie gleichmaessig kann Windows Frames takten?
        P("Frame-Pacing-Test (240 Hz)", "Frame pacing test (240 Hz)");
        var pacing = await Task.Run(() => FramePacing(s.BenchmarkDuration == BenchmarkDuration.Short ? 2 : 4), ct);
        Add(m, "sys.pacing", "Frame-Pacing 240 Hz (Abweichung p99)", "Frame pacing 240 Hz (deviation p99)", "µs", pacing.p99, false, "sys");
        Add(m, "sys.pacing50", "Frame-Pacing 240 Hz (Abweichung Median)", "Frame pacing 240 Hz (deviation median)", "µs", pacing.p50, false, "sys");
        ct.ThrowIfCancellationRequested();

        P("CPU Single-Thread", "CPU single-thread");
        var st = await Task.Run(() => Repeat(() => CpuHash(1, dur)), ct);
        Add(m, "cpu.st", "CPU Single-Thread (SHA-256)", "CPU single-thread (SHA-256)", "MB/s", st.median, true, "cpu", noise: st.noise);
        P("CPU Multi-Thread", "CPU multi-thread");
        var mt = await Task.Run(() => Repeat(() => CpuHash(Environment.ProcessorCount, dur)), ct);
        Add(m, "cpu.mt", $"CPU Multi-Thread ({Environment.ProcessorCount} Threads)", $"CPU multi-thread ({Environment.ProcessorCount} threads)", "MB/s", mt.median, true, "cpu", noise: mt.noise);
        ct.ThrowIfCancellationRequested();

        P("Arbeitsspeicher", "Memory");
        var (bw, lat) = await Task.Run(MemoryTest, ct);
        Add(m, "ram.bw", "RAM-Bandbreite (Kopieren)", "RAM bandwidth (copy)", "GB/s", bw, true, "ram");
        Add(m, "ram.lat", "RAM-Latenz (Zufallszugriff)", "RAM latency (random access)", "ns", lat, false, "ram");

        P("GPU-Test (Direct3D 11)", "GPU test (Direct3D 11)");
        if (s.BenchmarkGpu)
        {
            try
            {
                var g = await Task.Run(() => GpuBench.Run(dur), ct);
                Add(m, "gpu.compute", "GPU-Rechenleistung (Compute)", "GPU compute throughput", "GFLOPS", g.Gflops, true, "gpu");
                Add(m, "gpu.fps", "FPS im ZERO-Render-Test (1080p)", "FPS in ZERO render test (1080p)", "FPS", g.RenderFps, true, "gpu");
            }
            catch (Exception ex)
            {
                Log.Warn("GPU-Benchmark nicht moeglich: " + ex.Message);
                Add(m, "gpu.compute", "GPU-Rechenleistung (Compute)", "GPU compute throughput", "GFLOPS", null, true, "gpu", "Direct3D 11 nicht verfügbar: " + ex.Message);
                Add(m, "gpu.fps", "FPS im ZERO-Render-Test (1080p)", "FPS in ZERO render test (1080p)", "FPS", null, true, "gpu", "Direct3D 11 nicht verfügbar");
            }
        }
        else
        {
            Add(m, "gpu.compute", "GPU-Rechenleistung (Compute)", "GPU compute throughput", "GFLOPS", null, true, "gpu", "In den Einstellungen deaktiviert");
            Add(m, "gpu.fps", "FPS im ZERO-Render-Test (1080p)", "FPS in ZERO render test (1080p)", "FPS", null, true, "gpu", "In den Einstellungen deaktiviert");
        }
        ct.ThrowIfCancellationRequested();

        P("Datenträger", "Storage");
        if (s.BenchmarkDisk)
        {
            try
            {
                var (rd, wr, iops) = await Task.Run(DiskTest, ct);
                Add(m, "disk.read", "Systemlaufwerk lesen (sequenziell)", "System drive read (sequential)", "MB/s", rd, true, "disk");
                Add(m, "disk.write", "Systemlaufwerk schreiben (sequenziell)", "System drive write (sequential)", "MB/s", wr, true, "disk");
                Add(m, "disk.4k", "4K-Zufallslesen (QD1)", "4K random read (QD1)", "IOPS", iops, true, "disk");
            }
            catch (Exception ex) { Add(m, "disk.read", "Systemlaufwerk lesen (sequenziell)", "System drive read (sequential)", "MB/s", null, true, "disk", ex.Message); }
        }

        P("Systemreaktion", "System responsiveness");
        Add(m, "sys.timer", "Scheduler-Latenz (Sleep 1 ms, Median)", "Scheduler latency (sleep 1 ms, median)", "µs", await Task.Run(TimerLatency, ct), false, "sys");
        P("Prozess-Startzeit", "Process start time");
        Add(m, "sys.proc", "Prozess-Startzeit", "Process start time", "ms", await Task.Run(ProcessStart, ct), false, "sys");
        P("Windows-Startzeit", "Windows boot time");
        var boot = BootTime();
        Add(m, "sys.boot", "Letzter Windows-Start (Ereignisprotokoll)", "Last Windows boot (event log)", "s", boot.value, false, "sys", boot.reason);

        P("Netzwerk-Latenz", "Network latency");
        var gw = hw.Adapters.FirstOrDefault(a => a.IsUp && !string.IsNullOrEmpty(a.Gateway))?.Gateway;
        if (!string.IsNullOrEmpty(gw))
        {
            var pg = await NetworkAnalyzer.PingAsync(gw, 10);
            Add(m, "net.gw", "Ping Router", "Ping router", "ms", pg.Ok ? pg.AvgMs : null, false, "net", pg.Ok ? null : "keine Antwort");
        }
        var pi = await NetworkAnalyzer.PingAsync(string.IsNullOrWhiteSpace(s.BenchmarkPingHost) ? "1.1.1.1" : s.BenchmarkPingHost, 15);
        Add(m, "net.ping", $"Ping {pi.Host}", $"Ping {pi.Host}", "ms", pi.Ok ? pi.AvgMs : null, false, "net", pi.Ok ? null : "keine Antwort");
        Add(m, "net.jitter", "Jitter", "Jitter", "ms", pi.Ok ? pi.JitterMs : null, false, "net", pi.Ok ? null : "keine Antwort");
        Add(m, "net.loss", "Paketverlust", "Packet loss", "%", pi.LossPct, false, "net");

        step = steps; progress.Report((100, Loc.T("Bench.Done")));
        var store = Load();
        if (kind == BenchKind.Before) store.Before = run; else store.After = run;
        store.History.Insert(0, run);
        if (store.History.Count > 30) store.History.RemoveRange(30, store.History.Count - 30);
        JsonStore.Save(AppPaths.BenchmarkFile, store);
        Log.Info($"Benchmark ({kind}) abgeschlossen: " + string.Join(", ", m.Select(x => $"{x.Key}={x.Value?.ToString("0.##") ?? "n/a"}")));
        return run;
    }

    private static void Add(List<BenchMetric> m, string key, string de, string en, string unit, double? v, bool higher, string group, string? na = null, double noise = 0) =>
        m.Add(new BenchMetric { Key = key, NameDe = de, NameEn = en, Unit = unit, Value = v is double d && (double.IsNaN(d) || double.IsInfinity(d)) ? null : v, HigherIsBetter = higher, Group = group, Noise = noise, Unavailable = v == null ? na ?? "nicht verfügbar" : null });

    private static double Median(List<double> v)
    {
        if (v.Count == 0) return double.NaN;
        var s = v.OrderBy(x => x).ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }

    private static double Percentile(List<double> v, double p)
    {
        if (v.Count == 0) return double.NaN;
        var s = v.OrderBy(x => x).ToList();
        return s[Math.Clamp((int)Math.Ceiling(p * s.Count) - 1, 0, s.Count - 1)];
    }

    /// <summary>Ein Aufwaermlauf (verworfen) + drei Messlaeufe; Ergebnis = Median, Streuung = Spannweite in %.</summary>
    private static (double median, double noise) Repeat(Func<double> test)
    {
        test(); // Aufwaermen: Turbo, Caches, JIT
        var r = new List<double> { test(), test(), test() };
        var med = Median(r);
        return (med, med > 0 ? (r.Max() - r.Min()) / med * 100 : 0);
    }

    private static async Task<(double cpu, double gpu, double ram, double procs)> MeasureIdle(int seconds, CancellationToken ct)
    {
        var owner = new object();
        LiveMonitor.Instance.Subscribe(owner);
        var cpu = new List<double>(); var gpu = new List<double>(); var ram = new List<double>();
        void On(LiveSnapshot s) { if (!double.IsNaN(s.CpuUsage)) cpu.Add(s.CpuUsage); if (!double.IsNaN(s.Gpu.Usage)) gpu.Add(s.Gpu.Usage); ram.Add(s.RamPct); }
        await Task.Delay(1200, ct); // erste Messwerte des Monitors verwerfen
        using var self = Process.GetCurrentProcess();
        self.Refresh();
        var ownStart = self.TotalProcessorTime; var sw = Stopwatch.StartNew();
        LiveMonitor.Instance.Updated += On;
        try { await Task.Delay(TimeSpan.FromSeconds(seconds), ct); }
        finally { LiveMonitor.Instance.Updated -= On; LiveMonitor.Instance.Unsubscribe(owner); }
        self.Refresh();
        // Eigene CPU-Zeit von ZERO OPTIMIZE (inkl. Messung selbst) herausrechnen
        var ownPct = (self.TotalProcessorTime - ownStart).TotalMilliseconds / (sw.Elapsed.TotalMilliseconds * Environment.ProcessorCount) * 100;
        var sid = self.SessionId;
        int procs = 0;
        foreach (var p in Process.GetProcesses()) { try { if (p.SessionId == sid) procs++; } catch { } finally { p.Dispose(); } }
        var cpuMed = Median(cpu);
        return (double.IsNaN(cpuMed) ? double.NaN : Math.Max(0, cpuMed - ownPct), Median(gpu), Median(ram), procs);
    }

    // Hochaufloesender Wartetimer (Windows 10 1803+): gleiche Mechanik, die Spiele fuer ihr Frame-Limit nutzen.
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attr, string? name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr cb, IntPtr arg, bool resume);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

    internal static (double p50, double p99) FramePacingForTest(double seconds) => FramePacing(seconds);

    /// <summary>Simuliert ein 240-FPS-Frame-Limit und misst, wie weit jeder Frame zu spaet kommt (µs).</summary>
    private static (double p50, double p99) FramePacing(double seconds)
    {
        const uint HighRes = 0x2, Access = 0x1F0003;
        var h = CreateWaitableTimerExW(IntPtr.Zero, null, HighRes, Access);
        bool highRes = h != IntPtr.Zero;
        if (!highRes) { h = CreateWaitableTimerExW(IntPtr.Zero, null, 0, Access); Win32.timeBeginPeriod(1); }
        try
        {
            const double frameMs = 1000.0 / 240.0;
            var devs = new List<double>();
            var sw = Stopwatch.StartNew();
            double next = 0;
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                next += frameMs;
                var waitMs = next - sw.Elapsed.TotalMilliseconds;
                if (waitMs > 0)
                {
                    long due = -(long)(waitMs * 10000);
                    if (SetWaitableTimer(h, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) WaitForSingleObject(h, 100);
                }
                var late = sw.Elapsed.TotalMilliseconds - next;
                devs.Add(Math.Max(0, late) * 1000);
                if (late > frameMs * 4) next = sw.Elapsed.TotalMilliseconds; // nach grossem Haenger neu synchronisieren
            }
            return (Median(devs), Percentile(devs, 0.99));
        }
        finally { CloseHandle(h); if (!highRes) Win32.timeEndPeriod(1); }
    }

    private static double CpuHash(int threads, double seconds)
    {
        var results = new double[threads];
        var ts = Enumerable.Range(0, threads).Select(t => new Thread(() =>
        {
            var data = new byte[64 * 1024]; new Random(t).NextBytes(data);
            Span<byte> hash = stackalloc byte[32];
            long bytes = 0;
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds) { for (int i = 0; i < 16; i++) SHA256.HashData(data, hash); bytes += data.Length * 16L; }
            results[t] = bytes / sw.Elapsed.TotalSeconds / 1048576.0;
        }) { IsBackground = true, Priority = ThreadPriority.Normal }).ToList();
        ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
        return results.Sum();
    }

    private static unsafe (double bw, double lat) MemoryTest()
    {
        const int size = 256 * 1024 * 1024;
        var src = (byte*)NativeMemory.AlignedAlloc(size, 64); var dst = (byte*)NativeMemory.AlignedAlloc(size, 64);
        try
        {
            new Span<byte>(src, size).Fill(1); new Span<byte>(dst, size).Clear();
            var best = double.MaxValue;
            for (int r = 0; r < 4; r++)
            {
                var sw = Stopwatch.StartNew();
                Buffer.MemoryCopy(src, dst, size, size);
                best = Math.Min(best, sw.Elapsed.TotalSeconds);
            }
            var bw = 2.0 * size / best / 1e9; // Lesen + Schreiben
            // Latenz: Zeigerverfolgung durch 64 MB in zufaelliger Reihenfolge (Cache-Misses)
            const int n = 64 * 1024 * 1024 / 64;
            var idx = Enumerable.Range(0, n).ToArray();
            var rnd = new Random(42);
            for (int i = n - 1; i > 0; i--) { var j = rnd.Next(i + 1); (idx[i], idx[j]) = (idx[j], idx[i]); }
            var next = (long*)src;
            for (int i = 0; i < n; i++) next[(long)idx[i] * 8] = (long)idx[(i + 1) % n] * 8;
            long p = 0; const int hops = 4_000_000;
            var sw2 = Stopwatch.StartNew();
            for (int i = 0; i < hops; i++) p = next[p];
            var lat = sw2.Elapsed.TotalMilliseconds * 1e6 / hops;
            GC.KeepAlive(p);
            return (bw, lat);
        }
        finally { NativeMemory.AlignedFree(src); NativeMemory.AlignedFree(dst); }
    }

    private static unsafe (double read, double write, double iops) DiskTest()
    {
        const long size = 256L * 1024 * 1024; const int block = 1024 * 1024;
        var path = Path.Combine(Path.GetTempPath(), $"zero-bench-{Guid.NewGuid():N}.tmp");
        var buf = (byte*)NativeMemory.AlignedAlloc(block, 4096);
        try
        {
            new Span<byte>(buf, block).Fill(0x5A);
            const FileOptions noBuffer = (FileOptions)0x20000000; // FILE_FLAG_NO_BUFFERING
            double write, read;
            using (var h = File.OpenHandle(path, FileMode.Create, FileAccess.Write, FileShare.None, FileOptions.WriteThrough | noBuffer, size))
            {
                var sw = Stopwatch.StartNew();
                for (long off = 0; off < size; off += block) RandomAccess.Write(h, new ReadOnlySpan<byte>(buf, block), off);
                write = size / sw.Elapsed.TotalSeconds / 1048576.0;
            }
            using (var h = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.None, noBuffer))
            {
                var sw = Stopwatch.StartNew();
                for (long off = 0; off < size; off += block) RandomAccess.Read(h, new Span<byte>(buf, block), off);
                read = size / sw.Elapsed.TotalSeconds / 1048576.0;
                var rnd = new Random(7); int ops = 0;
                sw.Restart();
                while (sw.Elapsed.TotalSeconds < 2)
                {
                    var off = (long)rnd.Next((int)(size / 4096)) * 4096;
                    RandomAccess.Read(h, new Span<byte>(buf, 4096), off); ops++;
                }
                return (read, write, ops / sw.Elapsed.TotalSeconds);
            }
        }
        finally { NativeMemory.AlignedFree(buf); try { File.Delete(path); } catch { } }
    }

    private static double TimerLatency()
    {
        Win32.timeBeginPeriod(1);
        try
        {
            var over = new List<double>();
            var sw = new Stopwatch();
            for (int i = 0; i < 400; i++) { sw.Restart(); Thread.Sleep(1); over.Add(Math.Max(0, sw.Elapsed.TotalMilliseconds * 1000 - 1000)); }
            return Median(over);
        }
        finally { Win32.timeEndPeriod(1); }
    }

    private static double ProcessStart()
    {
        var times = new List<double>();
        for (int i = 0; i < 7; i++)
        {
            var sw = Stopwatch.StartNew();
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Shell.System32, "cmd.exe"), "/c exit") { CreateNoWindow = true, UseShellExecute = false })!;
            p.WaitForExit();
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        return times[times.Count / 2];
    }

    private static (double? value, string? reason) BootTime()
    {
        try
        {
            var q = new System.Diagnostics.Eventing.Reader.EventLogQuery("Microsoft-Windows-Diagnostics-Performance/Operational",
                System.Diagnostics.Eventing.Reader.PathType.LogName, "*[System[(EventID=100)]]") { ReverseDirection = true };
            using var r = new System.Diagnostics.Eventing.Reader.EventLogReader(q);
            using var e = r.ReadEvent();
            if (e == null) return (null, "kein Start-Ereignis vorhanden");
            var xml = System.Xml.Linq.XDocument.Parse(e.ToXml());
            var bt = xml.Descendants().FirstOrDefault(x => x.Name.LocalName == "Data" && (string?)x.Attribute("Name") == "BootTime")?.Value;
            return double.TryParse(bt, out var ms) ? (ms / 1000.0, null) : (null, "Wert nicht lesbar");
        }
        catch (UnauthorizedAccessException) { return (null, "Administratorrechte nötig"); }
        catch (Exception ex) { return (null, ex.Message); }
    }

    public sealed record Comparison(BenchMetric Metric, double? Before, double? After, double? DeltaPct, string Verdict);

    /// <summary>
    /// Vergleich mit Messtoleranz. Die Toleranz ist je Messart festgelegt und wird zusaetzlich durch die tatsaechlich gemessene
    /// Streuung der Durchlaeufe erweitert. Lastwerte werden absolut bewertet (Prozentpunkte), weil kleine Grundlasten
    /// sonst riesige, aber bedeutungslose Prozentspruenge ergeben (z. B. 8 % → 11 % = "+38 %").
    /// </summary>
    public static List<Comparison> Compare(BenchRun before, BenchRun after)
    {
        var list = new List<Comparison>();
        foreach (var b in before.Metrics)
        {
            var a = after.Metrics.FirstOrDefault(x => x.Key == b.Key);
            if (a == null) continue;
            if (b.Value == null || a.Value == null) { list.Add(new(b, b.Value, a.Value, null, "na")); continue; }
            double? delta = b.Value == 0 ? null : (a.Value - b.Value) / Math.Abs(b.Value.Value) * 100;
            double tol = b.Group switch { "net" => 15, "sys" => 10, "disk" => 6, "gpu" => 4, "cpu" => 5, _ => 4 };
            tol = Math.Max(tol, Math.Max(b.Noise, a.Noise) * 1.5);
            string verdict = delta == null || Math.Abs(delta.Value) < tol ? "tolerance"
                : (delta > 0) == b.HigherIsBetter ? "better" : "worse";
            var diff = Math.Abs(a.Value.Value - b.Value.Value);
            if (b.Key is "idle.cpu" or "idle.gpu" && diff < 4) verdict = "tolerance";
            if (b.Key == "idle.ram" && diff < 3) verdict = "tolerance";
            if (b.Key == "idle.procs" && diff < 4) verdict = "tolerance";
            if (b.Group == "sys" && b.Unit == "µs" && diff < 60) verdict = "tolerance";
            if (b.Group == "net" && b.Unit == "ms" && diff < 2) verdict = "tolerance";
            list.Add(new(b, b.Value, a.Value, delta, verdict));
        }
        return list;
    }

    public static List<string> ConditionWarnings(BenchRun before, BenchRun after)
    {
        var w = new List<string>();
        if (before.Conditions.OnAc != after.Conditions.OnAc) w.Add(Loc.T("Bench.Warn.Power"));
        if (before.Conditions.Duration != after.Conditions.Duration) w.Add(Loc.T("Bench.Warn.Duration"));
        if (before.Conditions.GpuDriver != after.Conditions.GpuDriver) w.Add(Loc.T("Bench.Warn.Driver"));
        if (Math.Abs(before.Conditions.IdleCpu - after.Conditions.IdleCpu) > 10) w.Add(Loc.T("Bench.Warn.Load"));
        if (before.Conditions.Windows != after.Conditions.Windows) w.Add(Loc.T("Bench.Warn.Windows"));
        if (after.Conditions.RestartPending > 0) w.Add(Loc.F("Bench.Warn.Restart", after.Conditions.RestartPending));
        if (before.Conditions.Version < 2) w.Add(Loc.T("Bench.Warn.OldVersion"));
        return w;
    }
}
