using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ZeroOptimize.Analysis;
using ZeroOptimize.Games;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;
using ZeroOptimize.UI.Controls;

namespace ZeroOptimize.Views.Pages;

public sealed class TileVM : Observable
{
    public string Kind { get; init; } = "";
    public TweakCategory Category { get; init; }
    public string Title => Loc.T("Tile." + Kind + ".Title");
    public string Description => Loc.T("Tile." + Kind + ".Desc");
    private int _available, _applied;
    public int Available { get => _available; set => Set(ref _available, value); }
    public int Applied { get => _applied; set => Set(ref _applied, value); }
    public bool IsOther => Category == TweakCategory.OtherGame;
    public System.Windows.Media.ImageSource Art => TileImages.Get(Kind);
    public bool HasCustomArt => TileImages.CustomPath(Kind) != null;
    public bool HasMultipleCovers => TileImages.HasMultipleCovers(Kind);
    /// <summary>Echte Kennzeichnung: offene Empfehlungen, "optimiert" oder neutrale Kategorie-Beschreibung.</summary>
    public string Badge { get; private set; } = "";
    public System.Windows.Media.Geometry BadgeIcon { get; private set; } = Icons.Star;
    public System.Windows.Media.Brush BadgeBrush { get; private set; } = UiRes.Brush("Brush.Accent");
    public System.Windows.Media.Brush BadgeBg { get; private set; } = UiRes.Brush("Brush.AccentSoft");
    public void SetBadge(int openRecs, bool analysed)
    {
        if (openRecs > 0)
        {
            Badge = Loc.F("Tweak.BadgeRecs", openRecs); BadgeIcon = Icons.Star; BadgeBrush = UiRes.Brush("Brush.Accent"); BadgeBg = UiRes.Brush("Brush.AccentSoft");
        }
        else if (analysed && Applied > 0)
        {
            Badge = Loc.T("Tweak.BadgeOptimized"); BadgeIcon = Icons.CheckCircle; BadgeBrush = UiRes.Brush("Brush.Success"); BadgeBg = UiRes.Brush("Brush.SuccessSoft");
        }
        else
        {
            Badge = Loc.T("Tile." + Kind + ".Tag"); BadgeIcon = Kind switch { "Network" => Icons.Wifi, "Windows" => Icons.Monitor, "Fps" => Icons.Gauge, "Wasd" => Icons.Keyboard, "Other" => Icons.Gamepad, _ => Icons.Shield };
            BadgeBrush = UiRes.Brush("Brush.Info"); BadgeBg = UiRes.Brush("Brush.InfoSoft");
        }
    }
    public void Refresh() => RaiseAll();
}

public sealed record GroupVM(string Name, List<TweakItemVM> Items) { public int Count => Items.Count; }

public partial class TweakPage : PageBase, INavigable
{
    public static readonly (string Kind, TweakCategory Cat)[] Order =
    {
        ("Wasd", TweakCategory.Wasd), ("Network", TweakCategory.Network), ("Windows", TweakCategory.Windows), ("Fps", TweakCategory.Fps),
        ("Fortnite", TweakCategory.Fortnite), ("Valorant", TweakCategory.Valorant), ("Gta", TweakCategory.Gta), ("Other", TweakCategory.OtherGame),
    };

    /// <summary>Systemweite Tweaks, die in den Spielprofilen zusaetzlich angezeigt werden.</summary>
    private static readonly string[] LinkedForGames = { "fps.gamedvr", "win.gamemode", "fps.windowedopt", "fps.hags", "win.power.high", "wasd.access.sticky", "wasd.mouse.accel" };

    public ObservableCollection<TileVM> Tiles { get; } = new(Order.Select(o => new TileVM { Kind = o.Kind, Category = o.Cat }));
    public string Summary { get; private set; } = "";

    private bool _inCategory;
    public bool InCategory { get => _inCategory; set { if (Set(ref _inCategory, value)) Raise(nameof(ShowTiles)); } }
    public System.Windows.Media.ImageSource? CatArt => CatKind == "" ? null : TileImages.Get(CatKind);

