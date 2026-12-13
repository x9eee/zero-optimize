using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace ZeroOptimize.UI;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; Raise(n); return true;
    }
    protected void RaiseAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _run; private readonly Func<object?, bool>? _can;
    public RelayCommand(Action<object?> run, Func<object?, bool>? can = null) { _run = run; _can = can; }
    public RelayCommand(Action run) : this(_ => run()) { }
    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
    public bool CanExecute(object? p) => _can?.Invoke(p) ?? true;
    public void Execute(object? p) { try { _run(p); } catch (Exception ex) { Log.Error("Befehl fehlgeschlagen", ex); Notifier.Error(ex.Message); } }
}

/// <summary>Basis fuer alle Seiten: eigener DataContext, Lebenszyklus beim Ein-/Ausblenden (Monitore nur bei Sichtbarkeit).</summary>
public abstract class PageBase : UserControl, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; Raise(n); return true;
    }
    protected PageBase() { DataContext = this; Loc.Instance.LanguageChanged += () => Dispatcher.BeginInvoke(OnLanguageChanged); }
    public virtual void OnShown() { }
    public virtual void OnHidden() { }
    /// <summary>Optionale eigene Kopfleiste (ersetzt das Status-Banner, z. B. Suche auf der Tweak-Seite).</summary>
    public virtual FrameworkElement? TopBar => null;
    /// <summary>Seitenkopf (Symbol, Titel, Untertitel) anzeigen.</summary>
    public virtual bool ShowHeader => true;
    /// <summary>Optionale Aktionen rechts im Seitenkopf.</summary>
    public virtual FrameworkElement? HeaderActions => null;
    protected virtual void OnLanguageChanged() { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty)); }
    protected void Ui(Action a) { if (Dispatcher.CheckAccess()) a(); else Dispatcher.BeginInvoke(a); }
}

public static class NavArt
{
    private static readonly Dictionary<string, ImageSource> Cache = new();
    public static ImageSource Get(string name)
    {
        if (Cache.TryGetValue(name, out var s)) return s;
        var bi = new System.Windows.Media.Imaging.BitmapImage();
        var path = name.StartsWith("assets/", StringComparison.OrdinalIgnoreCase) ? name : "Assets/" + name;
        bi.BeginInit(); bi.UriSource = new Uri($"pack://application:,,,/{path}", UriKind.Absolute);
        if (path.Contains("covers/", StringComparison.OrdinalIgnoreCase)) bi.DecodePixelWidth = 640; bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze();
        return Cache[name] = bi;
    }
    public static ImageSource ForPage(string key) => Get("Nav/" + key switch
    {
        "tweak" => "wrench", "background" => "layers", "storage" => "drive", "remove" => "bin", "extras" => "cube", "games" => "gamepad", "settings" => "gear", _ => "home",
    } + ".png");
}

/// <summary>
/// Kachelbilder: 1) eigenes Bild des Nutzers, 2) Artwork des installierten Spiels (lokaler Launcher-Cache), 3) eingebaute Illustration.
/// </summary>
public static class TileImages
{
    public static event Action? Changed;
    public static string Dir => Path.Combine(AppPaths.Profiles, "tiles");

    public static string? CustomPath(string kind)
    {
        try { return Directory.Exists(Dir) ? Directory.GetFiles(Dir, kind.ToLowerInvariant() + ".*").FirstOrDefault() : null; }
        catch { return null; }
    }

    // ---------------- mitgelieferte Cover (Assets/Covers/<spiel>-<n>.jpg|png), dynamisch aus den WPF-Ressourcen gelesen
    private static Dictionary<string, List<string>>? _covers;
    private static string CoverPrefix(string kind) => kind switch { "Fortnite" => "fortnite", "Valorant" => "valorant", "Gta" => "gta", _ => kind.ToLowerInvariant() };

