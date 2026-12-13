using System.Runtime.InteropServices;
using ZeroOptimize.Core.Native;

namespace ZeroOptimize.Tweaks.Actions;

/// <summary>Zugriff auf Energieplaene ueber die offizielle powrprof-API (sprachunabhaengig).</summary>
public static class PowerApi
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid PowerSaver = new("a1841308-3541-4fab-bc81-f71556f20b4a");
    public static readonly Guid UltimateTemplate = new("e9a42b02-d5df-448d-aa00-03f14749eb61");

    public static readonly Guid SubUsb = new("2a737441-1930-4402-8d77-b2bebba308a3");
    public static readonly Guid UsbSelectiveSuspend = new("48e6b7a6-50f5-4782-a5d4-53bb8f07e226");
    public static readonly Guid SubPci = new("501a4d13-42af-4429-9fd1-a8218c268e20");
    public static readonly Guid PciAspm = new("ee12f906-d277-404b-b6da-e5fa1a576df5");
    public static readonly Guid SubWireless = new("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1");
    public static readonly Guid WirelessPowerSave = new("12bbebe6-58d6-4636-95bb-3217ef867c1a");
    public static readonly Guid SubDisk = new("0012ee47-9041-4b5d-9b77-535fba8b1442");
    public static readonly Guid DiskIdle = new("6738e2c4-e8a5-4a42-b16a-e040e769756e");
    public static readonly Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    public static readonly Guid ProcThrottleMin = new("893dee8e-2bef-41e0-89c6-b55d0929964c");
    public static readonly Guid CoreParkingMinCores = new("0cc5b647-c1df-4637-891a-dec35c318583");

    public static Guid Active()
    {
        if (Win32.PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return Guid.Empty;
        try { return Marshal.PtrToStructure<Guid>(p); } finally { Win32.LocalFree(p); }
    }

    public static List<Guid> Schemes()
    {
        var list = new List<Guid>();
        for (uint i = 0; ; i++)
        {
            uint size = 16; var buf = new byte[16];
            if (Win32.PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16 /*ACCESS_SCHEME*/, i, buf, ref size) != 0) break;
            list.Add(new Guid(buf));
        }
        return list;
    }

    public static string Name(Guid g)
    {
        try
        {
            uint size = 0;
            Win32.PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, null, ref size);
            if (size == 0) return g.ToString();
            var buf = new byte[size];
            if (Win32.PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, buf, ref size) != 0) return g.ToString();
            return Encoding.Unicode.GetString(buf).TrimEnd('\0');
        }
        catch { return g.ToString(); }
    }

    public static bool Set(Guid g) => Win32.PowerSetActiveScheme(IntPtr.Zero, ref g) == 0;

    public static Guid? Duplicate(Guid source)
    {
        if (Win32.PowerDuplicateScheme(IntPtr.Zero, ref source, out var p) != 0) return null;
        try { return Marshal.PtrToStructure<Guid>(p); } finally { Win32.LocalFree(p); }
    }

    public static (uint? ac, uint? dc) Read(Guid scheme, Guid sub, Guid setting)
    {
        uint? ac = null, dc = null;
        if (Win32.PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out var a) == 0) ac = a;
        if (Win32.PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out var d) == 0) dc = d;
        return (ac, dc);
    }
}

/// <summary>Aktiven Energieplan umschalten (Hoechstleistung / Ultimative Leistung). Eigens erstellte Plaene werden beim Zuruecksetzen geloescht.</summary>
public sealed class PowerSchemeAction : TweakAction
{
    public const string KindName = "powerscheme";
    public override string Kind => KindName;
    public PowerSchemeAction() { }
    public PowerSchemeAction(string target) { P["target"] = target; }
    public override string Target => "power:scheme";
    public override LText Describe() => Need("target") == "ultimate"
        ? new("Energieplan: Ultimative Leistung", "Power plan: Ultimate Performance")
        : new("Energieplan: Höchstleistung", "Power plan: High performance");

    public override ActState Read()
    {
        var a = PowerApi.Active();
        return new ActState { ["scheme"] = a.ToString(), ["_name"] = PowerApi.Name(a) };
    }

