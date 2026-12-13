using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZeroOptimize.Games;
using ZeroOptimize.Overlay;
using ZeroOptimize.UI.Controls;
using ZeroOptimize.Analysis;
using ZeroOptimize.Benchmark;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;

namespace ZeroOptimize.Views.Pages;

public sealed record KV(string Key, string Value);
public sealed record StatRow(string Key, string Value, Brush Brush, Geometry? Icon = null);
public sealed record DriveRow(string Title, string Free, double UsedPct, Brush BarBrush);
public sealed record TopProc(string Name, string Cpu, string Ram, string Status, Brush StatusBrush, ImageSource? Icon = null)
{
    public string Initial => string.IsNullOrEmpty(Name) ? "?" : char.ToUpperInvariant(Name[0]).ToString();
    public string FileName => Name + ".exe";
    public bool HasIcon => Icon != null;
}

/// <summary>Echte Programmsymbole laufender Prozesse (zwischengespeichert, ohne Adminrechte ueber PROCESS_QUERY_LIMITED_INFORMATION).</summary>
public static class ProcIcons
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr h, int flags, System.Text.StringBuilder sb, ref int size);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

    public static ImageSource? Get(int pid, string name)
    {
        lock (Cache) return GetCore(pid, name);
    }

    private static ImageSource? GetCore(int pid, string name)
    {
        if (Cache.TryGetValue(name, out var cached)) return cached;
        ImageSource? src = null;
        var h = IntPtr.Zero;
        try
        {
            h = OpenProcess(0x1000, false, pid);
            if (h != IntPtr.Zero)
            {
                var sb = new System.Text.StringBuilder(1024); var n = sb.Capacity;
                if (QueryFullProcessImageName(h, 0, sb, ref n) && File.Exists(sb.ToString()))
                {
                    using var ico = System.Drawing.Icon.ExtractAssociatedIcon(sb.ToString());
                    if (ico != null)
                    {
                        var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        bs.Freeze(); src = bs;
                    }
                }
            }
        }
        catch { src = null; }
        finally { if (h != IntPtr.Zero) CloseHandle(h); }
        Cache[name] = src;
        return src;
    }
}

public sealed class GameTileVM
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Initial => string.Concat(Name.Split(' ', ':', '-').Where(p => p.Length > 0 && char.IsLetterOrDigit(p[0])).Take(2).Select(p => char.ToUpperInvariant(p[0])));
    public ImageSource? Cover { get; init; }
    public bool HasCover => Cover != null;
    public bool Boosted { get; init; }
}
public sealed record FindingRow(string Area, string Text, Brush Brush);

public sealed class ProcRow
{
    public int Pid { get; init; }
    public string Name { get; init; } = "";
    public string Title { get; init; } = "";
    public string Cpu { get; init; } = "";
    public double CpuVal { get; init; }
    public string Ram { get; init; } = "";
    public long RamVal { get; init; }
    public string Gpu { get; init; } = "";
    public double GpuVal { get; init; }
    public string Status { get; init; } = "";
    public Brush StatusFg { get; init; } = Brushes.Gray;
    public Brush StatusBg { get; init; } = Brushes.Transparent;
    public Brush CpuBrush { get; init; } = Brushes.Gray;
    public bool Protected { get; init; }
}

public sealed class BenchRow
{
    public string Key { get; init; } = "";
    public string ShortName { get; init; } = "";
    public string Name { get; init; } = "";
    public string Before { get; init; } = "";
    public string After { get; init; } = "";
    public string Delta { get; init; } = "";
    public string Verdict { get; init; } = "";
    public Brush VerdictBrush { get; init; } = Brushes.Gray;
    public Brush VerdictBg { get; init; } = Brushes.Transparent;
    public double BarBefore { get; init; }
    public double BarAfter { get; init; }
    public double BarBeforeS => BarBefore * 0.52;
    public double BarAfterS => BarAfter * 0.52;
    public string Note { get; init; } = "";
}

public partial class InfoPage : PageBase, INavigable
{
    public override bool ShowHeader => false;
    private bool _tabOverview = true, _tabProcesses, _tabBenchmark, _tabAnalysis;
    public bool TabOverview { get => _tabOverview; set { if (Set(ref _tabOverview, value) && value) Switch(); } }
    public bool TabProcesses { get => _tabProcesses; set { if (Set(ref _tabProcesses, value) && value) Switch(); } }
    public bool TabBenchmark { get => _tabBenchmark; set { if (Set(ref _tabBenchmark, value) && value) Switch(); } }
    public bool TabAnalysis { get => _tabAnalysis; set { if (Set(ref _tabAnalysis, value) && value) Switch(); } }

