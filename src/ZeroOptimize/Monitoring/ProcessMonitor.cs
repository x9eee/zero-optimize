using System.Diagnostics;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Monitoring;

public enum ProcStatus { App, Background, System, NotResponding }

public sealed class ProcInfo
{
    public int Pid { get; init; }
    public string Name { get; init; } = "";
    public double CpuPct { get; set; } = double.NaN;
    public long RamBytes { get; set; }
    public double GpuPct { get; set; } = double.NaN;
    public ProcStatus Status { get; set; }
    public string WindowTitle { get; set; } = "";
    public int SessionId { get; init; }
    public bool Protected { get; init; }
    /// <summary>Datentraeger-Durchsatz (Lesen + Schreiben) in Byte/s seit der letzten Messung; NaN beim ersten Messpunkt.</summary>
    public double DiskBps { get; set; } = double.NaN;
    /// <summary>Vollstaendiger Pfad der EXE (leer, wenn Windows den Zugriff verweigert).</summary>
    public string Path { get; set; } = "";
}

/// <summary>Prozessliste mit CPU-, RAM- und GPU-Verbrauch (GPU ueber "GPU Engine"-Indikatoren, soweit verfuegbar).</summary>
public static class ProcessMonitor
{
    private static readonly Dictionary<int, (TimeSpan cpu, DateTime at)> Prev = new();
    private static readonly HashSet<int> Denied = new();
    private static readonly Dictionary<int, (ulong io, DateTime at)> PrevIo = new();
    private static readonly Dictionary<int, (string name, string path)> Paths = new();

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct IO_COUNTERS { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool GetProcessIoCounters(IntPtr h, out IO_COUNTERS c);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);

    /// <summary>Liest IO-Zaehler und EXE-Pfad mit minimalen Rechten (PROCESS_QUERY_LIMITED_INFORMATION).</summary>
    private static void ReadIoAndPath(ProcInfo info, DateTime now)
    {
        var h = OpenProcess(0x1000, false, info.Pid);
        if (h == IntPtr.Zero) return;
        try
        {
            if (Paths.TryGetValue(info.Pid, out var pp) && pp.name == info.Name) info.Path = pp.path;
            else
            {
                var sb = new StringBuilder(1024); var n = sb.Capacity;
                info.Path = QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : "";
                Paths[info.Pid] = (info.Name, info.Path);
            }
            if (GetProcessIoCounters(h, out var c))
            {
                // Nur Lesen/Schreiben zaehlen ("Other" sind Steuerbefehle, kein Datentraeger-Durchsatz)
                var total = c.ReadBytes + c.WriteBytes;
                if (PrevIo.TryGetValue(info.Pid, out var pr) && total >= pr.io)
                {
                    var dt = (now - pr.at).TotalSeconds;
                    if (dt > 0.05) info.DiskBps = (total - pr.io) / dt;
                }
                PrevIo[info.Pid] = (total, now);
            }
        }
        catch { }
        finally { CloseHandle(h); }
    }
    private static readonly object Gate = new();

    /// <summary>Prozesse, die ZERO niemals beendet (System, Sicherheit, Anti-Cheat, Shell).</summary>
    public static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "Secure System", "Memory Compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso",
        "svchost", "fontdrvhost", "dwm", "explorer", "sihost", "ctfmon", "audiodg", "spoolsv", "WUDFHost", "WmiPrvSE", "conhost", "dllhost",
        "taskhostw", "StartMenuExperienceHost", "ShellExperienceHost", "SearchHost", "SearchIndexer", "TextInputHost", "RuntimeBroker", "LockApp",
        "MsMpEng", "NisSrv", "SecurityHealthService", "SecurityHealthSystray", "MpDefenderCoreService", "smartscreen", "MsSense", "SgrmBroker",
        "vgc", "vgtray", "vgk", "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BEServices", "FACEIT", "faceitservice", "EAAntiCheat.GameServiceLauncher",
        "ZeroOptimize", "wlanext", "dasHost", "WindowsInternal.ComposableShell.Experiences.TextInput.InputApp", "ApplicationFrameHost", "SystemSettings",
        "avp", "avgsvc", "AvastSvc", "bdservicehost", "ekrn", "mbamservice", "NortonSecurity", "McAfee", "mfemms",
    };

    public static bool IsProtected(string name, int sessionId) => sessionId == 0 || ProtectedNames.Contains(name);

    public static List<ProcInfo> Sample()
    {
        var windows = new Dictionary<int, (string title, bool hung)>();
        try
        {
            Win32.EnumWindows((h, _) =>
            {
                if (!Win32.IsWindowVisible(h) || Win32.GetWindow(h, 4 /*GW_OWNER*/) != IntPtr.Zero) return true;
                var len = Win32.GetWindowTextLength(h);
                if (len <= 0) return true;
                var sb = new StringBuilder(len + 1);
                Win32.GetWindowText(h, sb, sb.Capacity);
                Win32.GetWindowThreadProcessId(h, out var pid);
                var hung = Win32.IsHungAppWindow(h);
                if (!windows.ContainsKey((int)pid) || hung) windows[(int)pid] = (sb.ToString(), hung);
                return true;
            }, IntPtr.Zero);
        }
        catch { }

        var gpu = LiveMonitor.Instance.Last?.Gpu.PerProcess;
        var list = new List<ProcInfo>();
        var now = DateTime.UtcNow;
        var cores = Environment.ProcessorCount;
        lock (Gate)
        {
            var alive = new HashSet<int>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        var pid = p.Id; alive.Add(pid);
                        int session = 0; try { session = p.SessionId; } catch { }
                        var name = p.ProcessName;
                        var info = new ProcInfo { Pid = pid, Name = name, SessionId = session, Protected = IsProtected(name, session) };
                        try { info.RamBytes = p.WorkingSet64; } catch { }
                        if (pid > 4 && !Denied.Contains(pid))
                        {
                            try
                            {
                                var t = p.TotalProcessorTime;
                                if (Prev.TryGetValue(pid, out var pr))
                                {
                                    var dt = (now - pr.at).TotalMilliseconds;
                                    if (dt > 0) info.CpuPct = Math.Clamp((t - pr.cpu).TotalMilliseconds / dt / cores * 100, 0, 100);
                                }
                                Prev[pid] = (t, now);
                            }
                            catch { Denied.Add(pid); }
                        }
                        if (pid > 4) ReadIoAndPath(info, now);
                        if (gpu != null && gpu.TryGetValue(pid, out var g)) info.GpuPct = g;
                        if (windows.TryGetValue(pid, out var w))
                        {
                            info.WindowTitle = w.title;
                            info.Status = w.hung ? ProcStatus.NotResponding : ProcStatus.App;
                        }
                        else info.Status = session == 0 ? ProcStatus.System : ProcStatus.Background;
                        list.Add(info);
                    }
                    catch { }
                }
            }
            foreach (var k in Prev.Keys.Where(k => !alive.Contains(k)).ToList()) Prev.Remove(k);
            foreach (var k in PrevIo.Keys.Where(k => !alive.Contains(k)).ToList()) PrevIo.Remove(k);
            foreach (var k in Paths.Keys.Where(k => !alive.Contains(k)).ToList()) Paths.Remove(k);
            Denied.RemoveWhere(k => !alive.Contains(k));
        }
        return list;
    }

    public static (bool ok, string message) Terminate(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (IsProtected(p.ProcessName, p.SessionId)) return (false, Loc.T("Proc.Protected"));
            p.Kill();
            Log.Info($"Prozess beendet: {p.ProcessName} ({pid})");
            return (true, "");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }
}