    // ------------------------------------------------ Kopfleiste: Suche ueber alle Tweaks
    public override FrameworkElement? TopBar
    {
        get
        {
            var bar = (FrameworkElement)Resources["TopBarContent"];
            bar.DataContext = this;
            return bar;
        }
    }
    private string _search = "";
    public string SearchText { get => _search; set { if (Set(ref _search, value ?? "")) RunSearch(); } }
    public bool IsSearching => _search.Trim().Length >= 2;
    public bool ShowTiles => !_inCategory && !IsSearching;
    public ObservableCollection<TweakItemVM> SearchResults { get; } = new();
    public bool SearchEmpty => IsSearching && SearchResults.Count == 0;
    public string SearchSummary { get; private set; } = "";
    public ObservableCollection<GameInfo> OtherGames { get; } = new();
    private TweakCategory _cat;
    public string CatKind { get; private set; } = "";
    public string CatTitle => CatKind == "" ? "" : Loc.T("Tile." + CatKind + ".Title");
    public string CatDescription => CatKind == "" ? "" : Loc.T("Tile." + CatKind + ".Long");
    public bool IsOther => _inCategory && _cat == TweakCategory.OtherGame;
    public bool IsWindows => _inCategory && _cat == TweakCategory.Windows;
    public bool IsNetwork => _inCategory && _cat == TweakCategory.Network;
    public bool ShowGameHeader => _inCategory && _cat is TweakCategory.Fortnite or TweakCategory.Valorant or TweakCategory.Gta;
    public string GameTitle { get; private set; } = "";
    public string GameDetails { get; private set; } = "";
    public bool CanBackupConfig { get; private set; }

    public ObservableCollection<CheckItemVM> Checks { get; } = new();
    public bool HasChecks => Checks.Count > 0;
    public ObservableCollection<GroupVM> Groups { get; } = new();
    public string EmptyText { get; private set; } = "";
    private List<TweakItemVM> _items = new();

    private string _filter = "all";
    public bool FilterAll { get => _filter == "all"; set { if (value) { _filter = "all"; BuildGroups(); } } }
    public bool FilterRec { get => _filter == "rec"; set { if (value) { _filter = "rec"; BuildGroups(); } } }
    public bool FilterApplied { get => _filter == "applied"; set { if (value) { _filter = "applied"; BuildGroups(); } } }

    // Andere Spiele
    public ObservableCollection<GameInfo> GameList { get; } = new();
    private string _gameSearch = "";
    public string GameSearch { get => _gameSearch; set { if (Set(ref _gameSearch, value)) FillGameList(); } }
    private GameInfo? _selGame;
    public GameInfo? SelectedGame { get => _selGame; set { if (Set(ref _selGame, value)) { UpdateSelectedGame(); _ = LoadItemsAsync(); } } }
    public string SelectedGameTitle { get; private set; } = "";
    public string SelectedGameInfo { get; private set; } = "";
    public string SelectedGameTip { get; private set; } = "";
    public bool HasSelectedGame => _selGame != null;
    public string SelectedGameInitial => _selGame == null ? "?" : string.Concat(_selGame.Name.Split(' ', ':', '-').Where(p => p.Length > 0 && char.IsLetterOrDigit(p[0])).Take(2).Select(p => char.ToUpperInvariant(p[0])));
    public System.Windows.Media.ImageSource? SelectedGameCover { get; private set; }
    public bool HasSelectedGameCover => SelectedGameCover != null;
    public string SelectedGameLauncher => _selGame?.Launcher ?? "";
    public string SelectedGameExe => _selGame == null ? "" : string.IsNullOrEmpty(_selGame.ExeName) ? Loc.T("Game.NoExe") : _selGame.ExeName;
    public string SelectedGameDir => _selGame?.InstallDir is { Length: > 0 } d ? d : (_selGame?.ExePath is { } e ? System.IO.Path.GetDirectoryName(e) ?? "" : "");
    public string SelectedGameAntiCheat => _selGame == null ? "" : _selGame.HasAntiCheat ? _selGame.AntiCheat! + " · " + Loc.T("Game.AntiCheatNote") : Loc.T("Game.AntiCheatNone");
    public System.Windows.Media.Brush SelectedGameAntiCheatBrush => (System.Windows.Media.Brush)Application.Current.FindResource(_selGame?.HasAntiCheat == true ? "Brush.Warning" : "Brush.Success");
    public string SelectedGameProfile => _selGame == null ? "" : _selGame.Known != null ? Loc.T("Game.ProfileKnown") : Loc.T("Game.ProfileGeneric");
    public string SelectedGameStats { get; private set; } = "";
    public double SelectedGamePct { get; private set; }
    public string TempInfo { get; private set; } = "";