    // Live-Werte
    public double CpuPct { get; private set; }
    public double GpuPct { get; private set; }
    public double RamPct { get; private set; }
    public double VramPct { get; private set; }
    public string CpuText { get; private set; } = "—";
    public string GpuText { get; private set; } = "—";
    public string RamText { get; private set; } = "—";
    public string VramText { get; private set; } = "—";
    public string CpuModel { get; private set; } = "…";
    public string CpuClock { get; private set; } = "";
    public string CpuTemp { get; private set; } = "";
    public string GpuModel { get; private set; } = "…";
    public string GpuClock { get; private set; } = "";
    public string GpuTemp { get; private set; } = "";
    public string GpuPower { get; private set; } = "";
    public string GpuSource { get; private set; } = "";
    public string RamModel { get; private set; } = "…";
    public string RamUsed { get; private set; } = "";
    public string RamSpeed { get; private set; } = "";
    public string VramUsed { get; private set; } = "—";
    public string NetDown { get; private set; } = "—";
    public string NetUp { get; private set; } = "—";
    public string NetActivity { get; private set; } = "";
    public double[] CpuHistory { get; private set; } = Array.Empty<double>();
    public double[] GpuHistory { get; private set; } = Array.Empty<double>();
    public double[] DownHistory { get; private set; } = Array.Empty<double>();
    public double[] UpHistory { get; private set; } = Array.Empty<double>();
    public List<KV> InfoRows { get; private set; } = new();
    public List<DriveRow> Drives { get; private set; } = new();
    public List<StatRow> TweakStats { get; private set; } = new();
    public List<TopProc> TopProcesses { get; private set; } = new();
    public string ProcessCount { get; private set; } = "—";

    // Dashboard (Kurzwerte)
    public string CpuTempShort { get; private set; } = "—";
    public string RamSpeedShort { get; private set; } = "—";
    public string CpuClockShort { get; private set; } = "—";
    public string GpuTempShort { get; private set; } = "—";
    public string OsName { get; private set; } = "";
    public string OsVersionText { get; private set; } = "";
    public string BoardText { get; private set; } = "";
    public string BiosText { get; private set; } = "";
    public List<string> DriveShort { get; private set; } = new();
    public double OptimizedPct { get; private set; }
    public string OptimizedText { get; private set; } = "—";
    public string OverlayToolText => Loc.T(OverlayService.Instance.IsVisible ? "Info.QuickOverlayStop" : "Info.QuickOverlayStart");
    public List<BenchRow> BenchSummary { get; private set; } = new();
    public bool HasBench { get; private set; }
    public List<GameTileVM> GamePreview { get; private set; } = new();
    public string GameCountText { get; private set; } = "";
    public string GameMoreText { get; private set; } = "";

    // Intelligente Analyse (Zusammenfassung)
    private int _anaMode; // 0 = keine Analyse, 1 = optimal, 2 = Potenzial
    public string ScoreText { get; private set; } = "—";
    public double AnaRing { get; private set; }
    public Brush AnaBrush { get; private set; } = Brushes.MediumPurple;
    public Geometry AnaIcon { get; private set; } = Icons.Brain;
    public Geometry AnaButtonIcon { get; private set; } = Icons.Spark;
    public string AnaTitle { get; private set; } = "";
    public string AnaText { get; private set; } = "";
    public string AnaButton { get; private set; } = "";

    // Prozesse
    private List<ProcRow> _allProcs = new();
    public ObservableCollection<ProcRow> Processes { get; } = new();
    private string _procFilter = "";
    public string ProcessFilter { get => _procFilter; set { if (Set(ref _procFilter, value)) ApplyProcFilter(); } }
    public string ProcessCountText { get; private set; } = "";
    private ProcRow? _selProc;
    public ProcRow? SelectedProcess { get => _selProc; set => Set(ref _selProc, value); }
    private string _sort = "cpu";
    public bool SortCpu { get => _sort == "cpu"; set { if (value) { _sort = "cpu"; ApplyProcFilter(); } } }
    public bool SortRam { get => _sort == "ram"; set { if (value) { _sort = "ram"; ApplyProcFilter(); } } }
    public bool SortGpu { get => _sort == "gpu"; set { if (value) { _sort = "gpu"; ApplyProcFilter(); } } }
    public bool SortName { get => _sort == "name"; set { if (value) { _sort = "name"; ApplyProcFilter(); } } }

    // Benchmark
    private bool _benchRunning;
    public bool BenchRunning { get => _benchRunning; set { Set(ref _benchRunning, value); Raise(nameof(BenchIdle)); } }
    public bool BenchIdle => !_benchRunning;
    public string BenchStep { get; private set; } = "";
    public double BenchProgress { get; private set; }
    public string BeforeInfo { get; private set; } = "—";
    public string AfterInfo { get; private set; } = "—";
    public string BeforeCond { get; private set; } = "";
    public string AfterCond { get; private set; } = "";
    public List<BenchRow> BenchRows { get; private set; } = new();
    public List<string> BenchWarnings { get; private set; } = new();
    private CancellationTokenSource? _benchCts;

