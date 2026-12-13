using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Tweaks.Actions;

/// <summary>Mausbeschleunigung ("Zeigerbeschleunigung verbessern") ueber SystemParametersInfo - sofort wirksam.</summary>
public sealed class MouseAccelAction : TweakAction
{
    public const string KindName = "spimouse";
    public override string Kind => KindName;
    public override string Target => "spi:mouse";
    public override LText Describe() => new("Zeigerbeschleunigung: aus (0,0,0)", "Pointer acceleration: off (0,0,0)");

    public override ActState Read()
    {
        var v = new int[3];
        Win32.SystemParametersInfo(Win32.SPI_GETMOUSE, 0, v, 0);
        return new ActState { ["speed"] = v[2].ToString(), ["t1"] = v[0].ToString(), ["t2"] = v[1].ToString() };
    }
    public override ActState Desired(ActState c) => new() { ["speed"] = "0", ["t1"] = "0", ["t2"] = "0" };
    public override bool Matches(ActState a, ActState b) => a.Get("speed") == b.Get("speed");
    public override void Write(ActState s)
    {
        var v = new[] { int.Parse(s.Get("t1") ?? "6"), int.Parse(s.Get("t2") ?? "10"), int.Parse(s.Get("speed") ?? "1") };
        if (!Win32.SystemParametersInfo(Win32.SPI_SETMOUSE, 0, v, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE))
            throw new IOException("SPI_SETMOUSE fehlgeschlagen: " + Marshal.GetLastWin32Error());
    }
    public override string Format(ActState s) => s.Get("speed") == "0" ? Loc.T("Common.Off") : Loc.T("Common.On");
}

/// <summary>Ganzzahl-Einstellungen per SystemParametersInfo (Mausgeschwindigkeit, Tastaturverzoegerung/-rate).</summary>
public sealed class SpiIntAction : TweakAction
{
    public const string KindName = "spiint";
    public override string Kind => KindName;
    public SpiIntAction() { }
    public SpiIntAction(string setting, int value) { P["setting"] = setting; P["value"] = value.ToString(); }

    private (uint get, uint set) Codes => Need("setting") switch
    {
        "mouseSpeed" => (Win32.SPI_GETMOUSESPEED, Win32.SPI_SETMOUSESPEED),
        "kbDelay" => (Win32.SPI_GETKEYBOARDDELAY, Win32.SPI_SETKEYBOARDDELAY),
        "kbSpeed" => (Win32.SPI_GETKEYBOARDSPEED, Win32.SPI_SETKEYBOARDSPEED),
        _ => throw new NotSupportedException(Need("setting")),
    };
    public override string Target => "spi:" + Need("setting");
    public override LText Describe() => Need("setting") switch
    {
        "mouseSpeed" => new($"Zeigergeschwindigkeit = {Need("value")}/20", $"Pointer speed = {Need("value")}/20"),
        "kbDelay" => new($"Tastatur-Wiederholverzögerung = {Need("value")} (0 = kürzeste)", $"Keyboard repeat delay = {Need("value")} (0 = shortest)"),
        _ => new($"Tastatur-Wiederholrate = {Need("value")} (31 = schnellste)", $"Keyboard repeat rate = {Need("value")} (31 = fastest)"),
    };

    public override ActState Read()
    {
        int v = 0;
        Win32.SystemParametersInfo(Codes.get, 0, ref v, 0);
        return new ActState { ["value"] = v.ToString() };
    }
    public override ActState Desired(ActState c) => new() { ["value"] = Need("value") };
    public override void Write(ActState s)
    {
        var v = int.Parse(s.Get("value") ?? "0");
        bool ok = Need("setting") == "mouseSpeed"
            ? Win32.SystemParametersInfo(Codes.set, 0, new IntPtr(v), Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE)
            : Win32.SystemParametersInfo(Codes.set, (uint)v, IntPtr.Zero, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE);
        if (!ok) throw new IOException("SystemParametersInfo fehlgeschlagen: " + Marshal.GetLastWin32Error());
    }
}

