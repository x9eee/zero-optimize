using System.Windows.Input;
using System.Windows.Media;
using ZeroOptimize.Analysis;
using ZeroOptimize.Tweaks;
using ZeroOptimize.Tweaks.Actions;
using ZeroOptimize.UI;

namespace ZeroOptimize.Views.Pages;

public static class Txt
{
    public static string Risk(RiskLevel r) => Loc.T("Risk." + r);
    public static string Impact(Impact i) => Loc.T("Impact." + i);
    public static string Evidence(Evidence e) => Loc.T("Evidence." + e);
    public static string Restart(RestartKind r) => r == RestartKind.None ? "" : Loc.T("Restart." + r);
    public static string Status(TweakStatus s) => Loc.T("Status." + s);
    public static string Category(TweakCategory c) => Loc.T("Cat." + c);
    public static Brush StatusBrush(TweakStatus s) => UiRes.Brush(s switch
    {
        TweakStatus.Applied => "Brush.Success", TweakStatus.AlreadyOptimal => "Brush.Info", TweakStatus.Drifted or TweakStatus.Partial => "Brush.Warning",
        TweakStatus.NotApplicable => "Brush.Text3", _ => "Brush.Text2",
    });
    public static Brush RecBrush(RecLevel r) => UiRes.Brush(r switch { RecLevel.Recommended => "Brush.Accent", RecLevel.Optional => "Brush.Text2", _ => "Brush.Text3" });
}

/// <summary>Darstellung eines Tweaks inkl. ZERO-INTELLIGENCE-Bewertung (Potenzial, Kompatibilitaet, Risiko, Umkehrbarkeit, Status).</summary>
public sealed class TweakItemVM : Observable
{
    public TweakDefinition Def { get; }
    private TweakStatusInfo? _status;
    private bool _busy;
    public TweakItemVM(TweakDefinition def, TweakStatusInfo? status) { Def = def; _status = status; }

    public TweakStatusInfo? Status { get => _status; set { _status = value; RaiseAll(); } }
    public bool Busy { get => _busy; set { Set(ref _busy, value); Raise(nameof(CanApply)); Raise(nameof(CanRevert)); } }
    public string Id => Def.Id;
    public string Name => Def.Name;
    public string Description => Def.Description;
    public string Benefit => Def.Benefit;
    public string Group => Def.Group;
    public string RiskText => Txt.Risk(Def.Risk);
    public Brush RiskBrush => UiRes.Risk(Def.Risk);
    public string PotentialText => Txt.Impact(Def.Potential);
    public string EvidenceText => Txt.Evidence(Def.Evidence);
    public string RestartText => Txt.Restart(Def.Restart);
    public bool HasRestart => Def.Restart != RestartKind.None;
    public bool NeedsAdmin => Def.RequiresAdmin;
    public string ReversibleText => Def.Reversible ? Loc.T("Rev.Full") : Loc.T("Rev.None");
    public TweakStatus State => _status?.Status ?? TweakStatus.Unknown;
    public string StatusText => _status == null ? Loc.T("Status.Checking") : Txt.Status(State);
    public Brush StatusBrush => Txt.StatusBrush(State);
    public string CompatText => _status == null ? "" : Loc.T("Compat." + _status.Compat.Level) + (_status.Compat.Reason is { } r && !string.IsNullOrEmpty(r.De) ? " - " + r : "");
    public Brush CompatBrush => UiRes.Brush(_status?.Compat.Level switch { CompatLevel.Incompatible => "Brush.Danger", CompatLevel.Limited => "Brush.Warning", _ => "Brush.Success" });
    public string RecText => _status == null ? "" : Loc.T("Rec." + _status.Rec.Level);
    public string CategoryText => Txt.Category(Def.Category);
    public string CompatShort => _status == null ? "" : Loc.T("Compat." + _status.Compat.Level);
    public string RecReason => _status?.Rec.Reason.ToString() ?? "";
    public Brush RecBrush => Txt.RecBrush(_status?.Rec.Level ?? RecLevel.Optional);
    public bool IsRecommended => _status?.Rec.Level == RecLevel.Recommended && State == TweakStatus.NotApplied;
    public string CurrentText => string.IsNullOrEmpty(_status?.Current) ? "" : Loc.T("Tweak.Current") + ": " + _status!.Current;
    public bool IsApplied => State is TweakStatus.Applied or TweakStatus.Drifted or TweakStatus.Partial;
    public bool CanApply => !_busy && State is TweakStatus.NotApplied or TweakStatus.Unknown;
    public bool CanRevert => !_busy && IsApplied;
    public bool HighRiskLocked => Def.Risk == RiskLevel.High && Auth.AuthService.Current?.CanApplyHighRisk != true;
    public int Potential => Def.Potential switch { Impact.High => 85, Impact.Medium => 60, Impact.Low => 30, _ => 10 };
    public ICommand ApplyCommand => new RelayCommand(async () => await TweakUi.ApplyAsync(this));
    public ICommand RevertCommand => new RelayCommand(async () =>
    {
        var rec = TweakEngine.Instance.RecordFor(Def.Id);
        if (rec != null) { Busy = true; try { await TweakUi.RevertAsync(rec); } finally { Busy = false; } }
    });
    public ICommand DetailsCommand => new RelayCommand(() => ZeroDialog.Info(Name, Description + "\n\n" + Loc.T("Tweak.Benefit") + ": " + Benefit,
        Def.Actions.Select(a => a.Describe().ToString()).Prepend(Loc.T("Tweak.Changes") + ":")));
}