    // Analyse
    private bool _anaRunning;
    public bool AnalysisRunning { get => _anaRunning; set { Set(ref _anaRunning, value); Raise(nameof(AnalysisIdle)); } }
    public bool AnalysisIdle => !_anaRunning;
    public string AnalysisStep { get; private set; } = "";
    public double AnalysisProgress { get; private set; }
    public bool HasReport => AnalysisEngine.Last != null;
    public double HealthScore { get; private set; }
    public string ReportMeta { get; private set; } = "";
    public List<FindingRow> Findings { get; private set; } = new();
    public ObservableCollection<TweakItemVM> RecItems { get; } = new();
    public string RecHeader { get; private set; } = "";
    private bool _showOptional;
    public bool ShowOptional { get => _showOptional; set { if (Set(ref _showOptional, value)) BuildReport(); } }

    private DateTime _lastProcSample;
    private bool _shown;

    public InfoPage()
    {
        InitializeComponent();
        AnalysisEngine.Completed += () => Ui(() => { BuildReport(); UpdateAnaSummary(); });
        TweakEngine.Instance.Changed += () => Ui(() => { UpdateTweakStats(); RefreshRecStatuses(); UpdateAnaSummary(); UpdateGames(); });
        SystemContext.Updated += () => Ui(() => { UpdateStatic(); UpdateGames(); });
        OverlayService.Instance.VisibilityChanged += () => Ui(() => Raise(nameof(OverlayToolText)));
        LoadBench();
        if (AnalysisEngine.Last != null) BuildReport();
        UpdateAnaSummary();
    }

    public override void OnShown()
    {
        _shown = true;
        LiveMonitor.Instance.Updated += OnLive;
        LiveMonitor.Instance.Subscribe(this, perProcessGpu: true);
        UpdateStatic();
        UpdateTweakStats();
        UpdateAnaSummary();
        UpdateGames();
    }

    public override void OnHidden()
    {
        _shown = false;
        LiveMonitor.Instance.Updated -= OnLive;
        LiveMonitor.Instance.Unsubscribe(this, perProcessGpu: true);
    }

    public void NavigateTo(object arg)
    {
        switch (arg as string)
        {
            case "analysis": TabAnalysis = true; break;
            case "benchmark": TabBenchmark = true; break;
            case "processes": TabProcesses = true; break;
        }
    }

    private void Switch()
    {
        if (_tabOverview) { _tabProcesses = _tabBenchmark = _tabAnalysis = false; }
        else if (_tabProcesses) { _tabOverview = _tabBenchmark = _tabAnalysis = false; _ = SampleProcesses(); }
        else if (_tabBenchmark) { _tabOverview = _tabProcesses = _tabAnalysis = false; }
        else if (_tabAnalysis) { _tabOverview = _tabProcesses = _tabBenchmark = false; }
        Raise(nameof(TabOverview)); Raise(nameof(TabProcesses)); Raise(nameof(TabBenchmark)); Raise(nameof(TabAnalysis));
    }

    private void UpdateStatic()
    {
        var h = HardwareInfo.Cached;
        if (h == null) { _ = HardwareInfo.GetAsync().ContinueWith(_ => Ui(UpdateStatic)); return; }
        CpuModel = h.CpuName;
        var g = h.PrimaryGpu;
        GpuModel = g?.Name ?? Loc.T("Common.NA");
        RamModel = $"{Fmt.Bytes(h.RamTotal)} {h.RamType}";
        RamSpeed = h.RamSpeed > 0 ? $"{h.RamSpeed} MT/s · {h.RamModules.Count} {Loc.T("Info.Modules")}" : Loc.T("Info.SpeedNA");
        var ad = h.Adapters.Where(a => a.IsUp && !a.IsVirtual).Select(a => $"{a.Description} ({a.TypeName}{(a.SpeedMbps > 0 ? $", {a.SpeedMbps} Mbit/s" : "")})").ToList();
        InfoRows = new List<KV>
        {
            new(Loc.T("Info.Row.Cpu"), $"{h.CpuName}"),
            new(Loc.T("Info.Row.Cores"), $"{h.Cores} / {h.Threads} · {Fmt.Mhz(h.CpuBaseMhz)}"),
            new(Loc.T("Info.Row.Gpu"), string.Join("\n", h.Gpus.Select(x => $"{x.Name} ({Fmt.Bytes(x.VramBytes)})"))),
            new(Loc.T("Info.Row.Driver"), g == null ? "—" : $"{g.DriverVersion}{(g.DriverDate.HasValue ? " · " + g.DriverDate.Value.ToString("d", Loc.Instance.Culture) : "")}"),
            new(Loc.T("Info.Row.Ram"), $"{Fmt.Bytes(h.RamTotal)} {h.RamType} · {(h.RamSpeed > 0 ? h.RamSpeed + " MT/s" : Loc.T("Info.SpeedNA"))}"),
            new(Loc.T("Info.Row.Windows"), $"{h.OsName} {h.OsVersion} (Build {h.OsBuild}.{h.OsUbr})"),
            new(Loc.T("Info.Row.Board"), string.IsNullOrEmpty(h.Board) ? "—" : h.Board),
            new(Loc.T("Info.Row.Bios"), $"{h.Bios} {h.BiosDate}".Trim()),
            new(Loc.T("Info.Row.Display"), string.Join("\n", h.Displays.Select(d => $"{d.Width}x{d.Height} @ {d.CurrentHz} Hz{(d.MaxHz > d.CurrentHz ? $" (max {d.MaxHz})" : "")}"))),
            new(Loc.T("Info.Row.Network"), ad.Count == 0 ? "—" : string.Join("\n", ad)),
        };
        RamSpeedShort = h.RamSpeed > 0 ? $"{h.RamSpeed} MT/s" : Loc.T("Info.SpeedNA");
        Raise(nameof(RamSpeedShort));
        OsName = h.OsName;
        OsVersionText = $"{h.OsVersion} (Build {h.OsBuild}.{h.OsUbr})";
        BoardText = string.IsNullOrEmpty(h.Board) ? "—" : h.Board.Replace("Micro-Star International Co., Ltd.", "MSI").Replace("ASUSTeK COMPUTER INC.", "ASUS").Replace("Gigabyte Technology Co., Ltd.", "Gigabyte");
        BiosText = string.IsNullOrWhiteSpace(h.Bios) ? "" : $"BIOS {h.Bios.Replace("American Megatrends International, LLC.", "AMI").Replace("American Megatrends Inc.", "AMI")} {h.BiosDate}".Trim();
        DriveShort = h.Drives.Select(d => Loc.F("Info.FreeShort", d.Letter, Fmt.Bytes(d.Free), (100 - d.UsedPct).ToString("0"))).ToList();
        Raise(nameof(OsName)); Raise(nameof(OsVersionText)); Raise(nameof(BoardText)); Raise(nameof(BiosText)); Raise(nameof(DriveShort));
        Drives = h.Drives.Select(d => new DriveRow($"{d.Letter} {d.Label} · {d.MediaName} · {d.FileSystem}", Loc.F("Info.FreeOf", Fmt.Bytes(d.Free), Fmt.Bytes(d.Total)),
            d.UsedPct, UiRes.Brush(d.UsedPct > 90 ? "Brush.Danger" : d.UsedPct > 80 ? "Brush.Warning" : "Brush.AccentGradientH"))).ToList();
        Raise(nameof(CpuModel)); Raise(nameof(GpuModel)); Raise(nameof(RamModel)); Raise(nameof(RamSpeed)); Raise(nameof(InfoRows)); Raise(nameof(Drives));
    }