/// <summary>Tastenkuerzel fuer Einrastfunktion/Anschlagverzoegerung/Statusanzeige (5x Shift etc.) deaktivieren.</summary>
public sealed class AccessKeysAction : TweakAction
{
    public const string KindName = "spiaccess";
    public override string Kind => KindName;
    public AccessKeysAction() { }
    public AccessKeysAction(string which) { P["which"] = which; }
    private const uint HotkeyActive = 0x4;
    public override string Target => "spi:access:" + Need("which");
    public override LText Describe() => Need("which") switch
    {
        "sticky" => new("Einrastfunktion: Tastenkürzel (5x Umschalt) aus", "Sticky Keys: shortcut (5x Shift) off"),
        "filter" => new("Anschlagverzögerung: Tastenkürzel (Umschalt rechts 8 s) aus", "Filter Keys: shortcut (right Shift 8 s) off"),
        _ => new("Statusanzeige: Tastenkürzel (NumLock 5 s) aus", "Toggle Keys: shortcut (NumLock 5 s) off"),
    };

    public override ActState Read()
    {
        uint flags = 0;
        switch (Need("which"))
        {
            case "sticky": { var s = new Win32.STICKYKEYS { cbSize = 8 }; Win32.SystemParametersInfo(Win32.SPI_GETSTICKYKEYS, 8, ref s, 0); flags = s.dwFlags; break; }
            case "filter": { var f = new Win32.FILTERKEYS { cbSize = 24 }; Win32.SystemParametersInfo(Win32.SPI_GETFILTERKEYS, 24, ref f, 0); flags = f.dwFlags; break; }
            default: { var t = new Win32.TOGGLEKEYS { cbSize = 8 }; Win32.SystemParametersInfo(Win32.SPI_GETTOGGLEKEYS, 8, ref t, 0); flags = t.dwFlags; break; }
        }
        return new ActState { ["hotkey"] = (flags & HotkeyActive) != 0 ? "1" : "0", ["_flags"] = flags.ToString() };
    }
    public override ActState Desired(ActState c) => new() { ["hotkey"] = "0" };
    public override bool Matches(ActState a, ActState b) => a.Get("hotkey") == b.Get("hotkey");

    public override void Write(ActState st)
    {
        var on = st.Get("hotkey") == "1";
        const uint ini = Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE;
        switch (Need("which"))
        {
            case "sticky":
            {
                var s = new Win32.STICKYKEYS { cbSize = 8 }; Win32.SystemParametersInfo(Win32.SPI_GETSTICKYKEYS, 8, ref s, 0);
                s.dwFlags = on ? s.dwFlags | HotkeyActive : s.dwFlags & ~HotkeyActive;
                if (!Win32.SystemParametersInfo(Win32.SPI_SETSTICKYKEYS, 8, ref s, ini)) throw new IOException("SPI_SETSTICKYKEYS");
                break;
            }
            case "filter":
            {
                var f = new Win32.FILTERKEYS { cbSize = 24 }; Win32.SystemParametersInfo(Win32.SPI_GETFILTERKEYS, 24, ref f, 0);
                f.dwFlags = on ? f.dwFlags | HotkeyActive : f.dwFlags & ~HotkeyActive;
                if (!Win32.SystemParametersInfo(Win32.SPI_SETFILTERKEYS, 24, ref f, ini)) throw new IOException("SPI_SETFILTERKEYS");
                break;
            }
            default:
            {
                var t = new Win32.TOGGLEKEYS { cbSize = 8 }; Win32.SystemParametersInfo(Win32.SPI_GETTOGGLEKEYS, 8, ref t, 0);
                t.dwFlags = on ? t.dwFlags | HotkeyActive : t.dwFlags & ~HotkeyActive;
                if (!Win32.SystemParametersInfo(Win32.SPI_SETTOGGLEKEYS, 8, ref t, ini)) throw new IOException("SPI_SETTOGGLEKEYS");
                break;
            }
        }
    }
    public override string Format(ActState s) => s.Get("hotkey") == "1" ? Loc.T("Common.Active") : Loc.T("Common.Inactive");
}

