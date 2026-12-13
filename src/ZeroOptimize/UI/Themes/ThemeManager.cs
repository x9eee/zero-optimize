using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ZeroOptimize.UI.Themes;

public enum ParticleStyle { Dots, Snow, Embers, Grid, Rain, Sparks, Stars }

/// <summary>Thematische Kartendekoration (nur am Rand, nie ueber Inhalten).</summary>
public enum ThemeDecor { None, Winter, Christmas, Halloween, Bloodmoon, Midnight, Cyberpunk, Neon }

public sealed class ThemePalette
{
    public string Id { get; init; } = "";
    public LText Name { get; init; }
    public Color Bg, Bg2, Panel, Card, CardHover, Border, BorderStrong, Accent, Accent2, Text, Text2, Text3;
    public Color Success = Hex("#2EE59D"), Warning = Hex("#FFB547"), Danger = Hex("#FF5470"), Info = Hex("#4CC9FF");
    public ParticleStyle Particles = ParticleStyle.Dots;
    public ThemeDecor Decor = ThemeDecor.None;
    /// <summary>Optionaler Mond im Hintergrund (Farbe).</summary>
    public Color? Moon;
    public Color[] Orbs = Array.Empty<Color>();
    public double AnimationSpeed = 1.0;

    public static Color Hex(string h) => (Color)ColorConverter.ConvertFromString(h);
}

/// <summary>Wendet Themes zur Laufzeit an: Farben, Rahmen, Glow, Hintergrund-Elemente und Animationen.</summary>
public static class ThemeManager
{
    public static event Action? ThemeChanged;
    public static ThemePalette Current { get; private set; } = Build("DefaultDark");

    public static readonly string[] ThemeIds = { "DefaultDark", "Winter", "Christmas", "Halloween", "Bloodmoon", "Midnight", "Cyberpunk", "NeonPurple", "NeonBlue", "Custom" };