    private void UpdateTweakStats()
    {
        var c = TweakEngine.Instance.Counts(SystemContext.Current);
        TweakStats = new List<StatRow>
        {
            new(Loc.T("Stats.Available"), c.Available.ToString(), UiRes.Brush("Brush.Accent"), Icons.Sliders),
            new(Loc.T("Stats.Applied"), c.Applied.ToString(), UiRes.Brush("Brush.Success"), Icons.CheckCircle),
            new(Loc.T("Stats.Disabled"), c.Disabled.ToString(), UiRes.Brush("Brush.Text3"), Icons.X),
            new(Loc.T("Stats.Failed"), c.Failed.ToString(), UiRes.Brush("Brush.Danger"), Icons.Warning),
            new(Loc.T("Stats.Reverted"), c.Reverted.ToString(), UiRes.Brush("Brush.Warning"), Icons.Undo),
        };
        // Optimierungsgrad: Anteil der fuer dieses System passenden Einstellungen, die bereits optimal sind (gemessen am aktuellen Zustand)
        int optimal = 0, relevant = 0;
        foreach (var d in TweakEngine.Instance.Definitions)
        {
            var st = TweakEngine.Instance.CachedStatus(d.Id);
            if (st == null || st.Status is TweakStatus.NotApplicable or TweakStatus.Unknown) continue;
            if (st.Rec.Level != RecLevel.Recommended && st.Status != TweakStatus.Applied) continue;
            relevant++;
            if (st.Status is TweakStatus.Applied or TweakStatus.AlreadyOptimal) optimal++;
        }
        OptimizedPct = relevant == 0 ? 0 : 100.0 * optimal / relevant;
        OptimizedText = relevant == 0 ? "—" : $"{OptimizedPct:0} %";
        Raise(nameof(TweakStats)); Raise(nameof(OptimizedPct)); Raise(nameof(OptimizedText));
    }

