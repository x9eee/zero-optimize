using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ZeroOptimize.Auth;
using ZeroOptimize.Analysis;
using ZeroOptimize.Overlay;
using ZeroOptimize.Tweaks;
using ZeroOptimize.UI;
using ZeroOptimize.UI.Controls;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.Views.Pages;

public partial class SettingsPage : PageBase, INavigable
{
    private static AppSettings S => AppSettings.Current;
    private bool _init = true;

    public SettingsPage()
    {
        InitializeComponent();
        BuildThemeTiles();
        BuildLogoTiles();
        BuildBgTiles();
        BuildPresets();
        LangBox.SelectedIndex = S.Language == "en" ? 1 : 0;
        RpBox.SelectedIndex = S.RestorePoints switch { RestorePointPolicy.Always => 0, RestorePointPolicy.Never => 2, _ => 1 };
        BenchBox.SelectedIndex = S.BenchmarkDuration switch { BenchmarkDuration.Short => 0, BenchmarkDuration.Thorough => 2, _ => 1 };
        _init = false;
        RefreshProfile();
        AuthService.SessionChanged += () => Ui(RefreshProfile);
    }

    public void NavigateTo(object arg)
    {
        if (arg as string == "profile") Dispatcher.BeginInvoke(() => ProfileCard.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public override void OnShown() { RefreshProfile(); Raise(nameof(OverlayHotkey)); Raise(nameof(StartWithWindows)); Raise(nameof(HasRepo)); _ = CountPresets(); }

    public override FrameworkElement? HeaderActions
    {
        get { var e = (FrameworkElement)Resources["HeaderButtons"]; e.DataContext = this; return e; }
    }

    // ---------------- Theme / Logo / Hintergrund
    private RadioButton Tile(string group, object content, bool isChecked, Action onChecked, string? tip = null)
    {
        var rb = new RadioButton { Style = (Style)FindResource("ChoiceTile"), GroupName = group, Content = content, IsChecked = isChecked, ToolTip = tip };
        rb.Checked += (_, _) => { if (!_init) onChecked(); };
        return rb;
    }

    private static string ThemeArt(string id) => id switch
    {
        "Winter" => "winter", "Halloween" => "halloween", "Cyberpunk" => "cyberpunk", "NeonPurple" => "neonpurple", "NeonBlue" => "neonblue", "Custom" => "custom",
        "Christmas" => "christmas", "Midnight" => "midnight", "Bloodmoon" => "bloodmoon", _ => "default",
    };

    private static FrameworkElement ArtImage(string file, double w, double h)
    {
        var g = new Grid { Width = w, Height = h, Clip = new RectangleGeometry(new Rect(0, 0, w, h), 9, 9) };
        g.Children.Add(new Image { Source = NavArt.Get("Art/" + file), Stretch = Stretch.UniformToFill });
        RenderOptions.SetBitmapScalingMode(g.Children[0], BitmapScalingMode.HighQuality);
        return g;
    }

    private void BuildThemeTiles()
    {
        foreach (var id in ThemeManager.ThemeIds)
        {
            var p = ThemeManager.Build(id);
            var sp = new StackPanel { Width = 118 };
            var art = new Grid();
            art.Children.Add(ArtImage($"theme-{ThemeArt(id)}.jpg", 118, 76));
            var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(7) };
            foreach (var c in new[] { p.Accent, p.Accent2 }) dots.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(c), Margin = new Thickness(0, 0, 4, 0), BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), BorderThickness = new Thickness(1) });
            art.Children.Add(dots);
            sp.Children.Add(art);
            sp.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeights.Bold, FontSize = 11.5, Margin = new Thickness(0, 9, 0, 1), FontFamily = (FontFamily)FindResource("Font.Display"), HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var tile = Tile("theme", sp, S.Theme == id, () =>
            {
                S.Theme = id; AppSettings.Save(); ThemeManager.Apply(id); Raise(nameof(IsCustomTheme));
            });
            tile.Padding = new Thickness(5);
            tile.Margin = new Thickness(0, 0, 9, 9);
            ThemeWrap.Children.Add(tile);
        }
    }

    private void BuildLogoTiles()
    {
        var opts = new (string id, string label, string? hex)[]
        {
            ("Theme", "Theme", null), ("Purple", "Purple", "#8B6CFF"), ("Blue", "Blue", "#2E8BFF"), ("Red", "Red", "#FF3B55"),
            ("Green", "Green", "#22E58B"), ("Orange", "Orange", "#FF8A1F"), ("White", "White", "#F2F5FA"), ("Custom", "Custom", null),
        };
        foreach (var (id, label, hex) in opts)
        {
            Brush fill = hex != null ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex))
                : id == "Theme" ? (Brush)FindResource("Brush.ButtonPrimary")
                : new LinearGradientBrush(new GradientStopCollection { new(Colors.Red, 0), new(Colors.Gold, 0.35), new(Colors.DeepSkyBlue, 0.7), new(Colors.MediumPurple, 1) }, 45);
            var dot = new Grid { Width = 34, Height = 34 };
            dot.Children.Add(new Border { CornerRadius = new CornerRadius(17), Background = fill, BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 255, 255, 255)), BorderThickness = new Thickness(1.2) });
            dot.Children.Add(new Border { CornerRadius = new CornerRadius(17), Margin = new Thickness(5, 3, 5, 17), Background = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)) });
            var rb = new RadioButton { Style = (Style)FindResource("ColorDot"), GroupName = "logo", Content = dot, IsChecked = S.LogoColor == id, ToolTip = label };
            rb.Checked += (_, _) => { if (_init) return; S.LogoColor = id; AppSettings.Save(); ThemeManager.ApplyLogo(); Raise(nameof(IsCustomLogo)); };
            LogoWrap.Children.Add(rb);
        }
    }

    private void BuildBgTiles()
    {
        foreach (var m in Enum.GetValues<BackgroundMode>())
        {
            var content = new StackPanel { Width = 96 };
            var file = m switch { BackgroundMode.Animated => "bg-animated.jpg", BackgroundMode.Static => "bg-static.jpg", BackgroundMode.Particles => "bg-particles.jpg", _ => null };
            if (file != null) content.Children.Add(ArtImage(file, 96, 62));
            else
            {
                var none = new Grid { Width = 96, Height = 62 };
                none.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = (Brush)FindResource("Brush.Inset"), BorderBrush = (Brush)FindResource("Brush.Border"), BorderThickness = new Thickness(1) });
                none.Children.Add(new Icon { Data = Icons.Block, Width = 28, Height = 28, StrokeThickness = 2, Foreground = (Brush)FindResource("Brush.Text2") });
                content.Children.Add(none);
            }
            content.Children.Add(new TextBlock { Text = Loc.T("Bg." + m), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
            var tile = Tile("bg", content, S.Background == m, () => { S.Background = m; AppSettings.Save(); });
            tile.Padding = new Thickness(6); tile.Margin = new Thickness(0, 0, 10, 10);
            BgWrap.Children.Add(tile);
        }
    }

    // ---------------- Performance-Profile (wenden echte, gepruefte Tweaks gesammelt an)
    private sealed class PresetVM
    {
        public string Id = ""; public TextBlock CountText = new();
    }
    private readonly List<PresetVM> _presets = new();

    private void BuildPresets()
    {
        PresetGrid.Children.Clear(); _presets.Clear();
        foreach (var (id, icon) in new[] { ("Balanced", Icons.Scale), ("Performance", Icons.Rocket), ("Ultra", Icons.Diamond), ("Custom", Icons.Sliders) })
        {
            var vm = new PresetVM { Id = id };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new Icon { Data = icon, Width = 30, Height = 30, StrokeThickness = 1.9, Foreground = (Brush)FindResource("Brush.Accent"), Fill = (Brush)FindResource("Brush.AccentSoft"), Effect = (System.Windows.Media.Effects.Effect)FindResource("Effect.IconGlow"), Margin = new Thickness(0, 4, 0, 10) });
            sp.Children.Add(new TextBlock { Text = Loc.T("Preset." + id), FontFamily = (FontFamily)FindResource("Font.Display"), FontWeight = FontWeights.Bold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = Loc.T("Preset." + id + ".Sub"), FontSize = 11.5, Foreground = (Brush)FindResource("Brush.Text2"), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), MinHeight = 30 });
            vm.CountText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Brush.Accent"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0), Text = id == "Custom" ? "" : Loc.T("Preset.Counting") };
            sp.Children.Add(vm.CountText);
            var rb = new RadioButton { Style = (Style)FindResource("ChoiceTile"), GroupName = "preset", Content = sp, IsChecked = S.LastPreset == id, Margin = new Thickness(5), Padding = new Thickness(10, 12, 10, 12), HorizontalContentAlignment = HorizontalAlignment.Center };
            rb.Click += async (_, _) => { await ApplyPreset(id); SyncPresetChecks(); };
            PresetGrid.Children.Add(rb);
            _presets.Add(vm);
        }
    }

    private void SyncPresetChecks()
    {
        foreach (var rb in PresetGrid.Children.OfType<RadioButton>().Select((r, i) => (r, i))) rb.r.IsChecked = _presets[rb.i].Id == S.LastPreset;
    }

    private static async Task<List<TweakDefinition>> PresetDefs(string id)
    {
        var ctx = SystemContext.Current ?? await SystemContext.BuildAsync();
        if (TweakEngine.Instance.Definitions.Count == 0) await Task.Run(() => TweakEngine.Instance.Rebuild(ctx));
        var defs = TweakEngine.Instance.Definitions.ToList();
        return await Task.Run(() => defs.Select(d => new TweakItemVM(d, TweakEngine.Instance.ComputeStatus(d, ctx)))
            .Where(v => v.CanApply && !v.HighRiskLocked && v.State == TweakStatus.NotApplied && id switch
            {
                "Balanced" => v.IsRecommended && v.Def.Risk == RiskLevel.Low,
                "Performance" => v.IsRecommended && v.Def.Risk <= RiskLevel.Medium,
                "Ultra" => v.Def.Risk <= RiskLevel.Medium && v.Status?.Rec.Level != RecLevel.NotRecommended && (v.IsRecommended || v.Def.Potential >= Impact.Medium),
                _ => false,
            }).Select(v => v.Def).ToList());
    }

    private async Task CountPresets()
    {
        foreach (var p in _presets.Where(p => p.Id != "Custom"))
        {
            try { var n = (await PresetDefs(p.Id)).Count; p.CountText.Text = Loc.F("Preset.Count", n); }
            catch { p.CountText.Text = ""; }
        }
    }

    private async Task ApplyPreset(string id)
    {
        if (id == "Custom") { S.LastPreset = id; AppSettings.Save(); MainWindow.Instance?.Navigate("tweak"); return; }
        var defs = await PresetDefs(id);
        if (defs.Count == 0) { Notifier.Show(Loc.T("Preset.Nothing")); return; }
        if (await TweakUi.ApplyManyAsync(defs)) { S.LastPreset = id; AppSettings.Save(); }
        _ = CountPresets();
    }

    // ---------------- Kopf-Aktionen / Erweitert
    public string VersionLine => $"Version {UpdateChecker.Current.ToString(3)}";
    public bool HasRepo => !string.IsNullOrWhiteSpace(S.UpdateRepository);

    private void ResetLook_Click(object sender, RoutedEventArgs e)
    {
        if (!ZeroDialog.Confirm(Loc.T("Set.ResetLook"), Loc.T("Set.ResetLookConfirm")).Ok) return;
        S.Theme = "DefaultDark"; S.LogoColor = "Theme"; S.Background = BackgroundMode.Animated; S.ReduceAnimations = false;
        AppSettings.Save(); ThemeManager.Apply(S.Theme);
        _init = true;
        ThemeWrap.Children.Clear(); BuildThemeTiles();
        LogoWrap.Children.Clear(); BuildLogoTiles();
        BgWrap.Children.Clear(); BuildBgTiles();
        _init = false;
        foreach (var n in new[] { nameof(IsCustomTheme), nameof(IsCustomLogo), nameof(ReduceAnimations) }) Raise(n);
        Notifier.Success(Loc.T("Set.ResetLookDone"));
    }

    private void SystemRestore_Click(object sender, RoutedEventArgs e)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Shell.System32, "rstrui.exe")) { UseShellExecute = true }); }
        catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    private void OpenRepo_Click(object sender, RoutedEventArgs e)
    {
        var repo = S.UpdateRepository.Trim().Trim('/');
        if (repo.Length > 0) Shell.OpenUrl(repo.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? repo : "https://github.com/" + repo);
    }

    public bool IsCustomTheme => S.Theme == "Custom";
    public bool IsCustomLogo => S.LogoColor == "Custom";
    public string CustomAccent { get => S.CustomAccent; set { if (ValidHex(value)) { S.CustomAccent = value; AppSettings.Save(); ThemeManager.Apply(S.Theme); } Raise(); } }
    public string CustomAccent2 { get => S.CustomAccent2; set { if (ValidHex(value)) { S.CustomAccent2 = value; AppSettings.Save(); ThemeManager.Apply(S.Theme); } Raise(); } }
    public string CustomBg { get => S.CustomBackground; set { if (ValidHex(value)) { S.CustomBackground = value; AppSettings.Save(); ThemeManager.Apply(S.Theme); } Raise(); } }
    public string CustomLogo { get => S.CustomLogoColor; set { if (ValidHex(value)) { S.CustomLogoColor = value; AppSettings.Save(); ThemeManager.ApplyLogo(); } Raise(); } }
    private static bool ValidHex(string v)
    {
        try { ColorConverter.ConvertFromString(v); return v.StartsWith('#'); }
        catch { Notifier.Warn(Loc.T("Set.InvalidColor")); return false; }
    }
    public bool ReduceAnimations { get => S.ReduceAnimations; set { S.ReduceAnimations = value; AppSettings.Save(); Raise(); } }

    // ---------------- Allgemein
    public bool StartWithWindows { get => Autostart.IsEnabled(); set { Autostart.Set(value); S.StartWithWindows = value; AppSettings.Save(); Raise(); } }
    public bool StartMinimized { get => S.StartMinimized; set { S.StartMinimized = value; AppSettings.Save(); if (Autostart.IsEnabled()) Autostart.Set(true); Raise(); } }
    public bool RunInBackground { get => S.RunInBackground; set { S.RunInBackground = value; AppSettings.Save(); Raise(); } }
    public bool MinimizeToTray { get => S.MinimizeToTray; set { S.MinimizeToTray = value; AppSettings.Save(); Raise(); } }
    public bool Notifications { get => S.Notifications; set { S.Notifications = value; AppSettings.Save(); Raise(); } }
    public bool AutoAnalysis { get => S.AutoAnalysis; set { S.AutoAnalysis = value; AppSettings.Save(); Raise(); } }
    public bool ConfirmMajor { get => S.ConfirmMajorChanges; set { S.ConfirmMajorChanges = value; AppSettings.Save(); Raise(); } }
    public bool CheckUpdates { get => S.CheckForUpdates; set { S.CheckForUpdates = value; AppSettings.Save(); Raise(); } }
    public string UpdateRepo { get => string.IsNullOrWhiteSpace(S.UpdateRepository) ? UpdateChecker.DefaultRepository : S.UpdateRepository; set { S.UpdateRepository = value.Trim(); AppSettings.Save(); Raise(); Raise(nameof(HasRepo)); } }
    public string UpdateStatus { get; private set; } = Loc.F("Set.CurrentVersion", UpdateChecker.Current.ToString(3));
    public string OverlayHotkey => S.Overlay.Hotkey;
    public bool BenchGpu { get => S.BenchmarkGpu; set { S.BenchmarkGpu = value; AppSettings.Save(); Raise(); } }
    public bool BenchDisk { get => S.BenchmarkDisk; set { S.BenchmarkDisk = value; AppSettings.Save(); Raise(); } }
    public string BenchPing { get => S.BenchmarkPingHost; set { S.BenchmarkPingHost = value.Trim(); AppSettings.Save(); Raise(); } }

    private void Lang_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_init || LangBox.SelectedItem is not ComboBoxItem { Tag: string lang }) return;
        S.Language = lang; AppSettings.Save();
        Loc.Instance.SetLanguage(lang);
        Notifier.Success(Loc.T("Set.LanguageChanged"));
    }

    private void Rp_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_init || RpBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        S.RestorePoints = Enum.Parse<RestorePointPolicy>(t); AppSettings.Save();
    }

    private void Bench_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_init || BenchBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        S.BenchmarkDuration = Enum.Parse<BenchmarkDuration>(t); AppSettings.Save();
    }

    private bool _updating;
    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        void Status(string s) { UpdateStatus = s; Raise(nameof(UpdateStatus)); }
        Status(Loc.T("Set.Checking"));
        var u = await UpdateChecker.CheckAsync();
        switch (u.State)
        {
            case UpdateChecker.State.UpToDate: Status(Loc.F("Set.UpToDate", UpdateChecker.Current.ToString(3))); Notifier.Success(UpdateStatus); return;
            case UpdateChecker.State.NoRelease: Status(Loc.F("Update.NoRelease", UpdateChecker.Repository)); return;
            case UpdateChecker.State.Error: Status(Loc.F("Update.Error", u.Error ?? "")); return;
        }
        Status(Loc.F("Update.Available", u.Version));
        // Nicht ueber das Setup installiert (portable EXE) oder kein Setup im Release: Release-Seite oeffnen
        if (!UpdateChecker.IsInstalled || u.AssetUrl == null)
        {
            var msg = u.AssetUrl == null ? Loc.F("Update.NoAsset", u.Version) : Loc.F("Update.Portable", u.Version);
            if (ZeroDialog.Confirm(Loc.T("Set.Updates"), msg, ok: Loc.T("Update.OpenButton")).Ok) Shell.OpenUrl(u.Url);
            return;
        }
        if (!ZeroDialog.Confirm(Loc.T("Set.Updates"), Loc.F("Update.Install", u.Version, UpdateChecker.Current.ToString(3), Fmt.Bytes(u.AssetSize)),
                                new[] { Loc.T("Update.InstallDetail1"), Loc.T("Update.InstallDetail2") }, Loc.T("Update.InstallButton")).Ok) return;
        _updating = true;
        try
        {
            var prog = new Progress<double>(p => Status(Loc.F("Update.Downloading", (p * 100).ToString("0"))));
            var setup = await UpdateChecker.DownloadAsync(u, prog, CancellationToken.None);
            Status(Loc.T("Update.Starting"));
            UpdateChecker.RunInstaller(setup);
            await Task.Delay(400);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            Log.Error("Update fehlgeschlagen", ex);
            Status(Loc.F("Update.Error", ex.Message));
            ZeroDialog.Error(Loc.T("Set.Updates"), ex.Message);
        }
        finally { _updating = false; }
    }

    private void EditOverlay_Click(object sender, RoutedEventArgs e) => MainWindow.Instance?.Navigate("extras", "overlay");

    // ---------------- Profil
    public bool IsAdmin => AuthService.Current?.IsAdmin == true;
    public string ProfileInfo { get; private set; } = "";
    public string AdminName
    {
        get => S.AdminDisplayName;
        set
        {
            var v = string.IsNullOrWhiteSpace(value) ? "Administrator" : value.Trim();
            S.AdminDisplayName = v; AppSettings.Save();
            if (AuthService.Current is { IsAdmin: true } s) { s.DisplayName = v; MainWindow.Instance?.RefreshUser(); }
            Raise();
        }
    }

    private void RefreshProfile()
    {
        var s = AuthService.Current;
        if (s == null) return;
        ProfileAvatar.NameText = s.DisplayName;
        ProfileAvatar.ImagePath = AuthService.AvatarPath(s);
        ProfileAvatar.Reload();
        ProfileInfo = s.IsAdmin ? Loc.T("Set.ProfileAdmin")
            : Loc.F("Set.ProfileUser", s.DisplayName, s.License?.EditionName ?? "", s.License?.Expires?.ToString("d", Loc.Instance.Culture) ?? Loc.T("Set.NoExpiry"));
        Issued = s.IsAdmin ? AuthService.IssuedLicenses().Take(8).Select(l => new KV(l.Licensee, $"{l.Issued:dd.MM.yyyy}{(l.Expires.HasValue ? " → " + l.Expires.Value.ToString("dd.MM.yyyy") : "")}")).ToList() : new();
        foreach (var n in new[] { nameof(IsAdmin), nameof(ProfileInfo), nameof(AdminName), nameof(Issued), nameof(AllowHighRisk), nameof(AboutTitle), nameof(AboutText) }) Raise(n);
    }

    private void ChooseAvatar_Click(object sender, RoutedEventArgs e)
    {
        var s = AuthService.Current; if (s == null) return;
        var dlg = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp", Title = Loc.T("Set.ChooseImage") };
        if (dlg.ShowDialog() != true) return;
        try
        {
            // Quadratisch zuschneiden und als PNG (256 px) speichern
            var src = new BitmapImage();
            src.BeginInit(); src.CacheOption = BitmapCacheOption.OnLoad; src.UriSource = new Uri(dlg.FileName); src.DecodePixelWidth = 512; src.EndInit();
            var side = Math.Min(src.PixelWidth, src.PixelHeight);
            var crop = new CroppedBitmap(src, new Int32Rect((src.PixelWidth - side) / 2, (src.PixelHeight - side) / 2, side, side));
            var scaled = new TransformedBitmap(crop, new ScaleTransform(256.0 / side, 256.0 / side));
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(scaled));
            using (var fs = File.Create(AuthService.AvatarPath(s))) enc.Save(fs);
            RefreshProfile(); MainWindow.Instance?.RefreshUser();
            Notifier.Success(Loc.T("Set.ImageSaved"));
        }
        catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    private void RemoveAvatar_Click(object sender, RoutedEventArgs e)
    {
        var s = AuthService.Current; if (s == null) return;
        try { File.Delete(AuthService.AvatarPath(s)); } catch { }
        RefreshProfile(); MainWindow.Instance?.RefreshUser();
    }

    // ---------------- Admin
    public List<KV> Issued { get; private set; } = new();
    private string _licensee = "";
    public string Licensee { get => _licensee; set => Set(ref _licensee, value); }
    private string _generated = "";
    public string GeneratedKey { get => _generated; set => Set(ref _generated, value); }

    public bool AllowHighRisk
    {
        get => S.AllowHighRiskForUsers;
        set
        {
            if (value && !S.AllowHighRiskForUsers && !ReAuth()) { Raise(); return; }
            S.AllowHighRiskForUsers = value; AppSettings.Save(); Raise();
        }
    }

    private static bool ReAuth()
    {
        var k = ZeroDialog.Prompt(Loc.T("Set.ReAuth"), Loc.T("Set.ReAuthText"), Loc.T("Login.AdminKey"), password: true);
        if (k == null) return false;
        if (AuthService.VerifyAdminKey(k)) return true;
        Notifier.Error(Loc.T("Auth.Err.AdminKey"));
        return false;
    }

    private void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Licensee)) { Notifier.Warn(Loc.T("Set.LicenseeMissing")); return; }
        if (AuthService.Current?.SigningKey == null)
        {
            var k = ZeroDialog.Prompt(Loc.T("Set.ReAuth"), Loc.T("Set.UnlockSigning"), Loc.T("Login.AdminKey"), password: true);
            if (k == null || !AuthService.UnlockSigning(k)) { Notifier.Error(Loc.T("Auth.Err.AdminKey")); return; }
        }
        var days = ExpiryBox.SelectedItem is ComboBoxItem { Tag: string t } && int.TryParse(t, out var d) && d > 0 ? d : 0;
        try
        {
            GeneratedKey = AuthService.IssueLicense(Licensee, days > 0 ? DateTime.UtcNow.AddDays(days) : null);
            RefreshProfile();
            Notifier.Success(Loc.F("Set.LicenseCreated", Licensee));
        }
        catch (Exception ex) { Notifier.Error(Loc.T(ex.Message)); }
    }

    private void CopyKey_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(GeneratedKey); Notifier.Success(Loc.T("Set.Copied")); } catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    private void ChangeKey_Click(object sender, RoutedEventArgs e)
    {
        var cur = ZeroDialog.Prompt(Loc.T("Set.ChangeAdminKey"), Loc.T("Set.CurrentKey"), Loc.T("Login.AdminKey"), password: true);
        if (cur == null) return;
        if (!AuthService.UnlockSigning(cur)) { Notifier.Error(Loc.T("Auth.Err.AdminKey")); return; }
        var n1 = ZeroDialog.Prompt(Loc.T("Set.ChangeAdminKey"), Loc.T("Set.NewKey"), Loc.T("Login.AdminKeyNew"), password: true);
        if (n1 == null) return;
        var n2 = ZeroDialog.Prompt(Loc.T("Set.ChangeAdminKey"), Loc.T("Set.RepeatKey"), Loc.T("Login.AdminKeyRepeat"), password: true);
        if (n1 != n2) { Notifier.Error(Loc.T("Auth.Err.KeyMismatch")); return; }
        try
        {
            AuthService.SetAdminKey(n1, AuthService.Current?.SigningKey);
            Notifier.Success(Loc.T("Set.KeyChanged"));
        }
        catch (ArgumentException ex) { Notifier.Error(Loc.T(ex.Message)); }
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) => Shell.OpenFolder(AppPaths.DataDir);
    private void OpenLogs_Click(object sender, RoutedEventArgs e) => Shell.OpenFolder(AppPaths.Logs);

    private void ShowLog_Click(object sender, RoutedEventArgs e) =>
        ZeroDialog.Info(Loc.T("Set.ShowLog"), Log.CurrentFile, Log.RecentEntries.TakeLast(60).Reverse().Select(l => $"{l.Time:HH:mm:ss} [{l.Level}] {l.Message.Split('\n')[0]}"));

    // ------------------------------------------------ Tweak-Profile (Export / Import mit Vorschau)
    private void ExportProfile_Click(object sender, RoutedEventArgs e)
    {
        var f = TweakProfile.Export();
        if (f.Tweaks.Count == 0) { ZeroDialog.Info(Loc.T("Profile.Export"), Loc.T("Profile.NothingToExport")); return; }
        var dlg = new SaveFileDialog { Filter = "ZERO OPTIMIZE Profil (*.zoprofile.json)|*.zoprofile.json|JSON (*.json)|*.json", FileName = $"zero-tweaks-{DateTime.Now:yyyy-MM-dd}.zoprofile.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            TweakProfile.Save(dlg.FileName, f);
            Notifier.Success(Loc.F("Profile.Exported", f.Tweaks.Count));
            Log.Info($"Tweak-Profil exportiert: {f.Tweaks.Count} Tweaks -> {dlg.FileName}");
        }
        catch (Exception ex) { ZeroDialog.Error(Loc.T("Profile.Export"), ex.Message); }
    }

    private async void ImportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "ZERO OPTIMIZE Profil (*.zoprofile.json;*.json)|*.zoprofile.json;*.json" };
        if (dlg.ShowDialog() != true) return;
        TweakProfileFile f;
        try { f = TweakProfile.Load(dlg.FileName); }
        catch (Exception ex) { ZeroDialog.Error(Loc.T("Profile.Import"), ex.Message); return; }
        var items = await TweakProfile.PreviewAsync(f);
        var ready = items.Where(i => i.State == ImportState.Ready && i.Def != null).ToList();
        var details = new List<string>();
        foreach (var grp in items.GroupBy(i => i.State).OrderBy(g => g.Key))
            foreach (var i in grp)
                details.Add($"{Loc.T("Profile.State." + i.State)}: {i.Def?.Name.ToString() ?? i.Entry.Name}" + (i.State is ImportState.Ready ? (i.NeedsAdmin ? " (" + Loc.T("Tweak.AdminNeeded") + ")" : "") : " – " + i.Detail));
        var summary = Loc.F("Profile.Summary", ready.Count, items.Count(i => i.State == ImportState.AlreadyApplied), items.Count(i => i.State is ImportState.NotAvailable or ImportState.Incompatible),
                            items.Count(i => i.State == ImportState.Conflict), items.Count(i => i.State == ImportState.Locked));
        if (ready.Count == 0) { ZeroDialog.Info(Loc.T("Profile.PreviewTitle"), summary, details); return; }
        if (!ZeroDialog.Confirm(Loc.T("Profile.PreviewTitle"), summary, details, Loc.F("Profile.ApplyN", ready.Count)).Ok) return;
        await TweakUi.ApplyManyAsync(ready.Select(i => i.Def!).ToList());
    }

    private void ExportDiag_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"ZeroOptimize-Diagnose-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
            using (var zip = ZipFile.Open(target, ZipArchiveMode.Create))
            {
                foreach (var f in Directory.GetFiles(AppPaths.Logs, "*.log")) zip.CreateEntryFromFile(f, "logs/" + Path.GetFileName(f));
                foreach (var f in new[] { AppPaths.TweakStateFile, AppPaths.ChangeLogFile, AppPaths.BenchmarkFile, AppPaths.SettingsFile }.Where(File.Exists))
                    zip.CreateEntryFromFile(f, "state/" + Path.GetFileName(f));
                var hw = Monitoring.HardwareInfo.Cached;
                if (hw != null) using (var w = new StreamWriter(zip.CreateEntry("system.json").Open())) w.Write(System.Text.Json.JsonSerializer.Serialize(hw, JsonStore.Options));
            }
            Notifier.Success(Loc.F("Set.DiagExported", target));
            Shell.OpenFolder(Path.GetDirectoryName(target)!);
        }
        catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (Tweaks.TweakEngine.Instance.Applied.Count > 0) { ZeroDialog.Info(Loc.T("Set.Reset"), Loc.T("Set.ResetBlocked")); return; }
        if (!ReAuth()) return;
        if (!ZeroDialog.Confirm(Loc.T("Set.Reset"), Loc.T("Set.ResetConfirm"), danger: true).Ok) return;
        try
        {
            foreach (var f in new[] { AppPaths.SettingsFile, AppPaths.BenchmarkFile, AppPaths.GamesFile, AppPaths.AnalysisFile }) if (File.Exists(f)) File.Delete(f);
            AppSettings.Load(); ThemeManager.Apply(AppSettings.Current.Theme);
            Notifier.Success(Loc.T("Set.ResetDone"));
        }
        catch (Exception ex) { Notifier.Error(ex.Message); }
    }

    // ---------------- Info
    public string AboutTitle => $"ZERO OPTIMIZE v{UpdateChecker.Current.ToString(3)}";
    public string AboutText => Loc.F("Set.About", AppPaths.Portable ? Loc.T("Set.Portable") : Loc.T("Set.Installed"), AppPaths.DataDir);

    protected override void OnLanguageChanged()
    {
        BgWrap.Children.Clear(); BuildBgTiles();
        BuildPresets(); _ = CountPresets();
        RefreshProfile();
        base.OnLanguageChanged();
    }
}