public sealed class CheckItemVM : Observable
{
    private CheckResult? _r; private bool _busy = true;
    public DiagnosticCheck Check { get; }
    public CheckItemVM(DiagnosticCheck c) { Check = c; }
    public string Name => Check.Name;
    public bool Busy { get => _busy; set => Set(ref _busy, value); }
    public CheckResult? Result { get => _r; set { _r = value; Busy = false; RaiseAll(); } }
    public string Text => _r?.Text.ToString() ?? Loc.T("Status.Checking");
    public Brush Brush => _r == null ? UiRes.Brush("Brush.Text3") : UiRes.Severity(_r.Severity);
    public bool HasAction => _r?.Action != null;
    public string ActionLabel => _r?.ActionLabel?.ToString() ?? "";
    public ICommand ActionCommand => new RelayCommand(() => _r?.Action?.Invoke());
    public async Task RunAsync(SystemContext ctx)
    {
        Busy = true; Raise(nameof(Text));
        try { Result = await Check.Run(ctx); }
        catch (Exception ex) { Result = CheckResult.Info("Prüfung nicht möglich: " + ex.Message, "Check not possible: " + ex.Message); }
    }
}

/// <summary>Gemeinsame UI-Logik fuer Anwenden/Zuruecksetzen inkl. Sicherheitsabfragen.</summary>
public static class TweakUi
{
    private static async Task<SystemContext> Ctx() => SystemContext.Current ?? await SystemContext.BuildAsync();

    private static bool IsMajor(IReadOnlyCollection<TweakDefinition> defs) =>
        defs.Count >= 3 || defs.Any(d => d.Risk != RiskLevel.Low || d.Restart == RestartKind.Reboot);