    private void OnLive(LiveSnapshot s)
    {
        var lm = LiveMonitor.Instance;
        var cpuH = lm.CpuHistory; var gpuH = lm.GpuHistory; var dH = lm.DownHistory; var uH = lm.UpHistory;
        var sampleProcs = (DateTime.Now - _lastProcSample).TotalSeconds >= 2;
        Ui(() =>
        {
            if (!_shown) return;
            CpuPct = double.IsNaN(s.CpuUsage) ? 0 : s.CpuUsage; CpuText = Fmt.Pct(s.CpuUsage);
            CpuClock = Loc.T("Info.Clock") + " " + Fmt.Mhz(s.CpuMhz);
            CpuTemp = s.CpuTemp.HasValue ? $"{Loc.T("Info.Temp")} {Fmt.Temp(s.CpuTemp)} ({s.CpuTempSource})" : $"{Loc.T("Info.Temp")} {Loc.T("Common.NA")}";
            GpuPct = double.IsNaN(s.Gpu.Usage) ? 0 : s.Gpu.Usage; GpuText = Fmt.Pct(s.Gpu.Usage);
            GpuClock = s.Gpu.CoreClockMhz.HasValue ? Loc.T("Info.Clock") + " " + Fmt.Mhz(s.Gpu.CoreClockMhz.Value) : Loc.T("Info.ClockNA");
            GpuTemp = $"{Loc.T("Info.Temp")} {Fmt.Temp(s.Gpu.Temperature)}";
            GpuPower = s.Gpu.PowerWatts.HasValue ? $"{Loc.T("Info.Power")} {s.Gpu.PowerWatts:0} W" : "";
            GpuSource = string.IsNullOrEmpty(s.Gpu.Source) ? "" : Loc.T("Info.Source") + " " + s.Gpu.Source;
            RamPct = s.RamPct; RamText = Fmt.Pct(s.RamPct);
            RamUsed = $"{Fmt.Bytes(s.RamUsedBytes)} / {Fmt.Bytes(s.RamTotalBytes)}";
            VramPct = double.IsNaN(s.VramPct) ? 0 : s.VramPct; VramText = Fmt.Pct(s.VramPct);
            VramUsed = double.IsNaN(s.Gpu.VramUsedBytes) ? Loc.T("Common.NA") : $"{Fmt.Bytes(s.Gpu.VramUsedBytes)} / {(double.IsNaN(s.Gpu.VramTotalBytes) ? "?" : Fmt.Bytes(s.Gpu.VramTotalBytes))}";
            CpuTempShort = s.CpuTemp.HasValue ? Fmt.Temp(s.CpuTemp) : Loc.T("Common.NA");
            CpuClockShort = s.CpuMhz > 0 ? Fmt.Mhz(s.CpuMhz) : "—";
            GpuTempShort = Fmt.Temp(s.Gpu.Temperature);
            Raise(nameof(CpuTempShort)); Raise(nameof(CpuClockShort)); Raise(nameof(GpuTempShort));
            NetDown = Fmt.Rate(s.NetDownBps); NetUp = Fmt.Rate(s.NetUpBps);
            NetActivity = s.NetDownBps + s.NetUpBps > 125_000 ? Loc.T("Info.NetActive") : Loc.T("Info.NetIdle");
            CpuHistory = cpuH; GpuHistory = gpuH; DownHistory = dH; UpHistory = uH;
            foreach (var n in new[] { nameof(CpuPct), nameof(CpuText), nameof(CpuClock), nameof(CpuTemp), nameof(GpuPct), nameof(GpuText), nameof(GpuClock), nameof(GpuTemp),
                         nameof(GpuPower), nameof(GpuSource), nameof(RamPct), nameof(RamText), nameof(RamUsed), nameof(VramPct), nameof(VramText), nameof(VramUsed),
                         nameof(NetDown), nameof(NetUp), nameof(NetActivity), nameof(CpuHistory), nameof(GpuHistory), nameof(DownHistory), nameof(UpHistory) })
                Raise(n);
        });
        if (sampleProcs) { _lastProcSample = DateTime.Now; Ui(() => { if (_shown) _ = SampleProcesses(); }); }
    }

    private async Task SampleProcesses()
    {
        var list = await Task.Run(ProcessMonitor.Sample);
        var ok = UiRes.Brush("Brush.Text2"); var hot = UiRes.Brush("Brush.Warning");
        _allProcs = list.Select(p => new ProcRow
        {
            Pid = p.Pid, Name = p.Name, Title = p.WindowTitle, CpuVal = double.IsNaN(p.CpuPct) ? -1 : p.CpuPct, Cpu = double.IsNaN(p.CpuPct) ? "—" : $"{p.CpuPct:0.0} %",
            RamVal = p.RamBytes, Ram = Fmt.Bytes(p.RamBytes), GpuVal = double.IsNaN(p.GpuPct) ? -1 : p.GpuPct, Gpu = double.IsNaN(p.GpuPct) ? "—" : $"{p.GpuPct:0} %",
            Status = Loc.T("Proc." + p.Status), Protected = p.Protected, CpuBrush = p.CpuPct > 20 ? hot : ok,
            StatusFg = UiRes.Brush(p.Status switch { ProcStatus.App => "Brush.Accent", ProcStatus.NotResponding => "Brush.Danger", ProcStatus.System => "Brush.Text3", _ => "Brush.Text2" }),
            StatusBg = UiRes.Brush(p.Status switch { ProcStatus.App => "Brush.AccentFaint", ProcStatus.NotResponding => "Brush.DangerSoft", _ => "Brush.Panel" }),
        }).ToList();
        ProcessCount = list.Count.ToString();
        TopProcesses = _allProcs.Where(p => p.CpuVal >= 0 && !p.Protected).OrderByDescending(p => p.CpuVal).ThenByDescending(p => p.RamVal).Take(5)
            .Select(p => new TopProc(p.Name, p.Cpu, p.Ram, p.Status, p.StatusFg == UiRes.Brush("Brush.Danger") ? p.StatusFg : UiRes.Brush("Brush.Success"), ProcIcons.Get(p.Pid, p.Name))).ToList();
        Raise(nameof(ProcessCount)); Raise(nameof(TopProcesses));
        if (_tabProcesses) ApplyProcFilter();
    }

