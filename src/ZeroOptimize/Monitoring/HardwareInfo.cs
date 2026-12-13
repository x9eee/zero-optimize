using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Monitoring;

public enum GpuVendor { Nvidia, Amd, Intel, Other }
public enum DriveMedia { Unknown, Hdd, Ssd, Nvme }

public sealed class GpuInfo
{
    public string Name { get; set; } = "";
    public GpuVendor Vendor { get; set; }
    public ulong VramBytes { get; set; }
    public string DriverVersion { get; set; } = "";
    public DateTime? DriverDate { get; set; }
    public string PnpId { get; set; } = "";
    public bool IsIntegrated { get; set; }
    public int DriverAgeDays => DriverDate.HasValue ? (int)(DateTime.Now - DriverDate.Value).TotalDays : -1;
    /// <summary>Grobe Leistungsklasse 1 (Einsteiger) .. 4 (High-End) - nur fuer Empfehlungen, keine Messung.</summary>
    public int Tier
    {
        get
        {
            if (IsIntegrated) return 1;
            var gb = VramBytes / 1024.0 / 1024 / 1024;
            var n = Name.ToUpperInvariant();
            if (n.Contains("4090") || n.Contains("4080") || n.Contains("5090") || n.Contains("5080") || n.Contains("7900") || n.Contains("9070")) return 4;
            if (gb >= 10) return 4;
            if (gb >= 7.5) return 3;
            if (gb >= 3.5) return 2;
            return 1;
        }
    }
}

public sealed class RamModule
{
    public ulong Capacity { get; set; }
    public int Speed { get; set; }
    public int ConfiguredSpeed { get; set; }
    public int SmbiosType { get; set; }
    public string Manufacturer { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string TypeName => SmbiosType switch { 26 => "DDR4", 34 => "DDR5", 24 => "DDR3", 35 => "LPDDR5", 30 => "LPDDR4", _ => "DDR" };
}

public sealed class DriveInfoEx
{
    public string Letter { get; set; } = "";
    public string Label { get; set; } = "";
    public string FileSystem { get; set; } = "";
    public long Total { get; set; }
    public long Free { get; set; }
    public DriveMedia Media { get; set; }
    public string Model { get; set; } = "";
    public bool IsSystem { get; set; }
    public double UsedPct => Total > 0 ? 100.0 * (Total - Free) / Total : 0;
    public string MediaName => Media switch { DriveMedia.Nvme => "NVMe SSD", DriveMedia.Ssd => "SSD", DriveMedia.Hdd => "HDD", _ => "—" };
}

public sealed class NetAdapterInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsWifi { get; set; }
    public bool IsUp { get; set; }
    public long SpeedMbps { get; set; }
    public string Ipv4 { get; set; } = "";
    public string Gateway { get; set; } = "";
    public List<string> Dns { get; set; } = new();
    public string Mac { get; set; } = "";
    public bool IsVirtual { get; set; }
    public string TypeName => IsWifi ? "WLAN" : "Ethernet";
}

public sealed class DisplayInfo
{
    public string DeviceName { get; set; } = "";
    public string Adapter { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int CurrentHz { get; set; }
    public int MaxHz { get; set; }
    public bool IsPrimary { get; set; }
}

/// <summary>Statische Hardware- und Systeminformationen (einmalig erfasst, WMI + Registry + Win32).</summary>
public sealed class HardwareInfo
{
    public string CpuName { get; set; } = "";
    public string CpuVendor { get; set; } = "";
    public int Cores { get; set; }
    public int Threads { get; set; }
    public int CpuBaseMhz { get; set; }
    public List<GpuInfo> Gpus { get; set; } = new();
    public ulong RamTotal { get; set; }
    public List<RamModule> RamModules { get; set; } = new();
    public string OsName { get; set; } = "";
    public string OsVersion { get; set; } = "";
    public int OsBuild { get; set; }
    public int OsUbr { get; set; }
    public string OsEdition { get; set; } = "";
    public bool IsWin11 => OsBuild >= 22000;
    public string Board { get; set; } = "";
    public string Bios { get; set; } = "";
    public string BiosDate { get; set; } = "";
    public List<DriveInfoEx> Drives { get; set; } = new();
    public List<NetAdapterInfo> Adapters { get; set; } = new();
    public List<DisplayInfo> Displays { get; set; } = new();
    public bool IsLaptop { get; set; }
    public string ComputerName { get; set; } = Environment.MachineName;
    public int DevicesWithErrors { get; set; }
    public List<string> DeviceErrorNames { get; set; } = new();

