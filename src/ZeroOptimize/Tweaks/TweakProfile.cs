using System.Text.Json;
using ZeroOptimize.Analysis;

namespace ZeroOptimize.Tweaks;

/// <summary>Exportierbares Tweak-Profil: nur IDs und Metadaten, keine Registry-Daten - angewendet wird immer ueber den lokalen, geprueften Katalog.</summary>
public sealed class TweakProfileFile
{
    public string Format { get; set; } = TweakProfile.FormatId;
    public int Version { get; set; } = 1;
    public string AppVersion { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.Now;
    public List<ProfileEntry> Tweaks { get; set; } = new();
}

public sealed class ProfileEntry
{
    public string Id { get; set; } = "";
    public string NameDe { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Category { get; set; } = "";
    public string Risk { get; set; } = "";
    public string Name => Loc.Instance.Language == "en" ? NameEn : NameDe;
}

public enum ImportState { Ready, AlreadyApplied, NotAvailable, Incompatible, Conflict, Locked }

public sealed record ImportItem(ProfileEntry Entry, TweakDefinition? Def, ImportState State, string Detail, bool NeedsAdmin);

public static class TweakProfile
{
    public const string FormatId = "zero-optimize-tweak-profile";
    private const int MaxEntries = 2000;

    public static TweakProfileFile Export()
    {
        var f = new TweakProfileFile { AppVersion = UpdateChecker.Current.ToString(3) };
        foreach (var r in TweakEngine.Instance.Applied.Where(r => r.Status is RecordStatus.Applied or RecordStatus.Drifted))
            f.Tweaks.Add(new ProfileEntry { Id = r.TweakId, NameDe = r.NameDe, NameEn = r.NameEn, Category = r.Category.ToString(), Risk = r.Risk.ToString() });
        return f;
    }

    public static void Save(string path, TweakProfileFile f) =>
        File.WriteAllText(path, JsonSerializer.Serialize(f, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));

    /// <summary>Liest und prueft ein Profil. Unbekannte Formate, zu grosse Dateien und ungueltige IDs werden abgelehnt.</summary>
    public static TweakProfileFile Load(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > 2 * 1024 * 1024) throw new InvalidDataException(Loc.T("Profile.Err.TooLarge"));
        var f = JsonSerializer.Deserialize<TweakProfileFile>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException(Loc.T("Profile.Err.Format"));
        if (f.Format != FormatId || f.Version is < 1 or > 1) throw new InvalidDataException(Loc.T("Profile.Err.Format"));
        f.Tweaks = f.Tweaks.Where(t => !string.IsNullOrWhiteSpace(t.Id) && t.Id.Length <= 300)
                           .GroupBy(t => t.Id, StringComparer.Ordinal).Select(g => g.First()).Take(MaxEntries).ToList();
        return f;
    }

    /// <summary>Vorschau: was wuerde angewendet, was ist schon aktiv, was fehlt auf diesem PC, wo gibt es Konflikte.</summary>
    public static async Task<List<ImportItem>> PreviewAsync(TweakProfileFile f)
    {
        var ctx = SystemContext.Current ?? await SystemContext.BuildAsync();
        var engine = TweakEngine.Instance;
        var canHigh = Auth.AuthService.Current?.CanApplyHighRisk == true;
        return await Task.Run(() =>
        {
            var items = new List<ImportItem>();
            var plannedTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in f.Tweaks)
            {
                var def = engine.Definitions.FirstOrDefault(d => d.Id == e.Id);
                if (def == null) { items.Add(new ImportItem(e, null, ImportState.NotAvailable, Loc.T("Profile.NotAvailable"), false)); continue; }
                TweakStatusInfo st;
                try { st = engine.ComputeStatus(def, ctx); }
                catch (Exception ex) { items.Add(new ImportItem(e, def, ImportState.Incompatible, ex.Message, false)); continue; }
                var admin = def.RequiresAdmin && !Elevation.IsElevated;
                if (st.Status is TweakStatus.Applied or TweakStatus.AlreadyOptimal or TweakStatus.Drifted)
                { items.Add(new ImportItem(e, def, ImportState.AlreadyApplied, Loc.T("Profile.Already"), false)); continue; }
                if (st.Status == TweakStatus.NotApplicable || st.Compat.Level == CompatLevel.Incompatible)
                { items.Add(new ImportItem(e, def, ImportState.Incompatible, st.Compat.Reason?.ToString() ?? Loc.T("Profile.Incompatible"), false)); continue; }
                if (def.Risk == RiskLevel.High && !canHigh)
                { items.Add(new ImportItem(e, def, ImportState.Locked, Loc.T("Profile.Locked"), admin)); continue; }

                // Konflikte: mit bereits angewendeten Tweaks oder innerhalb des Profils (gleiches Ziel)
                var targets = def.Actions.Select(a => a.Target).ToList();
                var applied = engine.Applied.FirstOrDefault(r => r.Actions.Any(a => targets.Contains(a.Target)) || def.ConflictsWith.Contains(r.TweakId));
                if (applied != null) { items.Add(new ImportItem(e, def, ImportState.Conflict, Loc.F("Tweak.Err.Conflict", applied.Name), admin)); continue; }
                var clash = targets.Select(t => plannedTargets.GetValueOrDefault(t)).FirstOrDefault(x => x != null);
                if (clash != null) { items.Add(new ImportItem(e, def, ImportState.Conflict, Loc.F("Tweak.Err.Conflict", clash), admin)); continue; }
                foreach (var t in targets) plannedTargets[t] = def.Name.ToString();
                items.Add(new ImportItem(e, def, ImportState.Ready, def.Benefit.ToString(), admin));
            }
            return items;
        });
    }
}
