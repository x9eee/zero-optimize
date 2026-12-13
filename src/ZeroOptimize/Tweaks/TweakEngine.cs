using ZeroOptimize.Analysis;
using ZeroOptimize.Auth;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Tweaks;

public sealed record TweakCounts(int Available, int Applied, int Disabled, int Failed, int Reverted);

public sealed class TweakStatusInfo
{
    public TweakStatus Status { get; init; }
    public Compat Compat { get; init; } = Compat.Ok;
    public Recommendation Rec { get; init; } = Recommendation.Opt(0, "", "");
    public string Current { get; init; } = "";
    public TweakRecord? Record { get; init; }
}

/// <summary>
/// Tweak-Engine: dokumentiert jede Aenderung VOR der Anwendung (Journal), sichert Originalwerte und Registry-Exporte,
/// erkennt Konflikte, rollt bei Fehlern automatisch zurueck und stellt Originalzustaende zuverlaessig wieder her.
/// Extern veraenderte Einstellungen werden erkannt; dann wird gewarnt statt blind zurueckzuschreiben.
/// </summary>
public sealed class TweakEngine
{
    public static TweakEngine Instance { get; } = new();
    public event Action? Changed;

    private TweakStateFile _state = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<TweakDefinition> _defs = new();
    private List<DiagnosticCheck> _checks = new();
    private readonly Dictionary<string, TweakStatusInfo> _status = new();
    private readonly object _statusGate = new();

    public IReadOnlyList<TweakDefinition> Definitions => _defs;
    public IReadOnlyList<DiagnosticCheck> Checks => _checks;
    public IReadOnlyList<TweakRecord> Applied => _state.Applied;
    public IReadOnlyList<TweakRecord> History => _state.History;

    public void Load()
    {
        _state = JsonStore.Load(AppPaths.TweakStateFile, () => new TweakStateFile());
        if (File.Exists(AppPaths.JournalFile))
        {
            var rec = JsonStore.Load<TweakRecord?>(AppPaths.JournalFile, () => null);
            if (rec != null && _state.Applied.All(r => r.RecordId != rec.RecordId))
            {
                rec.Status = RecordStatus.Partial;
                rec.Error = "Unterbrochene Anwendung erkannt (z. B. Absturz/Stromausfall). Originalwerte sind gesichert.";
                _state.Applied.Add(rec);
                Log.Warn($"Unterbrochener Tweak wiederhergestellt: {rec.TweakId}");
                Save();
            }
            try { File.Delete(AppPaths.JournalFile); } catch { }
        }
        Log.Info($"Tweak-Status geladen: {_state.Applied.Count} aktiv, {_state.History.Count} im Verlauf.");
    }

    private void Save() => JsonStore.Save(AppPaths.TweakStateFile, _state);

    public void Rebuild(SystemContext ctx)
    {
        try
        {
            _defs = Catalog.TweakCatalog.Build(ctx);
            _checks = Catalog.TweakCatalog.BuildChecks(ctx);
            lock (_statusGate) _status.Clear();
            Log.Info($"Tweak-Katalog: {_defs.Count} Tweaks, {_checks.Count} Pruefungen.");
        }
        catch (Exception ex) { Log.Error("Tweak-Katalog konnte nicht erstellt werden", ex); }
        Changed?.Invoke();
    }

    public IEnumerable<TweakDefinition> InCategory(TweakCategory c) => _defs.Where(d => d.Category == c);
    public TweakDefinition? Find(string id) => _defs.FirstOrDefault(d => d.Id == id);
    public TweakRecord? RecordFor(string tweakId) => _state.Applied.FirstOrDefault(r => r.TweakId == tweakId);

    public TweakStatusInfo? CachedStatus(string id) { lock (_statusGate) return _status.GetValueOrDefault(id); }