    private void ApplyProcFilter()
    {
        IEnumerable<ProcRow> q = _allProcs;
        if (!string.IsNullOrWhiteSpace(_procFilter)) q = q.Where(p => p.Name.Contains(_procFilter, StringComparison.OrdinalIgnoreCase) || p.Title.Contains(_procFilter, StringComparison.OrdinalIgnoreCase) || p.Pid.ToString() == _procFilter);
        q = _sort switch { "ram" => q.OrderByDescending(p => p.RamVal), "gpu" => q.OrderByDescending(p => p.GpuVal), "name" => q.OrderBy(p => p.Name), _ => q.OrderByDescending(p => p.CpuVal) };
        var sel = _selProc?.Pid;
        Processes.Clear();
        foreach (var p in q) Processes.Add(p);
        if (sel.HasValue) SelectedProcess = Processes.FirstOrDefault(p => p.Pid == sel);
        ProcessCountText = Loc.F("Info.ProcCount", Processes.Count, _allProcs.Count);
        Raise(nameof(ProcessCountText)); Raise(nameof(SortCpu)); Raise(nameof(SortRam)); Raise(nameof(SortGpu)); Raise(nameof(SortName));
    }

    private void ShowProcesses_Click(object sender, RoutedEventArgs e) => TabProcesses = true;
    private void OpenTweaks_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("tweak");

    private void EndProcess_Click(object sender, RoutedEventArgs e)
    {
        var p = SelectedProcess;
        if (p == null) { Notifier.Show(Loc.T("Info.SelectProcess")); return; }
        if (p.Protected) { ZeroDialog.Info(Loc.T("Info.EndProcess"), Loc.T("Proc.Protected")); return; }
        if (!ZeroDialog.Confirm(Loc.T("Info.EndProcess"), Loc.F("Info.EndConfirm", p.Name, p.Pid), danger: true).Ok) return;
        var r = ProcessMonitor.Terminate(p.Pid);
        if (r.ok) { Notifier.Success(Loc.F("Info.Ended", p.Name)); _ = SampleProcesses(); }
        else Notifier.Error(r.message);
    }

    // ------------------------------------------------ Benchmark
    private void LoadBench()
    {
        var st = BenchmarkRunner.Load();
        string Info(BenchRun? r) => r == null ? Loc.T("Bench.NotRun") : Fmt.Date(r.Time);
        string Cond(BenchRun? r) => r == null ? "" : Loc.F("Bench.Cond", r.Conditions.PowerPlan, r.Conditions.OnAc ? Loc.T("Bench.AC") : Loc.T("Bench.Battery"),
            r.Conditions.IdleCpu.ToString("0"), r.Conditions.AppliedTweaks);
        BeforeInfo = Info(st.Before); AfterInfo = Info(st.After); BeforeCond = Cond(st.Before); AfterCond = Cond(st.After);
        var rows = new List<BenchRow>();
        var warnings = new List<string>();
        var baseRun = st.Before ?? st.After;
        if (baseRun != null)
        {
            var other = st.Before != null && st.After != null ? st.After : null;
            var cmp = other != null ? BenchmarkRunner.Compare(st.Before!, st.After!) : baseRun.Metrics.Select(m => new BenchmarkRunner.Comparison(m, st.Before != null ? m.Value : null, st.Before == null ? m.Value : null, null, "single")).ToList();
            if (other != null) warnings = BenchmarkRunner.ConditionWarnings(st.Before!, st.After!);
            foreach (var c in cmp)
            {
                var max = Math.Max(c.Before ?? 0, c.After ?? 0);
                string F(double? v) => v.HasValue ? $"{v.Value.ToString(v.Value >= 100 ? "0" : "0.0#", Loc.Instance.Culture)} {c.Metric.Unit}" : "n/v";
                var (verdict, brushKey) = c.Verdict switch
                {
                    "better" => (Loc.T("Bench.Better"), "Brush.Success"), "worse" => (Loc.T("Bench.Worse"), "Brush.Danger"),
                    "tolerance" => (Loc.T("Bench.Tolerance"), "Brush.Text2"), "na" => (Loc.T("Bench.NA"), "Brush.Text3"), _ => (Loc.T("Bench.Measured"), "Brush.Info"),
                };
                rows.Add(new BenchRow
                {
                    Key = c.Metric.Key, ShortName = Loc.T("BenchShort." + c.Metric.Key) is var sn && !sn.StartsWith("BenchShort.") ? sn : c.Metric.Name,
                    Name = c.Metric.Name, Before = F(c.Before), After = F(c.After),
                    Delta = c.Verdict == "tolerance" ? "≈ " + Loc.T("Bench.Same") : c.DeltaPct.HasValue ? $"{(c.DeltaPct > 0 ? "+" : "")}{c.DeltaPct:0.0} %" : "—",
                    Verdict = verdict, VerdictBrush = UiRes.Brush(brushKey), VerdictBg = UiRes.Brush(brushKey == "Brush.Text2" || brushKey == "Brush.Text3" ? "Brush.Panel" : brushKey + "Soft"),
                    BarBefore = max > 0 && c.Before.HasValue ? 260 * c.Before.Value / max : 0, BarAfter = max > 0 && c.After.HasValue ? 260 * c.After.Value / max : 0,
                    Note = c.Metric.Unavailable ?? (st.After?.Metrics.FirstOrDefault(m => m.Key == c.Metric.Key)?.Unavailable ?? ""),
                });
            }
        }
        BenchRows = rows; BenchWarnings = warnings;
        // Dashboard: die spielrelevantesten Messwerte zuerst
        var prio = new[] { "sys.pacing", "cpu.mt", "gpu.fps", "idle.cpu", "ram.lat", "net.ping", "cpu.st", "idle.ram" };
        BenchSummary = rows.Where(r => r.Before != "n/v" || r.After != "n/v")
            .OrderBy(r => Array.IndexOf(prio, r.Key) is var i && i >= 0 ? i : 99).Take(4).ToList();
        HasBench = st.Before != null || st.After != null;
        Raise(nameof(BenchSummary)); Raise(nameof(HasBench));
        foreach (var n in new[] { nameof(BeforeInfo), nameof(AfterInfo), nameof(BeforeCond), nameof(AfterCond), nameof(BenchRows), nameof(BenchWarnings) }) Raise(n);
    }