    public static ThemePalette Build(string id)
    {
        Color H(string s) => ThemePalette.Hex(s);
        var s = AppSettings.Current;
        return id switch
        {
            "Winter" => new ThemePalette
            {
                Id = id, Name = Loc.L("WINTER EDITION", "WINTER EDITION"),
                Bg = H("#060B13"), Bg2 = H("#0B1626"), Panel = H("#0A121E"), Card = H("#0E1928"), CardHover = H("#132235"),
                Border = H("#1B2B40"), BorderStrong = H("#29405E"), Accent = H("#8FD3FF"), Accent2 = H("#E9F6FF"),
                Text = H("#EEF6FF"), Text2 = H("#A9BED6"), Text3 = H("#6F86A2"), Particles = ParticleStyle.Snow, Decor = ThemeDecor.Winter,
                Orbs = new[] { H("#3AA0FF"), H("#9FE3FF"), H("#5B7CFF") }, AnimationSpeed = 0.7,
            },
            "Christmas" => new ThemePalette
            {
                Id = id, Name = Loc.L("CHRISTMAS", "CHRISTMAS"),
                Bg = H("#070A08"), Bg2 = H("#16100C"), Panel = H("#0C110D"), Card = H("#121912"), CardHover = H("#192418"),
                Border = H("#26342A"), BorderStrong = H("#46593F"), Accent = H("#FF3B4E"), Accent2 = H("#FFD166"),
                Text = H("#FFF7F0"), Text2 = H("#D9C8B8"), Text3 = H("#8F8172"), Particles = ParticleStyle.Snow, Decor = ThemeDecor.Christmas,
                Orbs = new[] { H("#E3263A"), H("#1FA35C"), H("#FFB62E") }, AnimationSpeed = 0.6,
            },
            "Bloodmoon" => new ThemePalette
            {
                Id = id, Name = Loc.L("BLOODMOON", "BLOODMOON"),
                Bg = H("#070203"), Bg2 = H("#1C0507"), Panel = H("#0E0405"), Card = H("#150608"), CardHover = H("#20090C"),
                Border = H("#3A1116"), BorderStrong = H("#651B22"), Accent = H("#FF2E3B"), Accent2 = H("#FF8A4C"),
                Text = H("#FFEFEF"), Text2 = H("#D8ABAE"), Text3 = H("#8F6467"), Particles = ParticleStyle.Embers, Decor = ThemeDecor.Bloodmoon,
                Moon = H("#FF3B30"), Orbs = new[] { H("#C4121F"), H("#FF4A2E"), H("#5A0610") }, AnimationSpeed = 0.75,
            },
            "Midnight" => new ThemePalette
            {
                Id = id, Name = Loc.L("MIDNIGHT", "MIDNIGHT"),
                Bg = H("#02040A"), Bg2 = H("#0A1030"), Panel = H("#060A18"), Card = H("#0A1022"), CardHover = H("#101831"),
                Border = H("#192447"), BorderStrong = H("#2C3C72"), Accent = H("#7AA2FF"), Accent2 = H("#C9D6FF"),
                Text = H("#EEF2FF"), Text2 = H("#A9B4D6"), Text3 = H("#6C779C"), Particles = ParticleStyle.Stars, Decor = ThemeDecor.Midnight,
                Moon = H("#E6EDFF"), Orbs = new[] { H("#2A3FA8"), H("#5B7CFF"), H("#14204F") }, AnimationSpeed = 0.5,
            },
            "Halloween" => new ThemePalette
            {
                Id = id, Name = Loc.L("HALLOWEEN EDITION", "HALLOWEEN EDITION"),
                Bg = H("#0B0706"), Bg2 = H("#170C08"), Panel = H("#120B09"), Card = H("#19110D"), CardHover = H("#241811"),
                Border = H("#33221A"), BorderStrong = H("#4E3122"), Accent = H("#FF7A1A"), Accent2 = H("#A25CFF"),
                Text = H("#FFF1E6"), Text2 = H("#D2B4A0"), Text3 = H("#8F7464"), Particles = ParticleStyle.Embers, Decor = ThemeDecor.Halloween,
                Moon = H("#FFB347"), Orbs = new[] { H("#FF6A00"), H("#8E3CFF"), H("#FF2E4D") }, AnimationSpeed = 0.9,
            },
            "Cyberpunk" => new ThemePalette
            {
                Id = id, Name = Loc.L("CYBERPUNK", "CYBERPUNK"),
                Bg = H("#07070B"), Bg2 = H("#100F1A"), Panel = H("#0C0C13"), Card = H("#12121C"), CardHover = H("#1A1A28"),
                Border = H("#25233A"), BorderStrong = H("#3B3760"), Accent = H("#FCEE0A"), Accent2 = H("#00F0FF"),
                Text = H("#F4F4F8"), Text2 = H("#B8B6CC"), Text3 = H("#7A7894"), Particles = ParticleStyle.Grid, Decor = ThemeDecor.Cyberpunk,
                Orbs = new[] { H("#FF003C"), H("#00F0FF"), H("#FCEE0A") }, AnimationSpeed = 1.2,
            },
            "NeonPurple" => new ThemePalette
            {
                Id = id, Name = Loc.L("NEON EDITION", "NEON EDITION"),
                Bg = H("#08060E"), Bg2 = H("#130B22"), Panel = H("#0D0916"), Card = H("#140E21"), CardHover = H("#1C142E"),
                Border = H("#2A1F42"), BorderStrong = H("#46306E"), Accent = H("#C04CFF"), Accent2 = H("#FF3FB8"),
                Text = H("#F7F0FF"), Text2 = H("#C3B3DC"), Text3 = H("#8573A3"), Particles = ParticleStyle.Sparks, Decor = ThemeDecor.Neon,
                Orbs = new[] { H("#B14CFF"), H("#FF4CD2"), H("#6A3DFF") }, AnimationSpeed = 1.0,
            },
            "NeonBlue" => new ThemePalette
            {
                Id = id, Name = Loc.L("NEON BLUE", "NEON BLUE"),
                Bg = H("#05080F"), Bg2 = H("#081428"), Panel = H("#081020"), Card = H("#0C1629"), CardHover = H("#112038"),
                Border = H("#182A48"), BorderStrong = H("#234272"), Accent = H("#2E7BFF"), Accent2 = H("#00E5FF"),
                Text = H("#EEF5FF"), Text2 = H("#A6BAD9"), Text3 = H("#6A80A6"), Particles = ParticleStyle.Rain, Decor = ThemeDecor.Neon,
                Orbs = new[] { H("#2E7BFF"), H("#00E5FF"), H("#3D3DFF") }, AnimationSpeed = 1.0,
            },
            "Custom" => CustomTheme(s),
            _ => new ThemePalette
            {
                Id = "DefaultDark", Name = Loc.L("DEFAULT DARK", "DEFAULT DARK"),
                Bg = H("#05030B"), Bg2 = H("#170A33"), Panel = H("#0B0716"), Card = H("#110A21"), CardHover = H("#190F31"),
                Border = H("#271746"), BorderStrong = H("#4C2A8F"), Accent = H("#8F3DFF"), Accent2 = H("#D24BFF"),
                Text = H("#F5F0FF"), Text2 = H("#B9AAD8"), Text3 = H("#7C6CA0"), Particles = ParticleStyle.Sparks,
                Orbs = new[] { H("#7A2CFF"), H("#C03BFF"), H("#3A1690") }, AnimationSpeed = 1.0,
            },
        };
    }