    public static IReadOnlyList<string> Covers(string kind)
    {
        if (_covers == null)
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var asm = Application.ResourceAssembly ?? typeof(TileImages).Assembly;
                using var s = asm.GetManifestResourceStream(asm.GetName().Name + ".g.resources");
                if (s != null)
                {
                    using var r = new System.Resources.ResourceReader(s);
                    foreach (System.Collections.DictionaryEntry e in r)
                    {
                        var key = (string)e.Key;
                        if (!key.StartsWith("assets/covers/", StringComparison.OrdinalIgnoreCase)) continue;
                        var file = key["assets/covers/".Length..];
                        var dash = file.IndexOf('-');
                        if (dash <= 0) continue;
                        var game = file[..dash];
                        if (!map.TryGetValue(game, out var l)) map[game] = l = new List<string>();
                        l.Add(key);
                    }
                }
            }
            catch (Exception ex) { Log.Warn("Cover-Ressourcen nicht lesbar: " + ex.Message); }
            foreach (var l in map.Values) l.Sort(StringComparer.OrdinalIgnoreCase);
            _covers = map;
        }
        return _covers.TryGetValue(CoverPrefix(kind), out var list) ? list : Array.Empty<string>();
    }

    public static bool HasMultipleCovers(string kind) => CustomPath(kind) == null && Covers(kind).Count > 1;

    public static void NextCover(string kind)
    {
        var n = Covers(kind).Count;
        if (n < 2) return;
        var map = AppSettings.Current.CoverChoice;
        map[kind] = ((map.TryGetValue(kind, out var i) ? i : 0) + 1) % n;
        AppSettings.Save();
        Changed?.Invoke();
    }

    public static ImageSource Get(string kind)
    {
        if (CustomPath(kind) is { } custom && Load(custom) is { } c) return c;
        var covers = Covers(kind);
        if (covers.Count > 0)
        {
            var idx = AppSettings.Current.CoverChoice.TryGetValue(kind, out var i) ? Math.Clamp(i, 0, covers.Count - 1) : 0;
            try { return NavArt.Get(covers[idx]); } catch { }
        }
        var gameId = kind switch { "Fortnite" => "fortnite", "Valorant" => "valorant", "Gta" => "gta5", _ => null };
        if (gameId != null && ZeroOptimize.Analysis.SystemContext.Current?.Games.FirstOrDefault(g => g.Known?.Id == gameId) is { } game)
            foreach (var p in new[] { game.HeroPath, game.CoverPath })
                if (p != null && File.Exists(p) && Load(p) is { } img) return img;
        return NavArt.Get($"Art/tile-{kind.ToLowerInvariant()}.jpg");
    }

    private static ImageSource? Load(string path)
    {
        try
        {
            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit();
            bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bi.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.DecodePixelWidth = 520;
            bi.EndInit(); bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    public static void Set(string kind, string source)
    {
        Directory.CreateDirectory(Dir);
        Reset(kind, raise: false);
        File.Copy(source, Path.Combine(Dir, kind.ToLowerInvariant() + Path.GetExtension(source).ToLowerInvariant()), true);
        Changed?.Invoke();
    }

    public static void Reset(string kind, bool raise = true)
    {
        try { if (Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir, kind.ToLowerInvariant() + ".*")) File.Delete(f); } catch { }
        if (raise) Changed?.Invoke();
    }
}

public static class UiRes
{
    public static Brush Brush(string key) => Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    public static Brush Severity(Tweaks.CheckSeverity s) => Brush(s switch
    {
        Tweaks.CheckSeverity.Ok => "Brush.Success", Tweaks.CheckSeverity.Warning => "Brush.Warning", Tweaks.CheckSeverity.Problem => "Brush.Danger", _ => "Brush.Info",
    });
    public static Brush Risk(Tweaks.RiskLevel r) => Brush(r switch { Tweaks.RiskLevel.Low => "Brush.Success", Tweaks.RiskLevel.Medium => "Brush.Warning", _ => "Brush.Danger" });
    public static Brush Soft(string key) => Brush(key.Replace("Brush.", "Brush.") + "Soft");
}

public sealed class BoolToVisConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
    {
        var b = v switch { bool x => x, int i => i != 0, string s => !string.IsNullOrEmpty(s), null => false, _ => true };
        if (p is string ps && ps == "invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c) => v is bool b ? !b : true;
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => v is bool b ? !b : false;
}

/// <summary>Wert 0..100 -> Breite relativ zur Parameter-Breite.</summary>
public sealed class PctWidthConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
    {
        var max = double.TryParse(p?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : 100;
        var val = v is double d && !double.IsNaN(d) ? d : 0;
        return Math.Max(0, Math.Min(max, max * val / 100));
    }
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

// ------------------------------------------------------------- Benachrichtigungen

public enum ToastKind { Info, Success, Warning, Error }

public sealed class ToastItem : Observable
{
    public string Text { get; init; } = "";
    public ToastKind Kind { get; init; }
    public Brush Accent => UiRes.Brush(Kind switch { ToastKind.Success => "Brush.Success", ToastKind.Warning => "Brush.Warning", ToastKind.Error => "Brush.Danger", _ => "Brush.Accent" });
    public Geometry Icon => Kind switch { ToastKind.Success => Controls.Icons.Check, ToastKind.Warning => Controls.Icons.Warning, ToastKind.Error => Controls.Icons.X, _ => Controls.Icons.InfoCircle };
}

/// <summary>In-App-Toasts (unten rechts) + Tray-Sprechblase, wenn das Fenster verborgen ist.</summary>
public static class Notifier
{
    public static ObservableCollection<ToastItem> Items { get; } = new();
    public static event Action<string, ToastKind>? Tray;

    public static void Show(string text, ToastKind kind = ToastKind.Info)
    {
        var app = Application.Current;
        if (app == null) return;
        app.Dispatcher.BeginInvoke(async () =>
        {
            var t = new ToastItem { Text = text, Kind = kind };
            Items.Add(t);
            while (Items.Count > 4) Items.RemoveAt(0);
            var main = app.MainWindow;
            if (AppSettings.Current.Notifications && (main == null || !main.IsVisible || main.WindowState == WindowState.Minimized)) Tray?.Invoke(text, kind);
            await Task.Delay(kind == ToastKind.Error ? 7000 : 4200);
            Items.Remove(t);
        });
    }
    public static void Success(string t) => Show(t, ToastKind.Success);
    public static void Warn(string t) => Show(t, ToastKind.Warning);
    public static void Error(string t) => Show(t, ToastKind.Error);
}