    private async Task RunBench(BenchKind kind)
    {
        if (kind == BenchKind.After && BenchmarkRunner.Load().Before == null && !ZeroDialog.Confirm(Loc.T("Bench.Title"), Loc.T("Bench.NoBefore")).Ok) return;
        BenchRunning = true; _benchCts = new CancellationTokenSource();
        var prog = new Progress<(double pct, string step)>(p => { BenchProgress = p.pct; BenchStep = p.step; Raise(nameof(BenchProgress)); Raise(nameof(BenchStep)); });
        try
        {
            await BenchmarkRunner.RunAsync(kind, prog, _benchCts.Token);
            Notifier.Success(Loc.T("Bench.Done"));
        }
        catch (OperationCanceledException) { Notifier.Show(Loc.T("Bench.Cancelled")); }
        catch (Exception ex) { Log.Error("Benchmark fehlgeschlagen", ex); Notifier.Error(ex.Message); }
        finally { BenchRunning = false; LoadBench(); }
    }

    private void BenchBefore_Click(object sender, RoutedEventArgs e) => _ = RunBench(BenchKind.Before);
    private void BenchAfter_Click(object sender, RoutedEventArgs e) => _ = RunBench(BenchKind.After);
    private void BenchCancel_Click(object sender, RoutedEventArgs e) => _benchCts?.Cancel();