    public override ActState Desired(ActState c)
    {
        if (Need("target") == "high") return new ActState { ["scheme"] = PowerApi.HighPerformance.ToString() };
        // Ultimative Leistung: vorhandenen Plan mit gleichem Namen wie die Vorlage wiederverwenden
        var tmplName = PowerApi.Name(PowerApi.UltimateTemplate);
        var existing = PowerApi.Schemes().FirstOrDefault(g => g == PowerApi.UltimateTemplate || PowerApi.Name(g) == tmplName);
        return new ActState { ["scheme"] = existing == Guid.Empty ? "create-ultimate" : existing.ToString() };
    }

    public override bool Matches(ActState a, ActState b) =>
        b.Get("scheme") == "create-ultimate" ? a.Get("_name") == PowerApi.Name(PowerApi.UltimateTemplate) : string.Equals(a.Get("scheme"), b.Get("scheme"), StringComparison.OrdinalIgnoreCase);

    public override void Write(ActState s)
    {
        var target = s.Get("scheme") ?? "";
        Guid g;
        if (target == "create-ultimate")
        {
            g = PowerApi.Duplicate(PowerApi.UltimateTemplate) ?? throw new IOException(Loc.T("Power.NoUltimate"));
            P["created"] = g.ToString();
        }
        else
        {
            g = Guid.Parse(target);
            if (g == PowerApi.HighPerformance && !PowerApi.Schemes().Contains(g))
            {
                var dup = PowerApi.Duplicate(PowerApi.HighPerformance) ?? throw new IOException(Loc.T("Power.NoHigh"));
                P["created"] = dup.ToString();
                g = dup;
            }
        }
        if (!PowerApi.Set(g)) throw new IOException("PowerSetActiveScheme fehlgeschlagen");
    }

    public override void AfterRevert(ActState applied)
    {
        if (Opt("created") is { } c && Guid.TryParse(c, out var g) && PowerApi.Active() != g)
        {
            Win32.PowerDeleteScheme(IntPtr.Zero, ref g);
            Log.Info("Von ZERO erstellter Energieplan entfernt: " + g);
        }
    }

    public override string Format(ActState s) => s.Get("_name") ?? (s.Get("scheme") == "create-ultimate" ? "Ultimate" : s.Get("scheme") ?? "");
}

/// <summary>Einzelne Energieoption im aktiven Plan (AC/DC-Index), z. B. USB-Energiesparmodus.</summary>
public sealed class PowerSettingAction : TweakAction
{
    public const string KindName = "powersetting";
    public override string Kind => KindName;
    public PowerSettingAction() { }
    public PowerSettingAction(Guid sub, Guid setting, uint ac, uint? dc, string labelDe, string labelEn)
    {
        P["sub"] = sub.ToString(); P["setting"] = setting.ToString(); P["ac"] = ac.ToString();
        if (dc.HasValue) P["dc"] = dc.Value.ToString();
        P["labelDe"] = labelDe; P["labelEn"] = labelEn;
    }
    public override string Target => "power:" + Need("setting");
    public override LText Describe() => new(Need("labelDe"), Need("labelEn"));

    public override ActState Read()
    {
        var scheme = PowerApi.Active();
        var (ac, dc) = PowerApi.Read(scheme, Guid.Parse(Need("sub")), Guid.Parse(Need("setting")));
        if (ac == null) return ActState.MissingState();
        return new ActState { ["ac"] = ac.ToString(), ["dc"] = dc?.ToString(), ["_scheme"] = scheme.ToString() };
    }

    public override ActState Desired(ActState c) => new() { ["ac"] = Need("ac"), ["dc"] = Opt("dc") ?? c.Get("dc"), ["_scheme"] = c.Get("_scheme") };
    public override bool Matches(ActState a, ActState b) => a.Missing == b.Missing && a.Get("ac") == b.Get("ac") && (Opt("dc") == null || a.Get("dc") == b.Get("dc"));

    public override void Write(ActState s)
    {
        var scheme = Guid.TryParse(s.Get("_scheme"), out var g) ? g : PowerApi.Active();
        var sub = Guid.Parse(Need("sub")); var set = Guid.Parse(Need("setting"));
        if (uint.TryParse(s.Get("ac"), out var ac) && Win32.PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, ac) != 0)
            throw new UnauthorizedAccessException(Loc.T("Tweak.NeedsAdmin"));
        if (uint.TryParse(s.Get("dc"), out var dc)) Win32.PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, dc);
        if (scheme == PowerApi.Active()) PowerApi.Set(scheme);
    }

    public override string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing") : $"AC {s.Get("ac")} / DC {s.Get("dc") ?? "—"}";
}
