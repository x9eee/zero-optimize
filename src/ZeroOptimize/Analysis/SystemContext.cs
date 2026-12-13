using ZeroOptimize.Core.Native;
using ZeroOptimize.Monitoring;

namespace ZeroOptimize.Analysis;

/// <summary>Momentaufnahme des Systems, auf deren Basis ZERO INTELLIGENCE Kompatibilitaet und Empfehlungen bewertet.</summary>
public sealed class SystemContext
{
    public HardwareInfo Hw { get; init; } = new();
    public bool IsLaptop => Hw.IsLaptop;
    public bool IsDesktop => !Hw.IsLaptop;
    public bool IsWin11 => Hw.IsWin11;
    public int Build => Hw.OsBuild;
    public GpuInfo? Gpu => Hw.PrimaryGpu;
    public bool HasNvidia => Hw.Gpus.Any(g => g.Vendor == GpuVendor.Nvidia);
    public bool HasAmdGpu => Hw.Gpus.Any(g => g.Vendor == GpuVendor.Amd && !g.IsIntegrated);
    public bool HasDedicatedGpu => Hw.Gpus.Any(g => !g.IsIntegrated);
    public bool OnlyIntegratedGpu => Hw.Gpus.Count > 0 && Hw.Gpus.All(g => g.IsIntegrated);
    public bool HasHybridGpu => Hw.HasHybridGpu;
    public bool IsElevated => Elevation.IsElevated;
    public double RamGb => Hw.RamTotal / 1024.0 / 1024 / 1024;
    public bool SystemOnSsd => Hw.SystemDrive?.Media is DriveMedia.Ssd or DriveMedia.Nvme;
    public bool SystemOnHdd => Hw.SystemDrive?.Media == DriveMedia.Hdd;
    public List<NetAdapterInfo> ActiveAdapters => Hw.Adapters.Where(a => a.IsUp && !a.IsVirtual).ToList();
    public NetAdapterInfo? PrimaryAdapter => Hw.Adapters.FirstOrDefault(a => a.IsUp && !a.IsVirtual && !string.IsNullOrEmpty(a.Gateway));
    public bool UsesWifi => PrimaryAdapter?.IsWifi == true;
    public Network.DnsBenchResult? DnsBench { get; set; }
    public List<Games.GameInfo> Games { get; set; } = new();

    public bool OnBattery
    {
        get { Win32.GetSystemPowerStatus(out var s); return s.ACLineStatus == 0; }
    }

    public static SystemContext? Current { get; private set; }
    public static event Action? Updated;

    public static async Task<SystemContext> BuildAsync(bool refreshHardware = false)
    {
        var hw = await HardwareInfo.GetAsync(refreshHardware);
        var ctx = new SystemContext { Hw = hw, DnsBench = Current?.DnsBench };
        try { ctx.Games = await Task.Run(() => global::ZeroOptimize.Games.GameScanner.Scan()); } catch (Exception ex) { Log.Warn("Spielesuche fehlgeschlagen: " + ex.Message); }
        Current = ctx;
        Updated?.Invoke();
        return ctx;
    }

    public static void NotifyUpdated() => Updated?.Invoke();
}