    private static async Task MaybeRestorePoint(bool major, bool userWants)
    {
        var p = AppSettings.Current.RestorePoints;
        if (!userWants || p == RestorePointPolicy.Never || (p == RestorePointPolicy.MajorChanges && !major) || !Elevation.IsElevated) return;
        Notifier.Show(Loc.T("Restore.Creating"));
        var r = await RestorePointService.CreateAsync("ZERO OPTIMIZE " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        if (r.Ok) Notifier.Success(Loc.T(r.MessageKey)); else Notifier.Warn(Loc.T(r.MessageKey));
    }

    public static async Task<bool> ApplyAsync(TweakItemVM vm)
    {
        vm.Busy = true;
        try { return await ApplyManyAsync(new[] { vm.Def }, single: true); }
        finally { vm.Busy = false; }
    }

    /// <param name="preconfirmedRestorePoint">Gesetzt, wenn der Aufrufer die Aenderungen bereits selbst bestaetigen liess (z. B. Hintergrund-Optimierer);
    /// der Wert entscheidet dann ueber den Wiederherstellungspunkt.</param>
    public static async Task<bool> ApplyManyAsync(IReadOnlyCollection<TweakDefinition> defs, bool single = false, bool? preconfirmedRestorePoint = null)
    {
        if (defs.Count == 0) return false;
        var session = Auth.AuthService.Current;
        var locked = defs.Where(d => d.Risk == RiskLevel.High && session?.CanApplyHighRisk != true).ToList();
        if (locked.Count > 0) { ZeroDialog.Info(Loc.T("Tweak.AdminOnlyTitle"), Loc.T("Tweak.Err.AdminOnly")); return false; }
        if (!Elevation.IsElevated && defs.Any(d => d.RequiresAdmin))
        {
            MainWindow.RequestElevation("tweak");
            return false;
        }
        var major = IsMajor(defs);
        var wantRp = preconfirmedRestorePoint ?? true;
        if (major && AppSettings.Current.ConfirmMajorChanges && preconfirmedRestorePoint == null)
        {
            var details = defs.SelectMany(d => d.Actions.Select(a => $"{d.Name}: {a.Describe()}")).ToList();
            var restartNote = defs.Any(d => d.Restart == RestartKind.Reboot) ? " " + Loc.T("Tweak.RebootNote") : "";
            var rpText = Elevation.IsElevated && AppSettings.Current.RestorePoints != RestorePointPolicy.Never ? Loc.T("Restore.Checkbox") : null;
            var r = ZeroDialog.Confirm(Loc.T("Tweak.ConfirmTitle"), Loc.F("Tweak.ConfirmText", defs.Count) + restartNote, details, Loc.T("Tweak.Apply"), null, rpText, true);
            if (!r.Ok) return false;
            wantRp = r.Checked;
        }
        await MaybeRestorePoint(major, wantRp);
        var ctx = await Ctx();
        int ok = 0; var errors = new List<string>(); var restart = RestartKind.None; var needElev = false;
        foreach (var d in defs)
        {
            var res = await TweakEngine.Instance.ApplyAsync(d, ctx);
            if (res.Ok) { ok++; if (res.Restart > restart) restart = res.Restart; }
            else { errors.Add($"{d.Name}: {Loc.T(res.Error ?? "")}"); needElev |= res.NeedsElevation; }
        }
        if (ok > 0) Notifier.Success(single ? Loc.F("Tweak.AppliedOne", defs.First().Name.ToString()) : Loc.F("Tweak.AppliedMany", ok));
        if (restart != RestartKind.None) Notifier.Show(Txt.Restart(restart) + " - " + Loc.T("Tweak.RestartHint"), ToastKind.Warning);
        if (errors.Count > 0)
        {
            if (needElev) MainWindow.RequestElevation("tweak");
            else ZeroDialog.Info(Loc.T("Tweak.ErrorsTitle"), Loc.T("Tweak.ErrorsText"), errors);
        }
        return errors.Count == 0;
    }

    public static async Task<bool> RevertAsync(TweakRecord rec)
    {
        var res = await TweakEngine.Instance.RevertAsync(rec.RecordId, force: false);
        if (res.NeedsElevation) { MainWindow.RequestElevation("remove"); return false; }
        if (!res.Ok && res.Error == "Tweak.Err.Drift" && res.Issues != null)
        {
            var details = res.Issues.Select(i => $"{(i.Kind == RevertIssueKind.TargetMissing ? Loc.T("Revert.Missing") : Loc.T("Revert.Drifted"))}: {i.Description} — {Loc.T("Revert.Original")}: {i.Original} · {Loc.T("Revert.Now")}: {i.Current}");
            var choice = ZeroDialog.Choice(Loc.T("Revert.DriftTitle"), Loc.T("Revert.DriftText"), details, Loc.T("Revert.Force"), Loc.T("Revert.Forget"), Loc.T("Common.Cancel"));
            if (choice == 0) res = await TweakEngine.Instance.RevertAsync(rec.RecordId, force: true);
            else if (choice == 1) { TweakEngine.Instance.Forget(rec.RecordId); Notifier.Show(Loc.T("Revert.Forgotten")); return true; }
            else return false;
        }
        if (res.Ok)
        {
            Notifier.Success(Loc.F("Revert.Done", rec.Name));
            if (rec.Restart != RestartKind.None) Notifier.Show(Txt.Restart(rec.Restart) + " - " + Loc.T("Tweak.RestartHint"), ToastKind.Warning);
            if (!string.IsNullOrEmpty(res.Error)) Notifier.Warn(res.Error);
            return true;
        }
        ZeroDialog.Error(Loc.T("Revert.FailedTitle"), Loc.T(res.Error ?? "Common.UnexpectedError"));
        return false;
    }

    public static async Task RevertManyAsync(IReadOnlyCollection<TweakRecord> recs)
    {
        if (recs.Count == 0) return;
        if (!ZeroDialog.Confirm(Loc.T("Revert.AllTitle"), Loc.F("Revert.AllText", recs.Count), recs.Select(r => r.Name), Loc.T("Revert.AllButton")).Ok) return;
        if (!Elevation.IsElevated && recs.Any(r => r.Actions.Any(a => TweakAction.FromRecord(a).RequiresAdmin))) { MainWindow.RequestElevation("remove"); return; }
        foreach (var r in recs.ToList()) await RevertAsync(r);
    }
}
