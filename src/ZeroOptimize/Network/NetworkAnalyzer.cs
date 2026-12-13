using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ZeroOptimize.Network;

public sealed record AdapterProperty(string Keyword, string DisplayName, string? Current, Dictionary<string, string> Options, string? Default);
public sealed record AdapterRegInfo(string ClassKey, string DriverDesc, List<AdapterProperty> Properties, int? PnPCapabilities);
public sealed record PingResult(string Host, int Sent, int Received, double AvgMs, double MinMs, double MaxMs, double JitterMs)
{
    public double LossPct => Sent == 0 ? 100 : 100.0 * (Sent - Received) / Sent;
    public bool Ok => Received > 0;
}
public sealed record DnsServerResult(string Name, string Server, double MedianMs, int Failures, bool IsCurrent);
public sealed record DnsBenchResult(DateTime Time, List<DnsServerResult> Servers)
{
    public DnsServerResult? Current => Servers.FirstOrDefault(s => s.IsCurrent);
    public DnsServerResult? Best => Servers.Where(s => s.Failures < 3).OrderBy(s => s.MedianMs).FirstOrDefault();
}

/// <summary>Netzwerkanalyse: Adapter-Treiberoptionen, Latenz/Jitter, DNS-Messung, Pfad-MTU, WLAN-Signal.</summary>
public static class NetworkAnalyzer
{
    public const string NetClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";

    public static readonly (string Name, string Primary, string Secondary)[] DnsProviders =
    {
        ("Cloudflare", "1.1.1.1", "1.0.0.1"),
        ("Google", "8.8.8.8", "8.8.4.4"),
        ("Quad9", "9.9.9.9", "149.112.112.112"),
    };

    /// <summary>Energiespar-Schluesselwoerter gaengiger Treiber (Intel, Realtek, Killer). Nur angeboten, wenn der Treiber sie wirklich hat.</summary>
    public static readonly string[] PowerSavingKeywords =
    {
        "*EEE", "EEE", "AdvancedEEE", "EnableGreenEthernet", "GigaLite", "PowerSavingMode", "ReduceSpeedOnPowerDown", "ULPMode",
        "SavePowerNowEnabled", "EnablePME", "*SelectiveSuspend", "AutoPowerSaveModeEnabled", "EnableSavePowerNow", "S5WakeOnLan",
    };

