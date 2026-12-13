using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace ZeroOptimize.Localization;

/// <summary>Zweisprachiger Text (Deutsch/Englisch) fuer Inhalte wie Tweak-Beschreibungen.</summary>
public readonly record struct LText(string De, string En)
{
    public override string ToString() => Loc.Instance.Language == "en" ? En : De;
    public static implicit operator string(LText t) => t.ToString();
    public static implicit operator LText((string De, string En) t) => new(t.De, t.En);
}

/// <summary>Laufzeit-Lokalisierung. Sprachwechsel aktualisiert alle gebundenen Texte sofort.</summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public string Language { get; private set; } = "de";
    public CultureInfo Culture { get; private set; } = new("de-DE");

    public string this[string key] => T(key);

    public static string T(string key)
    {
        if (Strings.All.TryGetValue(key, out var v)) return Instance.Language == "en" ? v.En : v.De;
        return key;
    }

    public static string F(string key, params object[] args)
    {
        try { return string.Format(Instance.Culture, T(key), args); } catch { return T(key); }
    }

    public static LText L(string de, string en) => new(de, en);

    public void SetLanguage(string lang)
    {
        lang = lang == "en" ? "en" : "de";
        Language = lang;
        Culture = new CultureInfo(lang == "en" ? "en-US" : "de-DE");
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke();
    }
}

/// <summary>XAML: Text="{l:T Nav.Info}"</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) { Key = key; }
    [ConstructorArgument("key")] public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider sp)
    {
        var b = new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
        return b.ProvideValue(sp);
    }
}