/// <summary>Fensteranimationen beim Minimieren/Maximieren (ANIMATIONINFO).</summary>
public sealed class MinAnimateAction : TweakAction
{
    public const string KindName = "spianim";
    public override string Kind => KindName;
    public override string Target => "spi:minanimate";
    public override LText Describe() => new("Fensteranimation beim Minimieren/Maximieren: aus", "Window minimize/maximize animation: off");
    public override ActState Read()
    {
        var a = new Win32.ANIMATIONINFO { cbSize = 8 };
        Win32.SystemParametersInfo(Win32.SPI_GETANIMATION, 8, ref a, 0);
        return new ActState { ["anim"] = a.iMinAnimate != 0 ? "1" : "0" };
    }
    public override ActState Desired(ActState c) => new() { ["anim"] = "0" };
    public override void Write(ActState s)
    {
        var a = new Win32.ANIMATIONINFO { cbSize = 8, iMinAnimate = s.Get("anim") == "1" ? 1 : 0 };
        if (!Win32.SystemParametersInfo(Win32.SPI_SETANIMATION, 8, ref a, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE)) throw new IOException("SPI_SETANIMATION");
    }
    public override string Format(ActState s) => s.Get("anim") == "1" ? Loc.T("Common.On") : Loc.T("Common.Off");
}

/// <summary>Starttyp eines Windows-Dienstes (ueber den Dienststeuerungs-Manager, sc.exe). Nie fuer Sicherheitsdienste.</summary>
public sealed class ServiceStartAction : TweakAction
{
    public const string KindName = "service";
    public override string Kind => KindName;
    public ServiceStartAction() { }
    public ServiceStartAction(string service, string start, bool stopNow) { P["service"] = service; P["start"] = start; P["stop"] = stopNow ? "1" : "0"; }
    public override string Target => "svc:" + Need("service").ToLowerInvariant();
    public override bool RequiresAdmin => true;
    public override LText Describe() => new($"Dienst {Need("service")}: Starttyp = {StartName(Need("start"), true)}", $"Service {Need("service")}: start type = {StartName(Need("start"), false)}");

    private static string StartName(string s, bool de) => s switch
    {
        "auto" => de ? "Automatisch" : "Automatic",
        "delayed-auto" => de ? "Automatisch (verzögert)" : "Automatic (delayed)",
        "demand" => de ? "Manuell" : "Manual",
        "disabled" => de ? "Deaktiviert" : "Disabled",
        _ => s,
    };

    public override ActState Read()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Need("service"));
        if (k?.GetValue("Start") == null) return ActState.MissingState();
        var start = Convert.ToInt32(k.GetValue("Start"));
        var delayed = Convert.ToInt32(k.GetValue("DelayedAutostart") ?? 0) == 1;
        var name = start switch { 2 => delayed ? "delayed-auto" : "auto", 3 => "demand", 4 => "disabled", _ => "system" };
        var running = "0";
        try { using var sc = new ServiceController(Need("service")); running = sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending ? "1" : "0"; } catch { }
        return new ActState { ["start"] = name, ["_running"] = running };
    }

    public override ActState Desired(ActState c) => new() { ["start"] = Need("start"), ["_running"] = Opt("stop") == "1" ? "0" : c.Get("_running") };
    public override bool Matches(ActState a, ActState b) => a.Missing == b.Missing && a.Get("start") == b.Get("start");

    public override void Write(ActState s)
    {
        if (!SafetyGuard.ServiceAllowed(Need("service"))) throw new UnauthorizedAccessException(Loc.T("Safety.ProtectedService"));
        var start = s.Get("start") ?? "demand";
        if (start == "system") return;
        var r = Shell.Run(Path.Combine(Shell.System32, "sc.exe"), $"config \"{Need("service")}\" start= {start}");
        if (!r.Ok) throw new IOException($"sc config: {r.Output.Trim()} {r.Error.Trim()}");
        try
        {
            using var sc = new ServiceController(Need("service"));
            if (s.Get("_running") == "0" && sc.Status == ServiceControllerStatus.Running && sc.CanStop && !sc.DependentServices.Any(d => d.Status == ServiceControllerStatus.Running))
            { sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); }
            else if (s.Get("_running") == "1" && sc.Status == ServiceControllerStatus.Stopped && start != "disabled")
            { sc.Start(); sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15)); }
        }
        catch (Exception ex) { Log.Warn($"Dienststatus {Need("service")} nicht geaendert: {ex.Message}"); }
    }

    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : StartName(s.Get("start") ?? "", Loc.Instance.Language == "de");
    public override void Backup(string dir) => Reg.Export("HKLM", @"SYSTEM\CurrentControlSet\Services\" + Need("service"), dir, "svc");
}