    /// <summary>Ermittelt den tatsaechlichen Status (liest das System - im Hintergrund aufrufen).</summary>
    public TweakStatusInfo ComputeStatus(TweakDefinition def, SystemContext ctx)
    {
        TweakStatusInfo info;
        var compat = SafeCompat(def, ctx);
        var rec = SafeRec(def, ctx);
        var record = RecordFor(def.Id);
        try
        {
            if (record != null)
            {
                var drift = false;
                foreach (var ar in record.Actions)
                {
                    var a = TweakAction.FromRecord(ar);
                    var cur = a.Read();
                    if (!a.Matches(cur, new ActState(ar.Applied))) drift = true;
                }
                info = new TweakStatusInfo
                {
                    Status = record.Status == RecordStatus.Partial ? TweakStatus.Partial : drift ? TweakStatus.Drifted : TweakStatus.Applied,
                    Compat = compat, Rec = rec, Record = record, Current = CurrentText(def),
                };
            }
            else if (compat.Level == CompatLevel.Incompatible)
                info = new TweakStatusInfo { Status = TweakStatus.NotApplicable, Compat = compat, Rec = rec };
            else
            {
                var optimal = def.Actions.Count > 0;
                var missing = false;
                foreach (var a in def.Actions)
                {
                    var cur = a.Read();
                    if (cur.Missing) { missing = true; optimal = false; break; }
                    if (!a.Matches(cur, a.Desired(cur))) optimal = false;
                }
                info = new TweakStatusInfo
                {
                    Status = missing ? TweakStatus.NotApplicable : optimal ? TweakStatus.AlreadyOptimal : TweakStatus.NotApplied,
                    Compat = missing ? Compat.No("Ziel auf diesem System nicht vorhanden.", "Target not present on this system.") : compat,
                    Rec = rec, Current = CurrentText(def),
                };
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Status {def.Id} nicht lesbar: {ex.Message}");
            info = new TweakStatusInfo { Status = TweakStatus.Unknown, Compat = compat, Rec = rec };
        }
        lock (_statusGate) _status[def.Id] = info;
        return info;
    }

    private static string CurrentText(TweakDefinition def)
    {
        try { return string.Join(" · ", def.Actions.Take(3).Select(a => a.Format(a.Read()))); } catch { return ""; }
    }

    private static Compat SafeCompat(TweakDefinition d, SystemContext c) { try { return d.Compatibility(c); } catch { return Compat.Ok; } }
    private static Recommendation SafeRec(TweakDefinition d, SystemContext c) { try { return d.Recommend(c); } catch { return Recommendation.Opt(20, "", ""); } }

    public TweakCounts Counts(SystemContext? ctx)
    {
        var applied = _state.Applied.Count(r => r.Status is RecordStatus.Applied or RecordStatus.Partial or RecordStatus.Drifted);
        int disabled = 0, available = _defs.Count;
        if (ctx != null)
        {
            disabled = _defs.Count(d => SafeCompat(d, ctx).Level == CompatLevel.Incompatible || CachedStatus(d.Id)?.Status == TweakStatus.NotApplicable);
            available = _defs.Count - disabled;
        }
        return new TweakCounts(available, applied, disabled, _state.FailedTotal, _state.RevertedTotal);
    }

    // ------------------------------------------------------------------ Anwenden

    public Task<ApplyResult> ApplyAsync(TweakDefinition def, SystemContext ctx) => Task.Run(async () =>
    {
        await _lock.WaitAsync();
        try { return ApplyCore(def, ctx); }
        finally { _lock.Release(); Changed?.Invoke(); }
    });

    private ApplyResult ApplyCore(TweakDefinition def, SystemContext ctx)
    {
        var session = AuthService.Current;
        if (session == null) return new ApplyResult(false, "Auth.Err.NotLoggedIn");
        if (def.Risk == RiskLevel.High && !session.CanApplyHighRisk) return new ApplyResult(false, "Tweak.Err.AdminOnly");
        if (RecordFor(def.Id) != null) return new ApplyResult(false, "Tweak.Err.AlreadyApplied");
        var compat = SafeCompat(def, ctx);
        if (compat.Level == CompatLevel.Incompatible) return new ApplyResult(false, compat.Reason?.ToString() ?? "Tweak.Err.Incompatible");
        if (def.Precondition?.Invoke() is { } pre) return new ApplyResult(false, pre.ToString());
        def.ResetActions();
        if (SafetyGuard.Validate(def) is { } safety) return new ApplyResult(false, safety);
        if (def.RequiresAdmin && !Elevation.IsElevated) return new ApplyResult(false, "Tweak.NeedsAdmin", NeedsElevation: true);

        // Konflikterkennung: gleiches Ziel bereits durch einen anderen Tweak veraendert?
        var targets = def.Actions.Select(a => a.Target).ToHashSet();
        foreach (var r in _state.Applied)
        {
            if (r.Actions.Any(a => targets.Contains(a.Target)) || def.ConflictsWith.Contains(r.TweakId))
                return new ApplyResult(false, Loc.F("Tweak.Err.Conflict", r.Name));
        }

        var record = new TweakRecord
        {
            TweakId = def.Id, NameDe = def.Name.De, NameEn = def.Name.En, Category = def.Category, Risk = def.Risk,
            Restart = def.Restart, User = session.DisplayName,
        };
        var actions = def.Actions.ToList();
        var originals = new List<ActState>();
        try
        {
            record.BackupDir = AppPaths.NewBackupFolder(def.Id);
            foreach (var a in actions) a.Backup(record.BackupDir);
            foreach (var a in actions)
            {
                var orig = a.Read();
                if (orig.Missing) return new ApplyResult(false, "Tweak.Err.TargetMissing");
                originals.Add(orig);
                var d = a.Describe();
                record.Actions.Add(new ActionRecord
                {
                    Kind = a.Kind, Params = new Dictionary<string, string>(a.P), Original = new Dictionary<string, string?>(orig),
                    DescriptionDe = d.De, DescriptionEn = d.En, Target = a.Target,
                });
            }
            // Dokumentation VOR der Aenderung
            JsonStore.Save(AppPaths.JournalFile, record);
        }
        catch (Exception ex)
        {
            Log.Error($"Vorbereitung {def.Id} fehlgeschlagen", ex);
            return new ApplyResult(false, ex.Message);
        }

        int done = 0;
        try
        {
            for (; done < actions.Count; done++)
                actions[done].Write(actions[done].Desired(originals[done]));
        }
        catch (Exception ex)
        {
            Log.Error($"Tweak {def.Id} fehlgeschlagen bei Schritt {done + 1} - Rollback", ex);
            for (int i = done; i >= 0; i--)
            {
                try { actions[i].Write(originals[i]); actions[i].AfterRevert(new ActState()); }
                catch (Exception rex) { Log.Error($"Rollback-Schritt {i + 1} fehlgeschlagen", rex); }
            }
            record.Status = RecordStatus.Failed;
            record.Error = ex is UnauthorizedAccessException ? Loc.T("Tweak.NeedsAdmin") : ex.Message;
            _state.History.Insert(0, record);
            _state.FailedTotal++;
            TrimHistory();
            Save();
            try { File.Delete(AppPaths.JournalFile); } catch { }
            ChangeLog("Fail", record, record.Error);
            return new ApplyResult(false, record.Error, NeedsElevation: ex is UnauthorizedAccessException && !Elevation.IsElevated);
        }

        for (int i = 0; i < actions.Count; i++)
        {
            try { record.Actions[i].Applied = new Dictionary<string, string?>(actions[i].Read()); }
            catch { record.Actions[i].Applied = new Dictionary<string, string?>(actions[i].Desired(originals[i])); }
            record.Actions[i].Params = new Dictionary<string, string>(actions[i].P);
        }
        record.Status = RecordStatus.Applied;
        record.AppliedAt = DateTime.Now;
        _state.Applied.Add(record);
        Save();
        try { File.Delete(AppPaths.JournalFile); } catch { }
        ChangeLog("Apply", record, string.Join("; ", record.Actions.Select(a => Loc.Instance.Language == "en" ? a.DescriptionEn : a.DescriptionDe)));
        Log.Info($"Tweak angewendet: {def.Id}");
        ComputeStatus(def, ctx);
        return new ApplyResult(true, Restart: def.Restart, Record: record);
    }

    // ------------------------------------------------------------------ Zuruecksetzen

    /// <summary>Prueft, ob ein Zuruecksetzen gefahrlos moeglich ist (Drift / fehlende Ziele).</summary>
    public List<RevertIssue> CheckRevert(TweakRecord record)
    {
        var issues = new List<RevertIssue>();
        foreach (var ar in record.Actions)
        {
            try
            {
                var a = TweakAction.FromRecord(ar);
                var cur = a.Read();
                var orig = new ActState(ar.Original);
                var desc = Loc.Instance.Language == "en" ? ar.DescriptionEn : ar.DescriptionDe;
                if (cur.Missing) issues.Add(new RevertIssue(RevertIssueKind.TargetMissing, desc, a.Format(orig), a.Format(cur)));
                else if (!a.Matches(cur, new ActState(ar.Applied)) && !a.Matches(cur, orig))
                    issues.Add(new RevertIssue(RevertIssueKind.Drifted, desc, a.Format(orig), a.Format(cur)));
            }
            catch (Exception ex) { issues.Add(new RevertIssue(RevertIssueKind.TargetMissing, ar.Kind, "", ex.Message)); }
        }
        return issues;
    }

    public Task<RevertResult> RevertAsync(string recordId, bool force) => Task.Run(async () =>
    {
        await _lock.WaitAsync();
        try { return RevertCore(recordId, force); }
        finally { _lock.Release(); Changed?.Invoke(); }
    });

    private RevertResult RevertCore(string recordId, bool force)
    {
        var record = _state.Applied.FirstOrDefault(r => r.RecordId == recordId);
        if (record == null) return new RevertResult(false, "Tweak.Err.NotFound");
        var actions = record.Actions.Select(TweakAction.FromRecord).ToList();
        if (actions.Any(a => a.RequiresAdmin) && !Elevation.IsElevated) return new RevertResult(false, "Tweak.NeedsAdmin", NeedsElevation: true);
        var issues = CheckRevert(record);
        if (issues.Count > 0 && !force) return new RevertResult(false, "Tweak.Err.Drift", issues);

        var errors = new List<string>();
        for (int i = actions.Count - 1; i >= 0; i--)
        {
            var a = actions[i];
            var ar = record.Actions[i];
            try
            {
                var cur = a.Read();
                if (cur.Missing) { errors.Add(Loc.T("Tweak.Missing") + ": " + ar.DescriptionDe); continue; }
                var orig = new ActState(ar.Original);
                if (!a.Matches(cur, orig)) a.Write(orig);
                a.AfterRevert(new ActState(ar.Applied));
            }
            catch (Exception ex) { errors.Add(ex.Message); Log.Error($"Zuruecksetzen {record.TweakId} Schritt {i + 1}", ex); }
        }
        if (errors.Count > 0 && errors.Count == actions.Count)
        {
            ChangeLog("RevertFail", record, string.Join("; ", errors));
            return new RevertResult(false, string.Join("\n", errors));
        }
        _state.Applied.Remove(record);
        record.Status = RecordStatus.Reverted;
        record.RevertedAt = DateTime.Now;
        if (errors.Count > 0) record.Error = string.Join("; ", errors);
        _state.History.Insert(0, record);
        _state.RevertedTotal++;
        TrimHistory();
        Save();
        ChangeLog(force && issues.Count > 0 ? "RevertForced" : "Revert", record, errors.Count > 0 ? string.Join("; ", errors) : "");
        Log.Info($"Tweak zurueckgesetzt: {record.TweakId}");
        lock (_statusGate) _status.Remove(record.TweakId);
        Recompute(record.TweakId);
        return new RevertResult(true, errors.Count > 0 ? string.Join("\n", errors) : null, issues);
    }

    /// <summary>Eintrag aus der Liste entfernen, aktuellen Systemwert behalten (bei extern geaenderten Einstellungen).</summary>
    public void Forget(string recordId)
    {
        var record = _state.Applied.FirstOrDefault(r => r.RecordId == recordId);
        if (record == null) return;
        _state.Applied.Remove(record);
        record.Status = RecordStatus.Forgotten;
        record.RevertedAt = DateTime.Now;
        _state.History.Insert(0, record);
        TrimHistory();
        Save();
        ChangeLog("Forget", record, "Aktueller Systemwert beibehalten");
        lock (_statusGate) _status.Remove(record.TweakId);
        Recompute(record.TweakId);
        Changed?.Invoke();
    }

    private void Recompute(string tweakId)
    {
        try { if (Find(tweakId) is { } d && SystemContext.Current is { } c) ComputeStatus(d, c); } catch { }
    }

    private void TrimHistory() { if (_state.History.Count > 300) _state.History.RemoveRange(300, _state.History.Count - 300); }

    private static void ChangeLog(string action, TweakRecord r, string detail) =>
        JsonStore.AppendLine(AppPaths.ChangeLogFile, new ChangeLogEntry
        {
            Action = action, TweakId = r.TweakId, Name = r.NameDe, Detail = detail, User = AuthService.Current?.DisplayName ?? "",
        });

    public static List<ChangeLogEntry> ReadChangeLog(int max = 500) => JsonStore.ReadLines<ChangeLogEntry>(AppPaths.ChangeLogFile, max);
}