    public GpuInfo? PrimaryGpu => Gpus.Where(g => !g.IsIntegrated).OrderByDescending(g => g.VramBytes).FirstOrDefault() ?? Gpus.FirstOrDefault();
    public bool HasHybridGpu => Gpus.Any(g => g.IsIntegrated) && Gpus.Any(g => !g.IsIntegrated);
    public int RamSpeed => RamModules.Count == 0 ? 0 : RamModules.Max(m => m.ConfiguredSpeed > 0 ? m.ConfiguredSpeed : m.Speed);
    public string RamType => RamModules.FirstOrDefault()?.TypeName ?? "";
    public DriveInfoEx? SystemDrive => Drives.FirstOrDefault(d => d.IsSystem);

    private static HardwareInfo? _cached;
    private static Task<HardwareInfo>? _loading;
    public static HardwareInfo? Cached => _cached;

    public static Task<HardwareInfo> GetAsync(bool refresh = false)
    {
        if (!refresh && _cached != null) return Task.FromResult(_cached);
        if (!refresh && _loading != null) return _loading;
        _loading = Task.Run(() => { var h = Collect(); _cached = h; return h; });
        return _loading;
    }

    private static IEnumerable<ManagementBaseObject> Wmi(string query, string scope = @"root\cimv2")
    {
        var list = new List<ManagementBaseObject>();
        try
        {
            using var s = new ManagementObjectSearcher(scope, query);
            s.Options.Timeout = TimeSpan.FromSeconds(15);
            foreach (var o in s.Get()) list.Add(o);
        }
        catch (Exception ex) { Log.Warn($"WMI-Abfrage fehlgeschlagen ({query}): {ex.Message}"); }
        return list;
    }

    private static string S(ManagementBaseObject o, string p) { try { return o[p]?.ToString()?.Trim() ?? ""; } catch { return ""; } }
    private static long L(ManagementBaseObject o, string p) { try { return Convert.ToInt64(o[p] ?? 0); } catch { return 0; } }

