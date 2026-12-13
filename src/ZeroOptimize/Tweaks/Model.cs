using ZeroOptimize.Analysis;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Tweaks;

public enum TweakCategory { Wasd, Network, Windows, Fps, Fortnite, Valorant, Gta, OtherGame }
public enum RiskLevel { Low, Medium, High }
public enum Impact { None, Low, Medium, High }
/// <summary>Art der Nutzenaussage: erwartet (technisch begruendet), nicht messbar (Komfort/Latenzgefuehl) oder messbar (per Benchmark pruefbar).</summary>
public enum Evidence { Expected, NotMeasurable, Measurable }
public enum RestartKind { None, AppRestart, Logoff, Reboot, AdapterRestart, GameRestart }
public enum CompatLevel { Compatible, Limited, Incompatible }
public enum RecLevel { Recommended, Optional, NotRecommended }
public enum TweakStatus { NotApplied, Applied, AlreadyOptimal, NotApplicable, Drifted, Partial, Unknown }
public enum RecordStatus { Applied, Reverted, Failed, Drifted, Partial, Forgotten }

public sealed record Compat(CompatLevel Level, LText? Reason = null)
{
    public static readonly Compat Ok = new(CompatLevel.Compatible);
    public static Compat Limited(string de, string en) => new(CompatLevel.Limited, new LText(de, en));
    public static Compat No(string de, string en) => new(CompatLevel.Incompatible, new LText(de, en));
}

public sealed record Recommendation(RecLevel Level, LText Reason, int Score)
{
    public static Recommendation Yes(int score, string de, string en) => new(RecLevel.Recommended, new LText(de, en), score);
    public static Recommendation Opt(int score, string de, string en) => new(RecLevel.Optional, new LText(de, en), score);
    public static Recommendation No(string de, string en) => new(RecLevel.NotRecommended, new LText(de, en), 0);
}

public sealed class TweakDefinition
{
    public string Id { get; init; } = "";
    public TweakCategory Category { get; init; }
    public LText Group { get; init; } = new("Allgemein", "General");
    public LText Name { get; init; }
    public LText Description { get; init; }
    public LText Benefit { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Low;
    public Impact Potential { get; init; } = Impact.Low;
    public Evidence Evidence { get; init; } = Evidence.Expected;
    public RestartKind Restart { get; init; } = RestartKind.None;
    public bool Reversible { get; init; } = true;
    public string[] ConflictsWith { get; init; } = Array.Empty<string>();
    public string? GameKey { get; init; }
    public Func<SystemContext, Compat> Compatibility { get; init; } = _ => Compat.Ok;
    public Func<SystemContext, Recommendation> Recommend { get; init; } = _ => Recommendation.Opt(30, "Optional.", "Optional.");
    /// <summary>Liefert eine Fehlermeldung, wenn der Tweak gerade nicht angewendet werden darf (z. B. Spiel laeuft).</summary>
    public Func<LText?>? Precondition { get; init; }
    public Func<IReadOnlyList<TweakAction>> ActionsFactory { get; init; } = () => Array.Empty<TweakAction>();

    private IReadOnlyList<TweakAction>? _actions;
    public IReadOnlyList<TweakAction> Actions => _actions ??= ActionsFactory();
    public void ResetActions() => _actions = null;
    public bool RequiresAdmin => Actions.Any(a => a.RequiresAdmin);
}

/// <summary>Diagnose-Pruefung ohne Systemaenderung (z. B. Treiberalter, MTU, Bildwiederholrate).</summary>
public sealed class DiagnosticCheck
{
    public string Id { get; init; } = "";
    public TweakCategory Category { get; init; }
    public LText Name { get; init; }
    public Func<SystemContext, Task<CheckResult>> Run { get; init; } = _ => Task.FromResult(CheckResult.Info("—", "—"));
}

public enum CheckSeverity { Ok, Info, Warning, Problem }

public sealed record CheckResult(CheckSeverity Severity, LText Text, LText? ActionLabel = null, Action? Action = null)
{
    public static CheckResult Good(string de, string en) => new(CheckSeverity.Ok, new LText(de, en));
    public static CheckResult Info(string de, string en) => new(CheckSeverity.Info, new LText(de, en));
    public static CheckResult Warn(string de, string en) => new(CheckSeverity.Warning, new LText(de, en));
    public static CheckResult Bad(string de, string en) => new(CheckSeverity.Problem, new LText(de, en));
    public CheckResult With(string de, string en, Action a) => this with { ActionLabel = new LText(de, en), Action = a };
}

// ---------- Persistenz ----------

public sealed class ActionRecord
{
    public string Kind { get; set; } = "";
    public Dictionary<string, string> Params { get; set; } = new();
    public Dictionary<string, string?> Original { get; set; } = new();
    public Dictionary<string, string?> Applied { get; set; } = new();
    public string DescriptionDe { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public string Target { get; set; } = "";
}

public sealed class TweakRecord
{
    public string RecordId { get; set; } = Guid.NewGuid().ToString("N");
    public string TweakId { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string NameEn { get; set; } = "";
    public TweakCategory Category { get; set; }
    public RiskLevel Risk { get; set; }
    public RestartKind Restart { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.Now;
    public DateTime? RevertedAt { get; set; }
    public RecordStatus Status { get; set; } = RecordStatus.Applied;
    public string? BackupDir { get; set; }
    public string? Error { get; set; }
    public string User { get; set; } = "";
    public List<ActionRecord> Actions { get; set; } = new();
    public string Name => Loc.Instance.Language == "en" ? NameEn : NameDe;
}

public sealed class TweakStateFile
{
    public List<TweakRecord> Applied { get; set; } = new();
    public List<TweakRecord> History { get; set; } = new();
    public int FailedTotal { get; set; }
    public int RevertedTotal { get; set; }
}

public sealed class ChangeLogEntry
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string Action { get; set; } = "";
    public string TweakId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Detail { get; set; } = "";
    public string User { get; set; } = "";
}

public sealed record ApplyResult(bool Ok, string? Error = null, bool NeedsElevation = false, RestartKind Restart = RestartKind.None, TweakRecord? Record = null);

public enum RevertIssueKind { Drifted, TargetMissing }
public sealed record RevertIssue(RevertIssueKind Kind, string Description, string Original, string Current);
public sealed record RevertResult(bool Ok, string? Error = null, List<RevertIssue>? Issues = null, bool NeedsElevation = false);