    private static ThemePalette CustomTheme(AppSettings s)
    {
        Color Safe(string hex, string fb) { try { return ThemePalette.Hex(hex); } catch { return ThemePalette.Hex(fb); } }
        var a = Safe(s.CustomAccent, "#7C5CFF");
        var a2 = Safe(s.CustomAccent2, "#23D5FF");
        var bg = Safe(s.CustomBackground, "#07090D");
        Color Lift(Color c, double amt) => Color.FromRgb((byte)Math.Min(255, c.R + 255 * amt), (byte)Math.Min(255, c.G + 255 * amt), (byte)Math.Min(255, c.B + 255 * amt));
        return new ThemePalette
        {
            Id = "Custom", Name = Loc.L("CUSTOM THEME", "CUSTOM THEME"),
            Bg = bg, Bg2 = Mix(bg, a, 0.10), Panel = Lift(bg, 0.015), Card = Lift(bg, 0.035), CardHover = Lift(bg, 0.06),
            Border = Mix(Lift(bg, 0.07), a, 0.10), BorderStrong = Mix(Lift(bg, 0.12), a, 0.25), Accent = a, Accent2 = a2,
            Text = ThemePalette.Hex("#EEF1F8"), Text2 = ThemePalette.Hex("#A7B0C2"), Text3 = ThemePalette.Hex("#6E788C"),
            Particles = ParticleStyle.Dots, Orbs = new[] { a, a2, Mix(a, a2, 0.5) },
        };
    }

