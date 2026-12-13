using ZeroOptimize.Monitoring;
using ZeroOptimize.Network;
using ZeroOptimize.Tweaks;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Analysis;

public enum Area { Cpu, Ram, Gpu, Windows, Storage, Network, Gaming, Drivers, Tweaks }

public sealed record AreaFinding(Area Area, CheckSeverity Severity, LText Text);

public sealed class RecommendationItem
{
    public TweakDefinition Def { get; init; } = null!;
    public TweakStatusInfo Status { get; init; } = null!;
    /// <summary>PERFORMANCE POTENTIAL 0..100 (aus Wirkungsklasse, Systemkontext und Empfehlungsstaerke).</summary>
    public int Potential { get; init; }
    public int Score { get; init; }
}

public sealed class AnalysisReport
{
    public DateTime Time { get; init; } = DateTime.Now;
    public List<AreaFinding> Findings { get; init; } = new();
    public List<RecommendationItem> Recommendations { get; init; } = new();
    public List<RecommendationItem> Optional { get; init; } = new();
    public int HealthScore { get; init; }
    public int AlreadyOptimal { get; init; }
    public int Applied { get; init; }
    public TimeSpan Duration { get; init; }
}

/// <summary>
/// ZERO INTELLIGENCE: analysiert Hardware, Windows-Konfiguration, Autostart, Hintergrundlast, Energie, Netzwerk,
/// Gaming-Einstellungen, Treiber und Speicher - und bewertet jeden Tweak fuer GENAU dieses System.
/// Es werden nur Empfehlungen ausgesprochen, die technisch begruendbar sind; nichts wird pauschal angewendet.
/// </summary>
public static class AnalysisEngine
{
    public static AnalysisReport? Last { get; private set; }
    public static event Action? Completed;