    // ------------------------------------------------ Analyse
    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        AnalysisRunning = true;
        var prog = new Progress<(double, string)>(p => { AnalysisProgress = p.Item1; AnalysisStep = p.Item2; Raise(nameof(AnalysisProgress)); Raise(nameof(AnalysisStep)); });
        try { await AnalysisEngine.RunAsync(prog); }
        catch (Exception ex) { Log.Error("Analyse fehlgeschlagen", ex); Notifier.Error(ex.Message); }
        finally { AnalysisRunning = false; }
    }

    private void BuildReport()
    {
        var r = AnalysisEngine.Last;
        if (r == null) return;
        HealthScore = r.HealthScore;
        ReportMeta = Loc.F("Ana.Meta", Fmt.Date(r.Time), r.Duration.TotalSeconds.ToString("0"), r.AlreadyOptimal, r.Applied);
        Findings = r.Findings.Select(f => new FindingRow(Loc.T("Area." + f.Area), f.Text, UiRes.Severity(f.Severity))).ToList();
        RecItems.Clear();
        foreach (var i in r.Recommendations.Concat(_showOptional ? r.Optional : Enumerable.Empty<RecommendationItem>()))
            RecItems.Add(new TweakItemVM(i.Def, TweakEngine.Instance.CachedStatus(i.Def.Id) ?? i.Status));
        RecHeader = Loc.F("Ana.RecHeader", r.Recommendations.Count);
        foreach (var n in new[] { nameof(HasReport), nameof(HealthScore), nameof(ReportMeta), nameof(Findings), nameof(RecHeader) }) Raise(n);
    }

    private void RefreshRecStatuses()
    {
        foreach (var vm in RecItems)
            if (TweakEngine.Instance.CachedStatus(vm.Id) is { } st) vm.Status = st;
    }

    private async void ApplyAllRecommended_Click(object sender, RoutedEventArgs e)
    {
        var defs = RecItems.Where(v => v.IsRecommended && v.CanApply && !v.HighRiskLocked).Select(v => v.Def).ToList();
        if (defs.Count == 0) { Notifier.Show(Loc.T("Ana.NothingToApply")); return; }
        await TweakUi.ApplyManyAsync(defs);
    }

    // ------------------------------------------------ Dashboard: Intelligente Analyse
    private void UpdateAnaSummary()
    {
        var r = AnalysisEngine.Last;
        if (r == null)
        {
            _anaMode = 0; ScoreText = "—"; AnaRing = 0;
            AnaTitle = Loc.T("Ana.NoneTitle"); AnaText = Loc.T("Ana.NoneText"); AnaButton = Loc.T("Ana.Start");
            AnaBrush = UiRes.Brush("Brush.Accent"); AnaIcon = Icons.Brain; AnaButtonIcon = Icons.Spark;
        }
        else
        {
            var open = r.Recommendations.Count(i => TweakEngine.Instance.CachedStatus(i.Def.Id)?.Status is not (TweakStatus.Applied or TweakStatus.AlreadyOptimal or TweakStatus.NotApplicable));
            ScoreText = r.HealthScore.ToString();
            if (open > 0)
            {
                _anaMode = 2; AnaRing = r.HealthScore;
                AnaTitle = Loc.T("Ana.PotentialTitle"); AnaText = Loc.F("Ana.PotentialText", open); AnaButton = Loc.T("Ana.ApplyOptimizations");
                AnaBrush = UiRes.Brush("Brush.Accent"); AnaIcon = Icons.Bolt; AnaButtonIcon = Icons.Bolt;
            }
            else
            {
                _anaMode = 1; AnaRing = 100;
                AnaTitle = Loc.T("Ana.OptimalTitle"); AnaText = Loc.T("Ana.OptimalText"); AnaButton = Loc.T("Status.Reanalyze");
                AnaBrush = UiRes.Brush("Brush.Success"); AnaIcon = Icons.Check; AnaButtonIcon = Icons.Refresh;
            }
        }
        foreach (var n in new[] { nameof(ScoreText), nameof(AnaRing), nameof(AnaTitle), nameof(AnaText), nameof(AnaButton), nameof(AnaBrush), nameof(AnaIcon), nameof(AnaButtonIcon) }) Raise(n);
    }

    private void AnaAction_Click(object sender, RoutedEventArgs e)
    {
        if (_anaMode == 2) ApplyAllRecommended_Click(sender, e);
        else Analyze_Click(sender, e);
    }

    // ------------------------------------------------ Dashboard: Spiele
    private void UpdateGames()
    {
        var games = SystemContext.Current?.Games;
        if (games == null) return;
        var defs = TweakEngine.Instance.Definitions;
        bool Boosted(string key) => defs.Where(d => d.GameKey == key).Any(d => TweakEngine.Instance.CachedStatus(d.Id)?.Status == TweakStatus.Applied);
        ImageSource? Img(GameInfo g)
        {
            try
            {
                if (g.CoverPath == null || !File.Exists(g.CoverPath)) return null;
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 220; bi.UriSource = new Uri(g.CoverPath); bi.EndInit(); bi.Freeze();
                return bi;
            }
            catch { return null; }
        }
        // Bekannte Spiele (mit Profil) zuerst, dann solche mit Cover
        var pick = games.OrderByDescending(g => g.Known != null).ThenByDescending(g => g.CoverPath != null).ThenBy(g => g.Name).Take(5).ToList();
        if (GamePreview.Count != pick.Count || !GamePreview.Select(x => x.Key).SequenceEqual(pick.Select(g => g.Key)) || GamePreview.Any(x => x.Boosted != Boosted(x.Key)))
            GamePreview = pick.Select(g => new GameTileVM { Key = g.Key, Name = g.Name, Cover = Img(g), Boosted = Boosted(g.Key) }).ToList();
        GameCountText = Loc.F("Info.GamesDetected", games.Count);
        GameMoreText = games.Count > pick.Count ? Loc.F("Info.GamesMore", games.Count - pick.Count) : "";
        Raise(nameof(GamePreview)); Raise(nameof(GameCountText)); Raise(nameof(GameMoreText));
    }

    private void GameTile_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string key) MainWindow.Instance?.Navigate("games", key);
    }
    private void OpenGames_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("games");

    // ------------------------------------------------ Dashboard: Quick Tools
    private void QuickOverlay_Click(object sender, RoutedEventArgs e) { OverlayService.Instance.Toggle(); Raise(nameof(OverlayToolText)); }
    private void QuickGameMode_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("extras", "gamemode");
    private void QuickBenchmark_Click(object sender, RoutedEventArgs e) => TabBenchmark = true;
    private void QuickCleanup_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("tweak", "Windows");
    private void QuickBenchBefore_Click(object sender, RoutedEventArgs e) => _ = RunBench(BenchKind.Before);
    private void QuickBenchAfter_Click(object sender, RoutedEventArgs e) => _ = RunBench(BenchKind.After);

    protected override void OnLanguageChanged()
    {
        UpdateStatic(); UpdateTweakStats(); LoadBench(); BuildReport(); UpdateAnaSummary(); UpdateGames(); Raise(nameof(OverlayToolText));
        base.OnLanguageChanged();
    }
}