    public static Color Mix(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    public static Color LogoColor()
    {
        var s = AppSettings.Current;
        return s.LogoColor switch
        {
            "Purple" => ThemePalette.Hex("#8B6CFF"),
            "Blue" => ThemePalette.Hex("#2E8BFF"),
            "Red" => ThemePalette.Hex("#FF3B55"),
            "Green" => ThemePalette.Hex("#22E58B"),
            "White" => ThemePalette.Hex("#F2F5FA"),
            "Orange" => ThemePalette.Hex("#FF8A1F"),
            "Custom" => SafeHex(s.CustomLogoColor, Current.Accent),
            _ => Current.Accent,
        };
    }

    private static Color SafeHex(string h, Color fb) { try { return ThemePalette.Hex(h); } catch { return fb; } }

    public static void Apply(string id)
    {
        var p = Build(id);
        Current = p;
        var r = Application.Current.Resources;
        void C(string key, Color c) { r["Color." + key] = c; var b = new SolidColorBrush(c); b.Freeze(); r["Brush." + key] = b; }
        C("Bg", p.Bg); C("Bg2", p.Bg2); C("Panel", p.Panel); C("Card", p.Card); C("CardHover", p.CardHover);
        C("Border", p.Border); C("BorderStrong", p.BorderStrong); C("Accent", p.Accent); C("Accent2", p.Accent2);
        C("Text", p.Text); C("Text2", p.Text2); C("Text3", p.Text3);
        C("Success", p.Success); C("Warning", p.Warning); C("Danger", p.Danger); C("Info", p.Info);
        C("AccentSoft", WithAlpha(p.Accent, 0x26)); C("AccentFaint", WithAlpha(p.Accent, 0x12));
        C("SuccessSoft", WithAlpha(p.Success, 0x22)); C("WarningSoft", WithAlpha(p.Warning, 0x22));
        C("DangerSoft", WithAlpha(p.Danger, 0x22)); C("InfoSoft", WithAlpha(p.Info, 0x22));
        C("PanelGlass", WithAlpha(p.Panel, 0xD8)); C("CardGlass", WithAlpha(p.Card, 0xCC));
        C("AccentLine", WithAlpha(p.Accent, 0x8C)); C("Inset", WithAlpha(Mix(p.Bg, p.Accent, 0.035), 0xD9));
        C("Accent2Soft", WithAlpha(p.Accent2, 0x26)); C("Hairline", WithAlpha(Colors.White, 0x0F));
        // Lesbare Schrift auf Akzentflaechen (helle Themes wie Winter/Cyberpunk -> dunkle Schrift)
        static double Lum(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
        C("OnAccent", Lum(Mix(p.Accent, p.Accent2, 0.4)) > 0.6 ? Color.FromRgb(0x0A, 0x08, 0x14) : Colors.White);

        var grad = new LinearGradientBrush(p.Accent, p.Accent2, new Point(0, 0), new Point(1, 1)); grad.Freeze();
        r["Brush.AccentGradient"] = grad;
        var gradH = new LinearGradientBrush(p.Accent, p.Accent2, new Point(0, 0.5), new Point(1, 0.5)); gradH.Freeze();
        r["Brush.AccentGradientH"] = gradH;
        // Primaer-Buttons: kraeftiger Verlauf mit hellem Glanz oben
        var btn = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Mix(p.Accent, Colors.White, 0.12), 0), new GradientStop(p.Accent, 0.45), new GradientStop(Mix(p.Accent, p.Accent2, 0.85), 1),
        }, new Point(0, 0), new Point(1, 1)); btn.Freeze();
        r["Brush.ButtonPrimary"] = btn;
        var nav = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(p.Accent, 0x66), 0), new GradientStop(WithAlpha(p.Accent, 0x26), 0.55), new GradientStop(WithAlpha(p.Accent2, 0x14), 1),
        }, new Point(0, 0.5), new Point(1, 0.5)); nav.Freeze();
        r["Brush.NavSelected"] = nav;
        var navBorder = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Mix(p.Accent, Colors.White, 0.25), 0), new GradientStop(p.Accent, 0.4), new GradientStop(WithAlpha(p.Accent2, 0x55), 1),
        }, new Point(0, 0), new Point(1, 1)); navBorder.Freeze();
        r["Brush.NavSelectedBorder"] = navBorder;
        var bgGrad = new LinearGradientBrush(new GradientStopCollection { new GradientStop(p.Bg2, 0), new GradientStop(p.Bg, 0.55), new GradientStop(p.Bg, 1) }, new Point(0, 0), new Point(1, 1)); bgGrad.Freeze();
        r["Brush.BgGradient"] = bgGrad;
        var cardGrad = new LinearGradientBrush(Mix(p.Card, p.Accent, 0.05), p.Card, new Point(0, 0), new Point(0, 1)); cardGrad.Freeze();
        r["Brush.CardGradient"] = cardGrad;
        // Karten: leicht transparent (Glas), violetter Lichtschein oben links, dunkler zur Ecke unten rechts
        var cardBg = new RadialGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(Mix(p.Card, p.Accent, 0.20), 0xF2), 0),
            new GradientStop(WithAlpha(Mix(p.Card, p.Accent, 0.05), 0xEB), 0.55),
            new GradientStop(WithAlpha(Mix(p.Card, p.Bg, 0.35), 0xEB), 1),
        }) { Center = new Point(0.1, 0), GradientOrigin = new Point(0.1, 0), RadiusX = 1.1, RadiusY = 1.4 }; cardBg.Freeze();
        r["Brush.CardBg"] = cardBg;
        var cardBgHover = new RadialGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(Mix(p.CardHover, p.Accent, 0.28), 0xF5), 0),
            new GradientStop(WithAlpha(Mix(p.CardHover, p.Accent, 0.08), 0xF0), 0.55),
            new GradientStop(WithAlpha(Mix(p.CardHover, p.Bg, 0.30), 0xF0), 1),
        }) { Center = new Point(0.1, 0), GradientOrigin = new Point(0.1, 0), RadiusX = 1.1, RadiusY = 1.4 }; cardBgHover.Freeze();
        r["Brush.CardBgHover"] = cardBgHover;
        var cardBorder = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(p.Accent, 0x8C), 0), new GradientStop(WithAlpha(p.BorderStrong, 0x99), 0.25),
            new GradientStop(WithAlpha(p.Border, 0xCC), 0.6), new GradientStop(WithAlpha(p.Accent2, 0x55), 1),
        }, new Point(0, 0), new Point(1, 1)); cardBorder.Freeze();
        r["Brush.CardBorder"] = cardBorder;
        var cardBorderHover = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Mix(p.Accent, Colors.White, 0.2), 0), new GradientStop(WithAlpha(p.Accent, 0xCC), 0.3),
            new GradientStop(WithAlpha(p.BorderStrong, 0xCC), 0.65), new GradientStop(WithAlpha(p.Accent2, 0x99), 1),
        }, new Point(0, 0), new Point(1, 1)); cardBorderHover.Freeze();
        r["Brush.CardBorderHover"] = cardBorderHover;
        var side = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(Mix(p.Bg, p.Accent, 0.10), 0xF0), 0), new GradientStop(WithAlpha(p.Bg, 0xE6), 0.5), new GradientStop(WithAlpha(Mix(p.Bg, p.Accent, 0.06), 0xF0), 1),
        }, new Point(0, 0), new Point(0, 1)); side.Freeze();
        r["Brush.SideBg"] = side;
        var sideLine = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(p.Accent, 0x00), 0), new GradientStop(WithAlpha(p.Accent, 0xAA), 0.3), new GradientStop(WithAlpha(p.Accent2, 0x66), 0.7), new GradientStop(WithAlpha(p.Accent2, 0x00), 1),
        }, new Point(0, 0), new Point(0, 1)); sideLine.Freeze();
        r["Brush.SideLine"] = sideLine;
        var glowLine = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(p.Accent, 0x00), 0), new GradientStop(p.Accent, 0.35), new GradientStop(p.Accent2, 0.65), new GradientStop(WithAlpha(p.Accent2, 0x00), 1),
        }, new Point(0, 0.5), new Point(1, 0.5)); glowLine.Freeze();
        r["Brush.GlowLine"] = glowLine;
        var chrome = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Colors.White, 0), new GradientStop(Mix(Colors.White, p.Accent, 0.12), 0.48), new GradientStop(Mix(Colors.White, p.Accent, 0.38), 0.52), new GradientStop(Mix(Colors.White, p.Accent, 0.22), 1),
        }, new Point(0, 0), new Point(0, 1)); chrome.Freeze();
        r["Brush.Chrome"] = chrome;
        var iconBox = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(WithAlpha(p.Accent, 0x55), 0), new GradientStop(WithAlpha(p.Accent2, 0x22), 1),
        }, new Point(0, 0), new Point(1, 1)); iconBox.Freeze();
        r["Brush.IconBox"] = iconBox;

        var glow = new DropShadowEffect { Color = p.Accent, BlurRadius = 22, ShadowDepth = 0, Opacity = 0.55 }; glow.Freeze();
        r["Effect.Glow"] = glow;
        var glowSoft = new DropShadowEffect { Color = p.Accent, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.30 }; glowSoft.Freeze();
        r["Effect.GlowSoft"] = glowSoft;
        var glowStrong = new DropShadowEffect { Color = p.Accent, BlurRadius = 28, ShadowDepth = 0, Opacity = 0.85 }; glowStrong.Freeze();
        r["Effect.GlowStrong"] = glowStrong;
        var iconGlow = new DropShadowEffect { Color = p.Accent, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9 }; iconGlow.Freeze();
        r["Effect.IconGlow"] = iconGlow;
        var successGlow = new DropShadowEffect { Color = p.Success, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.6 }; successGlow.Freeze();
        r["Effect.SuccessGlow"] = successGlow;
        var shadow = new DropShadowEffect { Color = Colors.Black, BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.45 }; shadow.Freeze();
        r["Effect.Shadow"] = shadow;
        ApplyLogo();
        ThemeChanged?.Invoke();
    }

    public static void ApplyLogo()
    {
        var c = LogoColor();
        var c2 = AppSettings.Current.LogoColor == "Theme" ? Current.Accent2 : Mix(c, Colors.White, 0.45);
        var logo = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Mix(c, Colors.White, 0.35), 0), new GradientStop(c, 0.5), new GradientStop(c2, 1),
        }, new Point(0, 0), new Point(1, 1));
        logo.Freeze();
        Application.Current.Resources["Brush.Logo"] = logo;
        var lc = new SolidColorBrush(c); lc.Freeze();
        Application.Current.Resources["Brush.LogoSolid"] = lc;
        ThemeChanged?.Invoke();
    }
}