    public static async Task<AnalysisReport> RunAsync(IProgress<(double, string)>? progress, bool includeNetwork = true, CancellationToken ct = default)
    {
        var started = DateTime.Now;
        void P(double p, string de, string en) => progress?.Report((p, Loc.Instance.Language == "en" ? en : de));

        P(3, "Hardware wird erkannt ...", "Detecting hardware ...");
        var ctx = await SystemContext.BuildAsync(refreshHardware: true);
        ct.ThrowIfCancellationRequested();

        P(18, "Systembelastung wird gemessen ...", "Measuring system load ...");
        var owner = new object();
        var cpu = new List<double>(); var ram = new List<double>();
        void On(LiveSnapshot s) { if (!double.IsNaN(s.CpuUsage)) cpu.Add(s.CpuUsage); ram.Add(s.RamPct); }
        LiveMonitor.Instance.Subscribe(owner);
        LiveMonitor.Instance.Updated += On;
        try { await Task.Delay(3500, ct); } finally { LiveMonitor.Instance.Updated -= On; LiveMonitor.Instance.Unsubscribe(owner); }
        var procs = await Task.Run(ProcessMonitor.Sample, ct);
        await Task.Delay(600, ct);
        procs = await Task.Run(ProcessMonitor.Sample, ct);

        PingResult? ping = null;
        if (includeNetwork)
        {
            P(32, "Netzwerk wird geprüft ...", "Checking network ...");
            ping = await NetworkAnalyzer.PingAsync("1.1.1.1", 8);
            try { ctx.DnsBench = await NetworkAnalyzer.BenchmarkDnsAsync(ctx.PrimaryAdapter?.Dns ?? new List<string>()); } catch { }
        }
        ct.ThrowIfCancellationRequested();

        P(48, "Tweak-Bibliothek wird bewertet ...", "Rating tweak library ...");
        TweakEngine.Instance.Rebuild(ctx);
        var defs = TweakEngine.Instance.Definitions.ToList();
        var statuses = new Dictionary<string, TweakStatusInfo>();
        await Task.Run(() =>
        {
            int i = 0;
            foreach (var d in defs)
            {
                ct.ThrowIfCancellationRequested();
                statuses[d.Id] = TweakEngine.Instance.ComputeStatus(d, ctx);
                if (++i % 8 == 0) P(48 + 40.0 * i / defs.Count, $"Prüfe Einstellungen ({i}/{defs.Count}) ...", $"Checking settings ({i}/{defs.Count}) ...");
            }
        }, ct);

        P(92, "Bericht wird erstellt ...", "Building report ...");
        var f = new List<AreaFinding>();
        var hw = ctx.Hw;
        var avgCpu = cpu.Count > 1 ? cpu.Skip(1).Average() : double.NaN;
        var avgRam = ram.Count > 0 ? ram.Average() : double.NaN;
        var top = procs.Where(p => !p.Protected && !double.IsNaN(p.CpuPct)).OrderByDescending(p => p.CpuPct).FirstOrDefault();
        var topRam = procs.Where(p => !p.Protected).GroupBy(p => p.Name).Select(g => (g.Key, Ram: g.Sum(x => x.RamBytes))).OrderByDescending(x => x.Ram).Take(3).ToList();

        // CPU
        if (!double.IsNaN(avgCpu) && avgCpu > 25)
            f.Add(new(Area.Cpu, CheckSeverity.Warning, ($"Hohe Grundlast im Leerlauf ({avgCpu:0} %). Größter Verbraucher: {top?.Name ?? "?"}.", $"High idle load ({avgCpu:0} %). Top consumer: {top?.Name ?? "?"}.")));
        else
            f.Add(new(Area.Cpu, CheckSeverity.Ok, ($"{hw.CpuName} - {hw.Cores} Kerne / {hw.Threads} Threads, Grundlast {avgCpu:0} %.", $"{hw.CpuName} - {hw.Cores} cores / {hw.Threads} threads, idle load {avgCpu:0} %.")));
        var powerHigh = statuses.GetValueOrDefault("win.power.high");
        if (ctx.IsDesktop && powerHigh?.Status == TweakStatus.NotApplied && statuses.GetValueOrDefault("win.power.ultimate")?.Status != TweakStatus.Applied)
            f.Add(new(Area.Cpu, CheckSeverity.Info, ("Optimierungsmöglichkeit: Energieplan für schnellere Taktanpassung.", "Opportunity: power plan for faster clock ramp-up.")));

        // RAM
        if (!double.IsNaN(avgRam) && avgRam > 75)
            f.Add(new(Area.Ram, CheckSeverity.Warning, ($"RAM zu {avgRam:0} % belegt. Größte Verbraucher: {string.Join(", ", topRam.Select(t => $"{t.Key} ({Fmt.Bytes(t.Ram)})"))}.",
                                                          $"RAM {avgRam:0} % used. Largest consumers: {string.Join(", ", topRam.Select(t => $"{t.Key} ({Fmt.Bytes(t.Ram)})"))}.")));
        else
            f.Add(new(Area.Ram, CheckSeverity.Ok, ($"{Fmt.Bytes(hw.RamTotal)} {hw.RamType} @ {hw.RamSpeed} MT/s, Auslastung {avgRam:0} %.", $"{Fmt.Bytes(hw.RamTotal)} {hw.RamType} @ {hw.RamSpeed} MT/s, usage {avgRam:0} %.")));
        if (ctx.RamGb < 15)
            f.Add(new(Area.Ram, CheckSeverity.Info, ("Weniger als 16 GB RAM: moderne Spiele profitieren von mehr Speicher. Hintergrund-Apps schließen hilft am meisten.", "Less than 16 GB RAM: modern games benefit from more memory. Closing background apps helps most.")));
        if ((hw.RamType == "DDR4" && hw.RamSpeed is > 0 and <= 2400) || (hw.RamType == "DDR5" && hw.RamSpeed is > 0 and <= 4800))
            f.Add(new(Area.Ram, CheckSeverity.Info, ("RAM läuft vermutlich mit Standardtakt - XMP/EXPO im BIOS prüfen.", "RAM likely runs at default speed - check XMP/EXPO in BIOS.")));

        // GPU
        var gpu = ctx.Gpu;
        if (gpu != null)
        {
            var prim = hw.Displays.FirstOrDefault(d => d.IsPrimary);
            var ig = hw.Gpus.FirstOrDefault(g => g.IsIntegrated);
            if (ctx.HasDedicatedGpu && prim != null && ig != null && prim.Adapter.Equals(ig.Name, StringComparison.OrdinalIgnoreCase))
                f.Add(new(Area.Gpu, CheckSeverity.Problem, ($"Monitor ist an der Mainboard-Grafik angeschlossen statt an der {gpu.Name}!", $"Monitor is connected to motherboard graphics instead of the {gpu.Name}!")));
            if (hw.Displays.Any(d => d.MaxHz > d.CurrentHz))
                f.Add(new(Area.Gpu, CheckSeverity.Warning, ("Monitor läuft nicht mit maximaler Bildwiederholrate.", "Monitor is not running at its maximum refresh rate.")));
            if (gpu.DriverAgeDays > 180)
                f.Add(new(Area.Drivers, CheckSeverity.Warning, ($"Grafiktreiber ist {gpu.DriverAgeDays} Tage alt ({gpu.DriverVersion}).", $"Graphics driver is {gpu.DriverAgeDays} days old ({gpu.DriverVersion}).")));
            else
                f.Add(new(Area.Gpu, CheckSeverity.Ok, ($"{gpu.Name} mit {Fmt.Bytes(gpu.VramBytes)} VRAM, Treiber {gpu.DriverVersion}.", $"{gpu.Name} with {Fmt.Bytes(gpu.VramBytes)} VRAM, driver {gpu.DriverVersion}.")));
        }
        if (hw.DevicesWithErrors > 0)
            f.Add(new(Area.Drivers, CheckSeverity.Warning, ($"{hw.DevicesWithErrors} Gerät(e) mit Treiberproblemen.", $"{hw.DevicesWithErrors} device(s) with driver problems.")));

        // Windows
        var startups = defs.Where(d => d.Id.StartsWith("startup:")).ToList();
        var heavyStartups = startups.Count(d => statuses.GetValueOrDefault(d.Id)?.Status == TweakStatus.NotApplied && d.Recommend(ctx).Level == RecLevel.Recommended);
        f.Add(new(Area.Windows, heavyStartups > 0 ? CheckSeverity.Warning : CheckSeverity.Ok,
            heavyStartups > 0 ? (heavyStartups == 1 ? "1 Autostart-Programm kann deaktiviert werden." : $"{heavyStartups} Autostart-Programme können deaktiviert werden.",
                                 heavyStartups == 1 ? "1 startup program can be disabled." : $"{heavyStartups} startup programs can be disabled.")
                              : ($"{hw.OsName} {hw.OsVersion} - Autostart ist schlank.", $"{hw.OsName} {hw.OsVersion} - startup is lean.")));
        var winOpp = defs.Count(d => d.Category == TweakCategory.Windows && !d.Id.StartsWith("startup:") && statuses.GetValueOrDefault(d.Id)?.Status == TweakStatus.NotApplied && d.Recommend(ctx).Level == RecLevel.Recommended);
        if (winOpp > 0) f.Add(new(Area.Windows, CheckSeverity.Info, ($"Einige optionale Hintergrundfunktionen können angepasst werden ({winOpp}).", $"Some optional background features can be adjusted ({winOpp}).")));

        // Speicher
        var sys = hw.SystemDrive;
        if (sys != null)
            f.Add(new(Area.Storage, sys.UsedPct > 90 ? CheckSeverity.Problem : sys.UsedPct > 80 ? CheckSeverity.Warning : CheckSeverity.Ok,
                ($"Systemlaufwerk {sys.Letter} ({sys.MediaName}): {Fmt.Bytes(sys.Free)} frei ({100 - sys.UsedPct:0} %).", $"System drive {sys.Letter} ({sys.MediaName}): {Fmt.Bytes(sys.Free)} free ({100 - sys.UsedPct:0} %).")));

        // Netzwerk
        var ad = ctx.PrimaryAdapter;
        if (ad == null) f.Add(new(Area.Network, CheckSeverity.Problem, ("Keine aktive Netzwerkverbindung.", "No active network connection.")));
        else
        {
            var pingTxt = ping is { Ok: true } ? $", Ping {ping.AvgMs:0} ms, Jitter {ping.JitterMs:0.0} ms" : "";
            var sev = ping is { Ok: true } && (ping.LossPct >= 5 || ping.JitterMs > 10) ? CheckSeverity.Warning : CheckSeverity.Ok;
            f.Add(new(Area.Network, sev, ($"Netzwerkkonfiguration wurde überprüft: {ad.TypeName} ({ad.Description}){pingTxt}.", $"Network configuration checked: {ad.TypeName} ({ad.Description}){pingTxt}.")));
            if (ad.IsWifi) f.Add(new(Area.Network, CheckSeverity.Info, ("Du spielst über WLAN - ein LAN-Kabel senkt Ping und Jitter am stärksten.", "You play over Wi-Fi - a LAN cable reduces ping and jitter the most.")));
        }

        // Gaming
        var gamingOpp = defs.Count(d => d.Category is TweakCategory.Fps or TweakCategory.Fortnite or TweakCategory.Gta or TweakCategory.Valorant or TweakCategory.OtherGame or TweakCategory.Wasd
                                        && statuses.GetValueOrDefault(d.Id)?.Status == TweakStatus.NotApplied && d.Recommend(ctx).Level == RecLevel.Recommended);
        f.Add(new(Area.Gaming, gamingOpp > 0 ? CheckSeverity.Info : CheckSeverity.Ok,
            gamingOpp > 0 ? ($"Mehrere geeignete Gaming-Optimierungen gefunden ({gamingOpp}). {ctx.Games.Count} Spiele erkannt.", $"Several suitable gaming optimizations found ({gamingOpp}). {ctx.Games.Count} games detected.")
                          : ($"Gaming-Einstellungen sind bereits gut konfiguriert. {ctx.Games.Count} Spiele erkannt.", $"Gaming settings are already well configured. {ctx.Games.Count} games detected.")));

        // Bereits angewendete Tweaks
        var drifted = statuses.Values.Count(s => s.Status == TweakStatus.Drifted);
        var appliedCount = TweakEngine.Instance.Applied.Count;
        f.Add(new(Area.Tweaks, drifted > 0 ? CheckSeverity.Warning : CheckSeverity.Ok,
            drifted > 0 ? ($"{appliedCount} ZERO-Tweaks aktiv, {drifted} davon wurden extern verändert (siehe ENTFERNEN).", $"{appliedCount} ZERO tweaks active, {drifted} changed externally (see REMOVE).")
                        : ($"{appliedCount} ZERO-Tweaks aktiv und unverändert.", $"{appliedCount} ZERO tweaks active and intact.")));

        // Empfehlungen
        var items = new List<RecommendationItem>();
        foreach (var d in defs)
        {
            var st = statuses.GetValueOrDefault(d.Id);
            if (st == null || st.Status != TweakStatus.NotApplied || st.Compat.Level == CompatLevel.Incompatible) continue;
            var basePot = d.Potential switch { Impact.High => 85, Impact.Medium => 60, Impact.Low => 30, _ => 10 };
            var pot = Math.Clamp((int)(basePot * (st.Compat.Level == CompatLevel.Limited ? 0.5 : 1.0)), 0, 100);
            var score = st.Rec.Score + pot / 4 - (int)d.Risk * 10;
            items.Add(new RecommendationItem { Def = d, Status = st, Potential = pot, Score = score });
        }
        var rec = items.Where(i => i.Status.Rec.Level == RecLevel.Recommended && (i.Def.Risk != RiskLevel.High)).OrderByDescending(i => i.Score).ToList();
        var opt = items.Where(i => i.Status.Rec.Level == RecLevel.Optional).OrderByDescending(i => i.Score).Take(25).ToList();

        var health = 100 - f.Sum(x => x.Severity switch { CheckSeverity.Problem => 15, CheckSeverity.Warning => 7, CheckSeverity.Info => 2, _ => 0 }) - Math.Min(20, rec.Count * 2);
        var report = new AnalysisReport
        {
            Findings = f, Recommendations = rec, Optional = opt, HealthScore = Math.Clamp(health, 5, 100),
            AlreadyOptimal = statuses.Values.Count(s => s.Status == TweakStatus.AlreadyOptimal), Applied = appliedCount, Duration = DateTime.Now - started,
        };
        Last = report;
        P(100, "Systemanalyse abgeschlossen", "System analysis complete");
        Log.Info($"Analyse abgeschlossen in {report.Duration.TotalSeconds:0.0}s: Score {report.HealthScore}, {rec.Count} Empfehlungen, {report.AlreadyOptimal} bereits optimal.");
        SystemContext.NotifyUpdated();
        Completed?.Invoke();
        return report;
    }
}