    private static HardwareInfo Collect()
    {
        var h = new HardwareInfo();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            foreach (var o in Wmi("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
            {
                h.CpuName = S(o, "Name"); h.CpuVendor = S(o, "Manufacturer").Contains("AMD") ? "AMD" : S(o, "Manufacturer").Contains("Intel") ? "Intel" : S(o, "Manufacturer");
                h.Cores += (int)L(o, "NumberOfCores"); h.Threads += (int)L(o, "NumberOfLogicalProcessors"); h.CpuBaseMhz = (int)L(o, "MaxClockSpeed");
            }
            if (h.Threads == 0) h.Threads = Environment.ProcessorCount;

            CollectGpus(h);

            foreach (var o in Wmi("SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, Manufacturer, PartNumber FROM Win32_PhysicalMemory"))
                h.RamModules.Add(new RamModule
                {
                    Capacity = (ulong)L(o, "Capacity"), Speed = (int)L(o, "Speed"), ConfiguredSpeed = (int)L(o, "ConfiguredClockSpeed"),
                    SmbiosType = (int)L(o, "SMBIOSMemoryType"), Manufacturer = S(o, "Manufacturer"), PartNumber = S(o, "PartNumber"),
                });
            h.RamTotal = Win32.Memory().ullTotalPhys;

            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                h.OsName = k?.GetValue("ProductName")?.ToString() ?? "Windows";
                h.OsVersion = k?.GetValue("DisplayVersion")?.ToString() ?? k?.GetValue("ReleaseId")?.ToString() ?? "";
                int.TryParse(k?.GetValue("CurrentBuild")?.ToString(), out var b); h.OsBuild = b;
                h.OsUbr = Convert.ToInt32(k?.GetValue("UBR") ?? 0);
                h.OsEdition = k?.GetValue("EditionID")?.ToString() ?? "";
            }
            if (h.OsBuild >= 22000) h.OsName = h.OsName.Replace("Windows 10", "Windows 11");

            foreach (var o in Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard")) h.Board = $"{S(o, "Manufacturer")} {S(o, "Product")}".Trim();
            foreach (var o in Wmi("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
            {
                h.Bios = $"{S(o, "Manufacturer")} {S(o, "SMBIOSBIOSVersion")}".Trim();
                var rd = S(o, "ReleaseDate");
                if (rd.Length >= 8) h.BiosDate = $"{rd.Substring(6, 2)}.{rd.Substring(4, 2)}.{rd[..4]}";
            }

            CollectDrives(h);
            h.Adapters = CollectAdapters();
            h.Displays = CollectDisplays();

            Win32.GetSystemPowerStatus(out var ps);
            h.IsLaptop = ps.BatteryFlag != 128 && ps.BatteryFlag != 255;
            foreach (var o in Wmi("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
                if (o["ChassisTypes"] is ushort[] ct && ct.Any(t => t is 8 or 9 or 10 or 14 or 31 or 32)) h.IsLaptop = true;

            foreach (var o in Wmi("SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
            {
                var code = L(o, "ConfigManagerErrorCode");
                if (code is 22 or 45) continue; // 22 = vom Benutzer deaktiviert, 45 = nicht angeschlossen
                h.DevicesWithErrors++;
                h.DeviceErrorNames.Add($"{S(o, "Name")} (Code {code})");
            }
        }
        catch (Exception ex) { Log.Error("Hardware-Erkennung teilweise fehlgeschlagen", ex); }
        Log.Info($"Hardware erkannt in {sw.ElapsedMilliseconds} ms: {h.CpuName} | {string.Join(", ", h.Gpus.Select(g => g.Name))} | {Fmt.Bytes(h.RamTotal)} | {h.OsName} {h.OsVersion} ({h.OsBuild})");
        return h;
    }

    private static void CollectGpus(HardwareInfo h)
    {
        // VRAM aus der Registry (Win32_VideoController.AdapterRAM ist auf 4 GB begrenzt)
        var vram = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            foreach (var sub in cls?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (!int.TryParse(sub, out _)) continue;
                try
                {
                    using var k = cls!.OpenSubKey(sub);
                    var desc = k?.GetValue("DriverDesc")?.ToString();
                    if (desc == null) continue;
                    ulong bytes = 0;
                    var q = k!.GetValue("HardwareInformation.qwMemorySize");
                    if (q is long ql) bytes = (ulong)ql;
                    else if (q is byte[] qb && qb.Length >= 8) bytes = BitConverter.ToUInt64(qb, 0);
                    if (bytes == 0)
                    {
                        var m = k.GetValue("HardwareInformation.MemorySize");
                        if (m is int mi) bytes = (uint)mi; else if (m is byte[] mb && mb.Length >= 4) bytes = BitConverter.ToUInt32(mb, 0);
                    }
                    if (bytes > 0 && (!vram.TryGetValue(desc, out var old) || old < bytes)) vram[desc] = bytes;
                }
                catch { }
            }
        }
        catch { }

        foreach (var o in Wmi("SELECT Name, PNPDeviceID, DriverVersion, DriverDate, AdapterRAM FROM Win32_VideoController"))
        {
            var name = S(o, "Name");
            var pnp = S(o, "PNPDeviceID");
            if (name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase) || name.Contains("Remote Display", StringComparison.OrdinalIgnoreCase) || pnp.StartsWith("ROOT", StringComparison.OrdinalIgnoreCase)) continue;
            var g = new GpuInfo { Name = name, PnpId = pnp, DriverVersion = S(o, "DriverVersion") };
            g.Vendor = pnp.Contains("VEN_10DE") ? GpuVendor.Nvidia : pnp.Contains("VEN_1002") || pnp.Contains("VEN_1022") ? GpuVendor.Amd : pnp.Contains("VEN_8086") ? GpuVendor.Intel : GpuVendor.Other;
            g.VramBytes = vram.TryGetValue(name, out var v) ? v : (ulong)Math.Max(0, L(o, "AdapterRAM"));
            var dd = S(o, "DriverDate");
            if (dd.Length >= 8 && DateTime.TryParseExact(dd[..8], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d)) g.DriverDate = d;
            var gb = g.VramBytes / 1024.0 / 1024 / 1024;
            var up = name.ToUpperInvariant();
            g.IsIntegrated = g.Vendor switch
            {
                GpuVendor.Intel => !up.Contains("ARC") || gb < 3,
                GpuVendor.Amd => !up.Contains(" RX ") && !up.Contains("RX ") && !up.Contains("PRO W") && gb <= 2.5,
                GpuVendor.Nvidia => false,
                _ => gb < 1,
            };
            h.Gpus.Add(g);
        }
    }

    private static void CollectDrives(HardwareInfo h)
    {
        var media = new Dictionary<string, (DriveMedia m, string model)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var disks = new Dictionary<string, (DriveMedia, string)>();
            foreach (var o in Wmi("SELECT DeviceId, MediaType, BusType, FriendlyName FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage"))
            {
                var mt = L(o, "MediaType"); var bus = L(o, "BusType");
                var m = bus == 17 ? DriveMedia.Nvme : mt == 4 ? DriveMedia.Ssd : mt == 3 ? DriveMedia.Hdd : DriveMedia.Unknown;
                disks[S(o, "DeviceId")] = (m, S(o, "FriendlyName"));
            }
            foreach (var o in Wmi("SELECT DriveLetter, DiskNumber FROM MSFT_Partition", @"root\Microsoft\Windows\Storage"))
            {
                var letter = S(o, "DriveLetter");
                if (string.IsNullOrEmpty(letter) || letter == "\0") continue;
                if (disks.TryGetValue(L(o, "DiskNumber").ToString(), out var dm)) media[letter[..1] + ":"] = dm;
            }
        }
        catch (Exception ex) { Log.Warn("Laufwerkstyp nicht ermittelbar: " + ex.Message); }

        var sys = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\') ?? "C:";
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                var letter = d.Name.TrimEnd('\\');
                media.TryGetValue(letter, out var m);
                h.Drives.Add(new DriveInfoEx
                {
                    Letter = letter, Label = d.VolumeLabel, FileSystem = d.DriveFormat, Total = d.TotalSize, Free = d.AvailableFreeSpace,
                    Media = m.m, Model = m.model ?? "", IsSystem = letter.Equals(sys, StringComparison.OrdinalIgnoreCase),
                });
            }
            catch { }
        }
    }

    public static List<NetAdapterInfo> CollectAdapters()
    {
        var list = new List<NetAdapterInfo>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var desc = ni.Description;
                // Filtertreiber-Bindungen (WFP, QoS, Npcap ...) und WAN-Miniports sind keine echten Adapter.
                if (IsPseudoAdapter(ni.Name) || IsPseudoAdapter(desc)) continue;
                var isVirtual = desc.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || desc.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
                                || desc.Contains("VPN", StringComparison.OrdinalIgnoreCase) || desc.Contains("TAP-", StringComparison.OrdinalIgnoreCase)
                                || desc.Contains("WireGuard", StringComparison.OrdinalIgnoreCase) || desc.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
                                || desc.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase) || desc.Contains("Kernel Debug", StringComparison.OrdinalIgnoreCase)
                                || desc.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase);
                var props = ni.GetIPProperties();
                var a = new NetAdapterInfo
                {
                    Id = ni.Id, Name = ni.Name, Description = desc, IsWifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                    IsUp = ni.OperationalStatus == OperationalStatus.Up, SpeedMbps = ni.Speed > 0 ? ni.Speed / 1_000_000 : 0,
                    Ipv4 = props.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "",
                    Gateway = props.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "",
                    Dns = props.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork).Select(d => d.ToString()).ToList(),
                    Mac = string.Join(":", ni.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))),
                    IsVirtual = isVirtual,
                };
                list.Add(a);
            }
        }
        catch (Exception ex) { Log.Warn("Netzwerkadapter nicht lesbar: " + ex.Message); }
        return list.OrderByDescending(a => a.IsUp && !string.IsNullOrEmpty(a.Gateway)).ThenBy(a => a.IsVirtual).ToList();
    }

    private static bool IsPseudoAdapter(string s) =>
        s.Contains("LightWeight Filter", StringComparison.OrdinalIgnoreCase) || s.Contains("Packet Scheduler", StringComparison.OrdinalIgnoreCase)
        || s.Contains("-WFP ", StringComparison.OrdinalIgnoreCase) || s.Contains("Native WiFi Filter", StringComparison.OrdinalIgnoreCase)
        || s.Contains("Virtual WiFi Filter", StringComparison.OrdinalIgnoreCase) || s.Contains("Npcap Packet Driver", StringComparison.OrdinalIgnoreCase)
        || s.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase) || s.Contains("Kernel Debug", StringComparison.OrdinalIgnoreCase)
        || s.Contains("Kerneldebugger", StringComparison.OrdinalIgnoreCase) || System.Text.RegularExpressions.Regex.IsMatch(s, @"(Filter|Scheduler|Driver)-\d{4}$");

    public static List<DisplayInfo> CollectDisplays()
    {
        var list = new List<DisplayInfo>();
        try
        {
            var dd = Win32.DISPLAY_DEVICE.Create();
            for (uint i = 0; Win32.EnumDisplayDevices(null, i, ref dd, 0); i++, dd = Win32.DISPLAY_DEVICE.Create())
            {
                if ((dd.StateFlags & Win32.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0) continue;
                var cur = Win32.DEVMODE.Create();
                if (!Win32.EnumDisplaySettings(dd.DeviceName, Win32.ENUM_CURRENT_SETTINGS, ref cur)) continue;
                int max = cur.dmDisplayFrequency;
                var m = Win32.DEVMODE.Create();
                for (int j = 0; Win32.EnumDisplaySettings(dd.DeviceName, j, ref m); j++)
                    if (m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight && m.dmBitsPerPel == cur.dmBitsPerPel && m.dmDisplayFrequency > max)
                        max = m.dmDisplayFrequency;
                list.Add(new DisplayInfo
                {
                    DeviceName = dd.DeviceName, Adapter = dd.DeviceString, Width = cur.dmPelsWidth, Height = cur.dmPelsHeight,
                    CurrentHz = cur.dmDisplayFrequency, MaxHz = max, IsPrimary = (dd.StateFlags & Win32.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0,
                });
            }
        }
        catch (Exception ex) { Log.Warn("Anzeigen nicht lesbar: " + ex.Message); }
        return list;
    }
}
