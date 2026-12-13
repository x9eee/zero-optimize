using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Input;

public sealed class InputDeviceInfo
{
    public IntPtr Handle { get; init; }
    public string Name { get; set; } = "";
    public string Kind { get; init; } = "";
    public string Path { get; init; } = "";
    public int VendorId { get; init; }
    public int ProductId { get; init; }
    public string Connection { get; init; } = "";
    public string Id => $"{Kind}:{VendorId:X4}:{ProductId:X4}:{Handle}";
}

public sealed class PollingResult
{
    public string Device { get; init; } = "";
    public double RateHz { get; init; }
    public double AvgIntervalMs { get; init; }
    public double JitterMs { get; init; }
    public double P99IntervalMs { get; init; }
    public int Samples { get; init; }
}

/// <summary>
/// Erkennung von Controllern/Maeusen ueber Raw Input und XInput sowie Messung der tatsaechlichen Berichtsrate (Polling-Rate)
/// und der Gleichmaessigkeit der Berichte (Intervall-Jitter). Keine Firmware- oder Treiberaenderungen.
/// </summary>
public static class InputDevices
{
    private static readonly Dictionary<(int, int), string> KnownPads = new()
    {
        [(0x054C, 0x0CE6)] = "Sony DualSense", [(0x054C, 0x0DF2)] = "Sony DualSense Edge", [(0x054C, 0x09CC)] = "Sony DualShock 4 (v2)",
        [(0x054C, 0x05C4)] = "Sony DualShock 4", [(0x045E, 0x0B12)] = "Xbox Series X|S Controller", [(0x045E, 0x0B13)] = "Xbox Series X|S Controller (BT)",
        [(0x045E, 0x02EA)] = "Xbox One S Controller", [(0x045E, 0x0B00)] = "Xbox Elite Series 2", [(0x045E, 0x0B22)] = "Xbox Elite Series 2 (BT)",
        [(0x057E, 0x2009)] = "Nintendo Switch Pro Controller", [(0x2DC8, 0x6012)] = "8BitDo Ultimate", [(0x0F0D, 0x00C1)] = "HORI Controller",
        [(0x1532, 0x1000)] = "Razer Wolverine", [(0x0E6F, 0x02A1)] = "PDP Xbox Controller", [(0x046D, 0xC21D)] = "Logitech F310",
    };