    public TweakPage()
    {
        InitializeComponent();
        TweakEngine.Instance.Changed += () => Ui(() => { UpdateTiles(); RefreshItemStatuses(); });
        SystemContext.Updated += () => Ui(UpdateTiles);
        TempInfo = Loc.T("Maint.Hint");
    }

    private bool _tileHook;
    public override async void OnShown()
    {
        if (!_tileHook) { _tileHook = true; TileImages.Changed += () => Dispatcher.Invoke(() => { foreach (var t in Tiles) t.Refresh(); }); }
        var ctx = await EnsureCatalog();
        OtherGames.Clear();
        foreach (var g in ctx.Games.Where(g => g.Known?.Id is not ("fortnite" or "valorant" or "gta5")).OrderBy(g => g.Name)) OtherGames.Add(g);
        UpdateTiles();
        _ = WarmStatuses();
    }

    private static async Task<SystemContext> EnsureCatalog()
    {
        var ctx = SystemContext.Current ?? await SystemContext.BuildAsync();
        if (TweakEngine.Instance.Definitions.Count == 0) await Task.Run(() => TweakEngine.Instance.Rebuild(ctx));
        return ctx;
    }

    private int _searchGen;
    private async void RunSearch()
    {
        var gen = ++_searchGen;
        var q = _search.Trim();
        if (IsSearching && _inCategory) InCategory = false;
        Raise(nameof(IsSearching)); Raise(nameof(ShowTiles));
        SearchResults.Clear();
        if (!IsSearching) { Raise(nameof(SearchEmpty)); return; }
        var ctx = await EnsureCatalog();
        if (gen != _searchGen) return;
        var terms = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool Match(TweakDefinition d)
        {
            var hay = $"{d.Name} {d.Description} {d.Benefit} {d.Group} {d.Id} {Loc.T("Tile." + (Order.FirstOrDefault(o => o.Cat == d.Category).Kind ?? "") + ".Title")}";
            return terms.All(x => hay.Contains(x, StringComparison.OrdinalIgnoreCase));
        }
        var hits = TweakEngine.Instance.Definitions.Where(Match).Take(80).ToList();
        foreach (var d in hits) SearchResults.Add(new TweakItemVM(d, TweakEngine.Instance.CachedStatus(d.Id)));
        SearchSummary = Loc.F("Tweak.SearchResult", hits.Count, q);
        Raise(nameof(SearchSummary)); Raise(nameof(SearchEmpty));
        var vms = SearchResults.ToList();
        await Task.Run(() =>
        {
            foreach (var vm in vms)
            {
                if (gen != _searchGen) return;
                var st = TweakEngine.Instance.ComputeStatus(vm.Def, ctx);
                Ui(() => vm.Status = st);
            }
        });
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e) => SearchText = "";

    /// <summary>Wendet alle von ZERO INTELLIGENCE empfohlenen, offenen Tweaks aller Kategorien an (mit Sicherheitsabfrage).</summary>
    private async void ApplyAllRecommended_Click(object sender, RoutedEventArgs e)
    {
        var ctx = await EnsureCatalog();
        var defs = TweakEngine.Instance.Definitions.ToList();
        var vms = await Task.Run(() => defs.Select(d => new TweakItemVM(d, TweakEngine.Instance.ComputeStatus(d, ctx))).ToList());
        var pick = vms.Where(v => v.IsRecommended && v.CanApply && !v.HighRiskLocked).Select(v => v.Def).ToList();
        if (pick.Count == 0) { Notifier.Show(Loc.T("Ana.NothingToApply")); UpdateTiles(); return; }
        await TweakUi.ApplyManyAsync(pick);
        UpdateTiles();
    }