    public static AdapterRegInfo? ReadAdapterRegistry(string netCfgInstanceId)
    {
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(NetClass);
            foreach (var sub in cls?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (!int.TryParse(sub, out _)) continue;
                using var k = cls!.OpenSubKey(sub);
                if (!string.Equals(k?.GetValue("NetCfgInstanceId")?.ToString(), netCfgInstanceId, StringComparison.OrdinalIgnoreCase)) continue;
                var props = new List<AdapterProperty>();
                using var ndi = k!.OpenSubKey(@"Ndi\params");
                foreach (var kw in ndi?.GetSubKeyNames() ?? Array.Empty<string>())
                {
                    using var p = ndi!.OpenSubKey(kw);
                    var opts = new Dictionary<string, string>();
                    using (var en = p?.OpenSubKey("enum"))
                        foreach (var v in en?.GetValueNames() ?? Array.Empty<string>()) opts[v] = en!.GetValue(v)?.ToString() ?? v;
                    props.Add(new AdapterProperty(kw, p?.GetValue("ParamDesc")?.ToString() ?? kw, k.GetValue(kw)?.ToString(), opts, p?.GetValue("default")?.ToString()));
                }
                int? pnp = k.GetValue("PnPCapabilities") is int i ? i : null;
                return new AdapterRegInfo($@"{NetClass}\{sub}", k.GetValue("DriverDesc")?.ToString() ?? "", props, pnp);
            }
        }
        catch (Exception ex) { Log.Warn("Adapter-Registry nicht lesbar: " + ex.Message); }
        return null;
    }

    public static async Task<PingResult> PingAsync(string host, int count = 10, int timeoutMs = 1000)
    {
        var times = new List<double>();
        using var p = new Ping();
        for (int i = 0; i < count; i++)
        {
            try
            {
                var r = await p.SendPingAsync(host, timeoutMs);
                if (r.Status == IPStatus.Success) times.Add(r.RoundtripTime == 0 ? 0.5 : r.RoundtripTime);
            }
            catch { }
            await Task.Delay(120);
        }
        if (times.Count == 0) return new PingResult(host, count, 0, double.NaN, double.NaN, double.NaN, double.NaN);
        var jitter = times.Count > 1 ? times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).Average() : 0;
        return new PingResult(host, count, times.Count, times.Average(), times.Min(), times.Max(), jitter);
    }

    /// <summary>Misst echte DNS-Antwortzeiten (UDP, eigene Anfragen) fuer aktuelle und alternative Server.</summary>
    public static async Task<DnsBenchResult> BenchmarkDnsAsync(IEnumerable<string> currentServers)
    {
        var domains = new[] { "microsoft.com", "steamcommunity.com", "epicgames.com", "riotgames.com", "wikipedia.org", "github.com", "cloudflare.com", "amazon.com" };
        var targets = new List<(string name, string ip, bool current)>();
        foreach (var c in currentServers.Distinct().Take(2)) targets.Add(("DHCP", c, true));
        foreach (var p in DnsProviders) if (!targets.Any(t => t.ip == p.Primary)) targets.Add((p.Name, p.Primary, false));
        var results = new List<DnsServerResult>();
        foreach (var t in targets)
        {
            var times = new List<double>(); int fails = 0;
            foreach (var d in domains)
            {
                var ms = await QueryAsync(t.ip, d);
                if (ms.HasValue) times.Add(ms.Value); else fails++;
            }
            times.Sort();
            results.Add(new DnsServerResult(t.name, t.ip, times.Count == 0 ? double.NaN : times[times.Count / 2], fails, t.current));
        }
        var res = new DnsBenchResult(DateTime.Now, results);
        Log.Info("DNS-Messung: " + string.Join(", ", results.Select(r => $"{r.Server}={r.MedianMs:0.0}ms")));
        return res;
    }

    private static async Task<double?> QueryAsync(string server, string domain)
    {
        try
        {
            var id = (ushort)Random.Shared.Next(1, 65535);
            var q = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (var label in domain.Split('.')) { q.Add((byte)label.Length); q.AddRange(Encoding.ASCII.GetBytes(label)); }
            q.AddRange(new byte[] { 0, 0, 1, 0, 1 });
            using var udp = new UdpClient(AddressFamily.InterNetwork);
            udp.Connect(IPAddress.Parse(server), 53);
            var sw = Stopwatch.StartNew();
            await udp.SendAsync(q.ToArray(), q.Count);
            var recv = udp.ReceiveAsync();
            if (await Task.WhenAny(recv, Task.Delay(1500)) != recv) return null;
            var r = recv.Result.Buffer;
            sw.Stop();
            if (r.Length < 12 || r[0] != (byte)(id >> 8) || r[1] != (byte)id) return null;
            return sw.Elapsed.TotalMilliseconds;
        }
        catch { return null; }
    }

    /// <summary>Pfad-MTU per Ping mit gesetztem DF-Bit (binaere Suche).</summary>
    public static async Task<int?> PathMtuAsync(string host = "1.1.1.1")
    {
        using var p = new Ping();
        var opts = new PingOptions(64, true);
        async Task<bool> Fits(int payload)
        {
            try { var r = await p.SendPingAsync(host, 1200, new byte[payload], opts); return r.Status == IPStatus.Success; }
            catch { return false; }
        }
        if (!await Fits(548)) return null;
        int lo = 548, hi = 1472;
        if (await Fits(hi)) return hi + 28;
        while (hi - lo > 1)
        {
            var mid = (lo + hi) / 2;
            if (await Fits(mid)) lo = mid; else hi = mid;
        }
        return lo + 28;
    }

    public static int? InterfaceMtu(string adapterId)
    {
        try
        {
            var ni = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Id == adapterId);
            return ni?.GetIPProperties().GetIPv4Properties()?.Mtu;
        }
        catch { return null; }
    }

    /// <summary>WLAN-Signalstaerke in Prozent (sprachunabhaengig aus der netsh-Ausgabe).</summary>
    public static int? WifiSignal()
    {
        var r = Shell.Netsh("wlan show interfaces", 8000);
        if (!r.Ok) return null;
        var m = Regex.Match(r.Output, @":\s*(\d{1,3})\s*%");
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    /// <summary>Netzwerkdienste, die auf Gaming-PCs typischerweise nicht laufen muessen (nur Hinweis, keine Aenderung).</summary>
    public static List<string> OptionalNetworkServicesRunning()
    {
        var names = new[] { "RemoteRegistry", "SSDPSRV", "upnphost", "lmhosts", "iphlpsvc", "SharedAccess", "RemoteAccess", "WMPNetworkSvc" };
        var list = new List<string>();
        foreach (var n in names)
        {
            try
            {
                using var sc = new System.ServiceProcess.ServiceController(n);
                if (sc.Status == System.ServiceProcess.ServiceControllerStatus.Running) list.Add($"{sc.DisplayName} ({n})");
            }
            catch { }
        }
        return list;
    }
}