    public static List<InputDeviceInfo> Enumerate()
    {
        var list = new List<InputDeviceInfo>();
        uint n = 0; var sz = (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICELIST>();
        Win32.GetRawInputDeviceList(null, ref n, sz);
        if (n == 0) return list;
        var arr = new Win32.RAWINPUTDEVICELIST[n];
        if (Win32.GetRawInputDeviceList(arr, ref n, sz) == unchecked((uint)-1)) return list;
        foreach (var d in arr.Take((int)n))
        {
            try
            {
                var path = DeviceName(d.hDevice);
                var (vid, pid, page, usage) = DeviceInfo(d.hDevice);
                string kind = d.dwType switch
                {
                    Win32.RIM_TYPEMOUSE => "Mouse",
                    Win32.RIM_TYPEKEYBOARD => "Keyboard",
                    _ => page == 1 && (usage == 4 || usage == 5) ? "Gamepad" : "",
                };
                if (kind == "" || path.Contains("RDP_", StringComparison.OrdinalIgnoreCase) || path.Contains("Root#", StringComparison.OrdinalIgnoreCase)) continue;
                if (vid == 0) { var m = System.Text.RegularExpressions.Regex.Match(path, @"VID_([0-9A-F]{4}).*PID_([0-9A-F]{4})", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (m.Success) { vid = Convert.ToInt32(m.Groups[1].Value, 16); pid = Convert.ToInt32(m.Groups[2].Value, 16); } }
                var conn = path.Contains("{00001124", StringComparison.OrdinalIgnoreCase) || path.Contains("BTHENUM", StringComparison.OrdinalIgnoreCase) || path.Contains("BTHLE", StringComparison.OrdinalIgnoreCase)
                    ? "Bluetooth" : path.Contains("USB", StringComparison.OrdinalIgnoreCase) || path.Contains("HID#VID", StringComparison.OrdinalIgnoreCase) ? "USB" : "—";
                var name = KnownPads.TryGetValue((vid, pid), out var kn) ? kn : ProductString(path) ?? $"{kind} {vid:X4}:{pid:X4}";
                list.Add(new InputDeviceInfo { Handle = d.hDevice, Kind = kind, Path = path, VendorId = vid, ProductId = pid, Connection = conn, Name = name });
            }
            catch { }
        }
        // Doppelte HID-Collections desselben Geraets zusammenfassen
        return list.GroupBy(d => (d.Kind, d.VendorId, d.ProductId, d.Connection)).Select(g => g.First()).ToList();
    }

    private static string DeviceName(IntPtr h)
    {
        uint size = 0;
        Win32.GetRawInputDeviceInfo(h, Win32.RIDI_DEVICENAME, IntPtr.Zero, ref size);
        if (size == 0) return "";
        var buf = Marshal.AllocHGlobal((int)size * 2);
        try { Win32.GetRawInputDeviceInfo(h, Win32.RIDI_DEVICENAME, buf, ref size); return Marshal.PtrToStringUni(buf) ?? ""; }
        finally { Marshal.FreeHGlobal(buf); }
    }

    private static (int vid, int pid, int page, int usage) DeviceInfo(IntPtr h)
    {
        uint size = 32;
        var buf = Marshal.AllocHGlobal(64);
        try
        {
            Marshal.WriteInt32(buf, 32);
            if (Win32.GetRawInputDeviceInfo(h, Win32.RIDI_DEVICEINFO, buf, ref size) == unchecked((uint)-1)) return (0, 0, 0, 0);
            var type = Marshal.ReadInt32(buf, 4);
            if (type != Win32.RIM_TYPEHID) return (0, 0, 0, 0);
            return (Marshal.ReadInt32(buf, 8), Marshal.ReadInt32(buf, 12), (ushort)Marshal.ReadInt16(buf, 20), (ushort)Marshal.ReadInt16(buf, 22));
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    private static string? ProductString(string path)
    {
        try
        {
            using var h = Win32.CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid) return null;
            var buf = new byte[256];
            if (!Win32.HidD_GetProductString(h, buf, buf.Length)) return null;
            var s = Encoding.Unicode.GetString(buf).TrimEnd('\0').Trim();
            return string.IsNullOrWhiteSpace(s) ? null : s;
        }
        catch { return null; }
    }

    // ---------------- XInput ----------------
    public sealed record XInputPad(int Index, string Connection, string Battery);

    public static List<XInputPad> XInputPads()
    {
        var list = new List<XInputPad>();
        try
        {
            for (uint i = 0; i < 4; i++)
            {
                if (Win32.XInputGetState(i, out _) != 0) continue;
                var conn = "—"; var bat = "—";
                if (Win32.XInputGetBatteryInformation(i, 0, out var b) == 0)
                {
                    conn = b.BatteryType == 1 ? Loc.T("Ctrl.Wired") : b.BatteryType is 2 or 3 or 0xFF ? Loc.T("Ctrl.Wireless") : "—";
                    if (b.BatteryType is 2 or 3) bat = b.BatteryLevel switch { 0 => Loc.T("Ctrl.BatEmpty"), 1 => Loc.T("Ctrl.BatLow"), 2 => Loc.T("Ctrl.BatMedium"), _ => Loc.T("Ctrl.BatFull") };
                }
                list.Add(new XInputPad((int)i, conn, bat));
            }
        }
        catch (DllNotFoundException) { }
        return list;
    }

    /// <summary>Misst die Paketrate eines XInput-Controllers (Sticks dabei bewegen). Abtastung ~0,25 ms.</summary>
    public static Task<PollingResult?> MeasureXInputAsync(int index, double seconds, CancellationToken ct) => Task.Run(() =>
    {
        var times = new List<double>();
        Win32.timeBeginPeriod(1);
        var prevThreadPrio = Thread.CurrentThread.Priority;
        Thread.CurrentThread.Priority = ThreadPriority.Highest;
        try
        {
            uint last = 0; var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds && !ct.IsCancellationRequested)
            {
                if (Win32.XInputGetState((uint)index, out var s) != 0) return null;
                if (s.dwPacketNumber != last) { last = s.dwPacketNumber; times.Add(sw.Elapsed.TotalMilliseconds); }
                Thread.SpinWait(400);
            }
        }
        finally { Thread.CurrentThread.Priority = prevThreadPrio; Win32.timeEndPeriod(1); }
        return Analyze($"XInput #{index + 1}", times);
    }, ct);

    public static PollingResult? Analyze(string device, List<double> timesMs)
    {
        if (timesMs.Count < 20) return null;
        var iv = new List<double>();
        for (int i = 1; i < timesMs.Count; i++) { var d = timesMs[i] - timesMs[i - 1]; if (d < 100) iv.Add(d); }
        if (iv.Count < 10) return null;
        var avg = iv.Average();
        var sd = Math.Sqrt(iv.Sum(x => (x - avg) * (x - avg)) / iv.Count);
        var sorted = iv.OrderBy(x => x).ToList();
        return new PollingResult { Device = device, RateHz = 1000 / avg, AvgIntervalMs = avg, JitterMs = sd, P99IntervalMs = sorted[(int)(sorted.Count * 0.99) - 1], Samples = iv.Count };
    }
}

/// <summary>Raw-Input-Empfaenger (unsichtbares Fenster): zaehlt Berichte pro Geraet mit Zeitstempeln.</summary>
public sealed class RawInputMeter : IDisposable
{
    private HwndSource? _src;
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private readonly Dictionary<IntPtr, List<double>> _times = new();
    private bool _running;

    public void Start(bool mouse, bool gamepads)
    {
        Stop();
        _times.Clear();
        _src = new HwndSource(new HwndSourceParameters("ZeroRawInput") { Width = 0, Height = 0, WindowStyle = 0 });
        _src.AddHook(Hook);
        var list = new List<Win32.RAWINPUTDEVICE>();
        if (mouse) list.Add(new Win32.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = Win32.RIDEV_INPUTSINK, hwndTarget = _src.Handle });
        if (gamepads)
        {
            list.Add(new Win32.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 4, dwFlags = Win32.RIDEV_INPUTSINK, hwndTarget = _src.Handle });
            list.Add(new Win32.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 5, dwFlags = Win32.RIDEV_INPUTSINK, hwndTarget = _src.Handle });
        }
        if (!Win32.RegisterRawInputDevices(list.ToArray(), (uint)list.Count, (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>()))
            Log.Warn("RegisterRawInputDevices fehlgeschlagen: " + Marshal.GetLastWin32Error());
        _running = true;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_INPUT && _running)
        {
            uint size = (uint)Marshal.SizeOf<Win32.RAWINPUTHEADER>();
            var buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Win32.GetRawInputData(lParam, Win32.RID_HEADER, buf, ref size, (uint)Marshal.SizeOf<Win32.RAWINPUTHEADER>()) != unchecked((uint)-1))
                {
                    var h = Marshal.PtrToStructure<Win32.RAWINPUTHEADER>(buf);
                    if (!_times.TryGetValue(h.hDevice, out var l)) _times[h.hDevice] = l = new List<double>(4096);
                    l.Add(_sw.Elapsed.TotalMilliseconds);
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        return IntPtr.Zero;
    }

    public Dictionary<IntPtr, List<double>> Results() => _times.ToDictionary(k => k.Key, v => v.Value.ToList());

    public void Stop()
    {
        _running = false;
        if (_src != null)
        {
            try
            {
                var rem = new[]
                {
                    new Win32.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = Win32.RIDEV_REMOVE },
                    new Win32.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 4, dwFlags = Win32.RIDEV_REMOVE },
                    new Win32.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 5, dwFlags = Win32.RIDEV_REMOVE },
                };
                Win32.RegisterRawInputDevices(rem, 3, (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>());
            }
            catch { }
            _src.RemoveHook(Hook);
            _src.Dispose();
            _src = null;
        }
    }

    public void Dispose() => Stop();
}