    // ---------------- eigene Kachelbilder
    private void TileImage_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string kind) return;
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("Tile.PickImage"), Filter = "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Alle Dateien|*.*" };
        if (dlg.ShowDialog() != true) return;
        try { TileImages.Set(kind, dlg.FileName); Notifier.Success(Loc.T("Tile.ImageSet")); }
        catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    private void TileNextCover_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string kind) TileImages.NextCover(kind);
    }

    private void TileImageReset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string kind) TileImages.Reset(kind);
    }

    private void OtherGamePick_Changed(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ComboBox)?.SelectedItem is not GameInfo g) return;
        (sender as ComboBox)!.SelectedItem = null;
        _ = OpenOtherGame(g);
    }

    private async Task OpenOtherGame(GameInfo g)
    {
        await OpenCategory(TweakCategory.OtherGame);
        SelectedGame = GameList.FirstOrDefault(x => x.Key == g.Key) ?? SelectedGame;
    }

    private bool _statusWarm;
    /// <summary>Berechnet einmalig im Hintergrund die Status aller Tweaks, damit die Kachel-Kennzeichnungen stimmen.</summary>
    private async Task WarmStatuses()
    {
        if (_statusWarm) return;
        _statusWarm = true;
        var ctx = await EnsureCatalog();
        var defs = TweakEngine.Instance.Definitions.Where(d => TweakEngine.Instance.CachedStatus(d.Id) == null).ToList();
        await Task.Run(() => { foreach (var d in defs) { try { TweakEngine.Instance.ComputeStatus(d, ctx); } catch { } } });
        UpdateTiles();
    }

    public void NavigateTo(object arg)
    {
        if (arg is string q && q.StartsWith("search:", StringComparison.Ordinal)) { SearchText = q[7..]; return; }
        if (arg as string == "tiles") { SearchText = ""; InCategory = false; RaiseCat(); UpdateTiles(); return; }
        if (arg is TweakCategory c) _ = OpenCategory(c);
        else if (arg is string s && Order.FirstOrDefault(o => o.Kind.Equals(s, StringComparison.OrdinalIgnoreCase)) is var o && o.Kind != null) _ = OpenCategory(o.Cat);
    }

    private IEnumerable<TweakDefinition> DefsFor(TweakCategory cat)
    {
        var defs = TweakEngine.Instance.InCategory(cat);
        if (cat is TweakCategory.Fortnite or TweakCategory.Valorant or TweakCategory.Gta)
            defs = defs.Concat(LinkedForGames.Select(TweakEngine.Instance.Find).Where(d => d != null)!);
        return defs;
    }

    private void UpdateTiles()
    {
        var ctx = SystemContext.Current;
        foreach (var t in Tiles)
        {
            var defs = DefsFor(t.Category).ToList();
            t.Available = ctx == null ? defs.Count : defs.Count(d => SafeCompat(d, ctx) != CompatLevel.Incompatible && TweakEngine.Instance.CachedStatus(d.Id)?.Status != TweakStatus.NotApplicable);
            t.Applied = defs.Count(d => TweakEngine.Instance.RecordFor(d.Id) != null);
            var open = defs.Count(d => TweakEngine.Instance.CachedStatus(d.Id) is { } st && st.Rec.Level == RecLevel.Recommended && st.Status == TweakStatus.NotApplied);
            t.SetBadge(open, defs.Any(d => TweakEngine.Instance.CachedStatus(d.Id) != null));
            t.Refresh();
        }
        var c = TweakEngine.Instance.Counts(ctx);
        Summary = Loc.F("Tweak.Summary", c.Available, c.Applied, ctx?.Games.Count ?? 0);
        Raise(nameof(Summary));
    }

    private static CompatLevel SafeCompat(TweakDefinition d, SystemContext c) { try { return d.Compatibility(c).Level; } catch { return CompatLevel.Compatible; } }

    private void Tile_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) { if ((sender as FrameworkElement)?.Tag is string k) NavigateTo(k); }
    private void TileOpen_Click(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.Tag is string k) NavigateTo(k); }
    private void Back_Click(object sender, RoutedEventArgs e) { InCategory = false; RaiseCat(); UpdateTiles(); }
    private void ToAnalysis_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("info", "analysis");

    private void RaiseCat()
    {
        foreach (var n in new[] { nameof(CatKind), nameof(CatArt), nameof(CatTitle), nameof(CatDescription), nameof(IsOther), nameof(IsWindows), nameof(IsNetwork), nameof(ShowGameHeader),
                     nameof(GameTitle), nameof(GameDetails), nameof(CanBackupConfig), nameof(HasChecks), nameof(EmptyText), nameof(FilterAll), nameof(FilterRec), nameof(FilterApplied) })
            Raise(n);
    }

    private async Task OpenCategory(TweakCategory cat)
    {
        var ctx = await EnsureCatalog();
        _cat = cat; CatKind = Order.First(o => o.Cat == cat).Kind; _filter = "all";
        InCategory = true;
        CatScroll.ScrollToTop();
        GameTitle = ""; GameDetails = ""; CanBackupConfig = false;
        if (cat is TweakCategory.Fortnite or TweakCategory.Valorant or TweakCategory.Gta)
        {
            var id = cat switch { TweakCategory.Fortnite => "fortnite", TweakCategory.Valorant => "valorant", _ => "gta5" };
            var g = ctx.Games.FirstOrDefault(x => x.Known?.Id == id);
            GameTitle = g != null ? $"{g.Name} · {Loc.T("Game.Detected")}" : Loc.F("Game.NotDetected", Loc.T("Tile." + CatKind + ".Title").Replace(" TWEAK", ""));
            GameDetails = g == null ? Loc.T("Game.NotDetectedHint")
                : $"{g.Launcher} · {g.InstallDir}{(g.HasAntiCheat ? " · Anti-Cheat: " + g.AntiCheat : "")}{(cat == TweakCategory.Valorant ? " · " + Loc.T("Game.ValorantReadOnly") : "")}";
            CanBackupConfig = cat == TweakCategory.Fortnite ? File.Exists(GameConfigs.FortniteIni) : cat == TweakCategory.Gta && GameConfigs.GtaSettingsFiles().Any();
        }
        if (cat == TweakCategory.OtherGame) { FillGameList(); if (SelectedGame == null) SelectedGame = GameList.FirstOrDefault(); }
        RaiseCat();
        Checks.Clear();
        foreach (var chk in TweakEngine.Instance.Checks.Where(c => c.Category == cat)) Checks.Add(new CheckItemVM(chk));
        Raise(nameof(HasChecks));
        _ = RunChecks(ctx);
        await LoadItemsAsync();
    }

    private async Task RunChecks(SystemContext ctx)
    {
        await Task.WhenAll(Checks.ToList().Select(c => c.RunAsync(ctx)));
        if (_cat == TweakCategory.Network) await LoadItemsAsync(); // DNS-Messung beeinflusst Empfehlungen
    }

    private async Task LoadItemsAsync()
    {
        var ctx = SystemContext.Current;
        if (ctx == null || !_inCategory) return;
        IEnumerable<TweakDefinition> defs = DefsFor(_cat);
        if (_cat == TweakCategory.OtherGame) defs = _selGame == null ? Enumerable.Empty<TweakDefinition>() : defs.Where(d => d.GameKey == _selGame.Key);
        var list = defs.ToList();
        _items = list.Select(d => new TweakItemVM(d, TweakEngine.Instance.CachedStatus(d.Id))).ToList();
        BuildGroups();
        var cat = _cat;
        await Task.Run(() =>
        {
            foreach (var vm in _items.ToList())
            {
                if (cat != _cat) return;
                var st = TweakEngine.Instance.ComputeStatus(vm.Def, ctx);
                Ui(() => vm.Status = st);
            }
        });
        Ui(() => { BuildGroups(); UpdateTiles(); });
    }

    private void RefreshItemStatuses()
    {
        foreach (var vm in _items) if (TweakEngine.Instance.CachedStatus(vm.Id) is { } st && !ReferenceEquals(st, vm.Status)) vm.Status = st;
    }

    private void BuildGroups()
    {
        IEnumerable<TweakItemVM> q = _items;
        if (_filter == "rec") q = q.Where(i => i.IsRecommended);
        else if (_filter == "applied") q = q.Where(i => i.IsApplied);
        var linkedName = Loc.T("Tweak.LinkedGroup");
        Groups.Clear();
        foreach (var g in q.GroupBy(i => i.Def.Category != _cat ? linkedName : i.Group))
            Groups.Add(new GroupVM(g.Key, g.OrderByDescending(i => i.IsRecommended).ThenByDescending(i => i.Status?.Rec.Score ?? 0).ToList()));
        EmptyText = Groups.Count > 0 ? "" : _cat == TweakCategory.OtherGame && _selGame == null ? Loc.T("Game.SelectFirst") : Loc.T("Tweak.Empty");
        Raise(nameof(EmptyText)); Raise(nameof(FilterAll)); Raise(nameof(FilterRec)); Raise(nameof(FilterApplied));
        UpdateGameStats();
    }

    private void FillGameList()
    {
        var ctx = SystemContext.Current;
        GameList.Clear();
        if (ctx == null) return;
        foreach (var g in ctx.Games.Where(g => g.Known?.Id is not ("fortnite" or "valorant" or "gta5"))
                     .Where(g => string.IsNullOrWhiteSpace(_gameSearch) || g.Name.Contains(_gameSearch, StringComparison.OrdinalIgnoreCase)))
            GameList.Add(g);
    }

    private void UpdateSelectedGame()
    {
        var g = _selGame;
        SelectedGameTitle = g?.Name ?? Loc.T("Game.SelectFirst");
        SelectedGameInfo = g == null ? "" : $"{g.Launcher} · {(g.ExePath ?? Loc.T("Game.NoExe"))}{(g.HasAntiCheat ? "\nAnti-Cheat: " + g.AntiCheat + " · " + Loc.T("Game.AntiCheatNote") : "")}";
        SelectedGameTip = g?.Known?.TipDe == null ? "" : (Loc.Instance.Language == "en" ? g.Known.TipEn : g.Known.TipDe) ?? "";
        SelectedGameCover = null;
        try
        {
            if (g?.CoverPath is { } cp && System.IO.File.Exists(cp))
            {
                var bi = new System.Windows.Media.Imaging.BitmapImage();
                bi.BeginInit(); bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 300; bi.UriSource = new Uri(cp); bi.EndInit(); bi.Freeze();
                SelectedGameCover = bi;
            }
        }
        catch { SelectedGameCover = null; }
        Raise(nameof(SelectedGameTitle)); Raise(nameof(SelectedGameInfo)); Raise(nameof(SelectedGameTip));
        foreach (var n in new[] { nameof(HasSelectedGame), nameof(SelectedGameInitial), nameof(SelectedGameCover), nameof(HasSelectedGameCover), nameof(SelectedGameLauncher),
                                  nameof(SelectedGameExe), nameof(SelectedGameDir), nameof(SelectedGameAntiCheat), nameof(SelectedGameAntiCheatBrush), nameof(SelectedGameProfile) })
            Raise(n);
        UpdateGameStats();
    }

    private void UpdateGameStats()
    {
        if (_cat != TweakCategory.OtherGame) return;
        var own = _items.Where(i => i.Def.Category == TweakCategory.OtherGame).ToList();
        int total = own.Count, applied = own.Count(i => i.IsApplied);
        SelectedGameStats = _selGame == null ? "" : string.Format(Loc.T("Game.Optimized"), applied, total);
        SelectedGamePct = total == 0 ? 0 : applied * 100.0 / total;
        Raise(nameof(SelectedGameStats)); Raise(nameof(SelectedGamePct));
    }

    private void OpenSelectedInLibrary_Click(object sender, RoutedEventArgs e)
    {
        if (_selGame != null) MainWindow.Instance?.Navigate("games", _selGame.Key);
    }

    private async void AddGame_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Programme (*.exe)|*.exe", Title = Loc.T("Game.AddManual") };
        if (dlg.ShowDialog() != true) return;
        var name = ZeroDialog.Prompt(Loc.T("Game.AddManual"), Loc.T("Game.NamePrompt"), Path.GetFileNameWithoutExtension(dlg.FileName));
        if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(dlg.FileName);
        GameScanner.AddManual(name.Trim(), dlg.FileName);
        var ctx = await SystemContext.BuildAsync();
        await Task.Run(() => TweakEngine.Instance.Rebuild(ctx));
        FillGameList();
        SelectedGame = GameList.FirstOrDefault(g => g.ExePath == dlg.FileName);
        Notifier.Success(Loc.F("Game.Added", name));
    }

    private void OpenGames_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("games");

    private void BackupConfig_Click(object sender, RoutedEventArgs e)
    {
        var files = _cat == TweakCategory.Fortnite ? new[] { GameConfigs.FortniteIni } : GameConfigs.GtaSettingsFiles().Select(f => f.path).ToArray();
        var dir = AppPaths.NewBackupFolder(_cat + "-config");
        foreach (var f in files.Where(File.Exists)) File.Copy(f, Path.Combine(dir, Path.GetFileName(Path.GetDirectoryName(f)) + "_" + Path.GetFileName(f)), true);
        Notifier.Success(Loc.F("Game.BackupDone", dir));
    }

    private async void ApplyRecommended_Click(object sender, RoutedEventArgs e)
    {
        var defs = _items.Where(i => i.IsRecommended && i.CanApply && !i.HighRiskLocked).Select(i => i.Def).ToList();
        if (defs.Count == 0) { Notifier.Show(Loc.T("Ana.NothingToApply")); return; }
        await TweakUi.ApplyManyAsync(defs);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        var ctx = await SystemContext.BuildAsync(refreshHardware: true);
        await Task.Run(() => TweakEngine.Instance.Rebuild(ctx));
        await OpenCategory(_cat);
    }

    private void RunChecks_Click(object sender, RoutedEventArgs e) { if (SystemContext.Current is { } c) _ = RunChecks(c); }

    private async void TempAnalyze_Click(object sender, RoutedEventArgs e)
    {
        TempInfo = Loc.T("Maint.Measuring"); Raise(nameof(TempInfo));
        var (b, n) = await Task.Run(Maintenance.Measure);
        TempInfo = Loc.F("Maint.Result", n, Fmt.Bytes(b)); Raise(nameof(TempInfo));
    }

    private async void TempClean_Click(object sender, RoutedEventArgs e)
    {
        var (b, n) = await Task.Run(Maintenance.Measure);
        if (!ZeroDialog.Confirm(Loc.T("Maint.Title"), Loc.F("Maint.Confirm", n, Fmt.Bytes(b)), Maintenance.TempFolders(), Loc.T("Maint.Clean"), danger: true).Ok) return;
        var (rb, rn) = await Task.Run(Maintenance.Clean);
        TempInfo = Loc.F("Maint.Cleaned", rn, Fmt.Bytes(rb)); Raise(nameof(TempInfo));
        Notifier.Success(TempInfo);
    }

    private async void AdapterRestart_Click(object sender, RoutedEventArgs e)
    {
        if (!Elevation.IsElevated) { MainWindow.RequestElevation("tweak"); return; }
        var ad = SystemContext.Current?.PrimaryAdapter;
        if (ad == null) return;
        if (!ZeroDialog.Confirm(Loc.T("Net.AdapterRestart"), Loc.F("Net.AdapterRestartConfirm", ad.Name)).Ok) return;
        var r = await Task.Run(() => Shell.PowerShell($"Restart-NetAdapter -Name {Shell.PsQuote(ad.Name)} -Confirm:$false"));
        if (r.Ok) Notifier.Success(Loc.T("Net.AdapterRestarted")); else Notifier.Error(r.Error.Trim());
    }

    protected override void OnLanguageChanged()
    {
        foreach (var t in Tiles) t.Refresh();
        UpdateTiles();
        if (_inCategory) _ = OpenCategory(_cat);
        base.OnLanguageChanged();
    }
}
