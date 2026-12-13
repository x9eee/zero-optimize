namespace ZeroOptimize.Tweaks.Actions;

/// <summary>Zustand eines Aenderungsziels (serialisierbar). "__missing" = Ziel existiert nicht (mehr).</summary>
public sealed class ActState : Dictionary<string, string?>
{
    public ActState() : base(StringComparer.Ordinal) { }
    public ActState(IDictionary<string, string?> d) : base(d, StringComparer.Ordinal) { }
    public bool Missing => TryGetValue("__missing", out var m) && m == "1";
    public static ActState MissingState() => new() { ["__missing"] = "1" };
    public string? Get(string k) => TryGetValue(k, out var v) ? v : null;
}

/// <summary>
/// Eine einzelne, symmetrische Systemaenderung: Read() liest den aktuellen Zustand, Write() setzt einen Zustand.
/// Anwenden = Write(Desired()), Rueckgaengig = Write(Original). Dadurch ist jede Aenderung exakt umkehrbar.
/// </summary>
public abstract class TweakAction
{
    public abstract string Kind { get; }
    public Dictionary<string, string> P { get; } = new(StringComparer.Ordinal);
    /// <summary>Eindeutiges Ziel fuer die Konflikterkennung.</summary>
    public abstract string Target { get; }
    public abstract LText Describe();
    public virtual bool RequiresAdmin => false;
    public abstract ActState Read();
    public abstract ActState Desired(ActState current);
    public abstract void Write(ActState state);
    /// <summary>Vergleicht die fachlich relevanten Teile zweier Zustaende.</summary>
    public virtual bool Matches(ActState a, ActState b)
    {
        if (a.Missing || b.Missing) return a.Missing == b.Missing;
        foreach (var k in a.Keys.Union(b.Keys).Where(k => !k.StartsWith("_")))
            if (!string.Equals(a.Get(k), b.Get(k), StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }
    public virtual string Format(ActState s) => s.Missing ? Loc.T("Tweak.Missing")
        : string.Join(", ", s.Where(kv => !kv.Key.StartsWith("_")).Select(kv => kv.Value ?? "—"));
    /// <summary>Zusaetzliche Sicherung vor der Aenderung (z. B. reg export, Dateikopie).</summary>
    public virtual void Backup(string dir) { }
    /// <summary>Aufraeumen nach dem Zuruecksetzen (z. B. selbst erstellten Energieplan loeschen).</summary>
    public virtual void AfterRevert(ActState applied) { }

    protected string Need(string k) => P.TryGetValue(k, out var v) ? v : throw new InvalidOperationException($"Parameter '{k}' fehlt ({Kind}).");
    protected string? Opt(string k) => P.TryGetValue(k, out var v) ? v : null;

    public static TweakAction FromRecord(ActionRecord r)
    {
        TweakAction a = r.Kind switch
        {
            RegistryValueAction.KindName => new RegistryValueAction(),
            SemicolonSettingAction.KindName => new SemicolonSettingAction(),
            TokenListAction.KindName => new TokenListAction(),
            ServiceStartAction.KindName => new ServiceStartAction(),
            PowerSchemeAction.KindName => new PowerSchemeAction(),
            PowerSettingAction.KindName => new PowerSettingAction(),
            MouseAccelAction.KindName => new MouseAccelAction(),
            SpiIntAction.KindName => new SpiIntAction(),
            AccessKeysAction.KindName => new AccessKeysAction(),
            MinAnimateAction.KindName => new MinAnimateAction(),
            DnsAction.KindName => new DnsAction(),
            TcpAutoTuningAction.KindName => new TcpAutoTuningAction(),
            IniValueAction.KindName => new IniValueAction(),
            KeyValueLineAction.KindName => new KeyValueLineAction(),
            QuotedKvAction.KindName => new QuotedKvAction(),
            XmlValueAction.KindName => new XmlValueAction(),
            DisplayRefreshAction.KindName => new DisplayRefreshAction(),
            StartupApprovedAction.KindName => new StartupApprovedAction(),
            _ => throw new NotSupportedException("Unbekannter Aktionstyp: " + r.Kind),
        };
        foreach (var kv in r.Params) a.P[kv.Key] = kv.Value;
        return a;
    }
}
