using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.UI.Controls;

internal static class BrandFonts
{
    private static readonly Uri Base = new("pack://application:,,,/");
    public static readonly FontFamily Display = new(Base, "./Assets/Fonts/#Exo 2");
    public static readonly FontFamily Sans = new(Base, "./Assets/Fonts/#Inter");

    public static Geometry Text(string s, FontFamily f, FontWeight w, double size, Point baselineOrigin, FontStyle? style = null)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(f, style ?? FontStyles.Normal, w, FontStretches.Normal), size, Brushes.White, 1.0);
        return ft.BuildGeometry(new Point(baselineOrigin.X, baselineOrigin.Y - ft.Baseline));
    }

    public static double Width(string s, FontFamily f, FontWeight w, double size, FontStyle? style = null) =>
        new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(f, style ?? FontStyles.Normal, w, FontStretches.Normal), size, Brushes.White, 1.0).WidthIncludingTrailingWhitespace;
}

/// <summary>Geometrie der ZERO-Bildmarke: kursives "Z" mit Klingen-Enden (Einheitenraster 100 hoch).</summary>
internal static class BrandGeometry
{
    /// <summary>Aufrechte Punkte, anschliessend um ~15 Grad nach rechts geneigt.</summary>
    private static readonly Point[] Upright =
    {
        new(8, 0), new(104, 0), new(104, 18), new(38, 78), new(120, 78), new(94, 100),
        new(-4, 100), new(-4, 82), new(62, 22), new(-18, 22),
    };

    public const double Slant = 0.26;

    public static Geometry Emblem()
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            Point S(Point p) => new(p.X + (100 - p.Y) * Slant, p.Y);
            ctx.BeginFigure(S(Upright[0]), true, true);
            for (int i = 1; i < Upright.Length; i++) ctx.LineTo(S(Upright[i]), true, true);
        }
        g.Freeze();
        return g;
    }

    /// <summary>Glanzlinie quer durch die Marke (Lichtkante auf dem oberen Balken).</summary>
    public static Geometry Highlight()
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            Point S(double x, double y) => new(x + (100 - y) * Slant, y);
            ctx.BeginFigure(S(10, 3), false, false);
            ctx.LineTo(S(100, 3), true, true);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>
/// ZERO OPTIMIZE Logo: markante kursive Z-Bildmarke mit Neon-Schein, Chrom-Schriftzug "ZERO" und
/// "OPTIMIZE", das den unteren Bereich von ZERO ueberlappt (Aussparung trennt die Ebenen sauber).
/// Farbe ueber LogoBrush frei waehlbar; dezenter Lichtreflex laeuft alle paar Sekunden ueber das Logo.
/// </summary>
public sealed class ZeroLogo : FrameworkElement
{
    public static readonly DependencyProperty LogoBrushProperty = DependencyProperty.Register(nameof(LogoBrush), typeof(Brush), typeof(ZeroLogo),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SubBrushProperty = DependencyProperty.Register(nameof(SubBrush), typeof(Brush), typeof(ZeroLogo),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty GlowProperty = DependencyProperty.Register(nameof(Glow), typeof(bool), typeof(ZeroLogo),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ShowEmblemProperty = DependencyProperty.Register(nameof(ShowEmblem), typeof(bool), typeof(ZeroLogo),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty ShineProperty = DependencyProperty.Register("Shine", typeof(double), typeof(ZeroLogo),
        new FrameworkPropertyMetadata(-1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush LogoBrush { get => (Brush)GetValue(LogoBrushProperty); set => SetValue(LogoBrushProperty, value); }
    public Brush SubBrush { get => (Brush)GetValue(SubBrushProperty); set => SetValue(SubBrushProperty, value); }
    public bool Glow { get => (bool)GetValue(GlowProperty); set => SetValue(GlowProperty, value); }
    public bool ShowEmblem { get => (bool)GetValue(ShowEmblemProperty); set => SetValue(ShowEmblemProperty, value); }

    private static Geometry? _emblem, _highlight, _zero, _optimize;
    private static Rect _boundsFull, _boundsWord;
    private readonly DispatcherTimer _shineTimer = new() { Interval = TimeSpan.FromSeconds(7) };

    public ZeroLogo()
    {
        _shineTimer.Tick += (_, _) => RunShine();
        Loaded += (_, _) => { ThemeManager.ThemeChanged += OnTheme; _shineTimer.Start(); Dispatcher.BeginInvoke(RunShine, DispatcherPriority.Background); };
        Unloaded += (_, _) => { ThemeManager.ThemeChanged -= OnTheme; _shineTimer.Stop(); };
    }

    private void OnTheme() => Dispatcher.BeginInvoke(InvalidateVisual);

    private void RunShine()
    {
        if (AppSettings.Current.ReduceAnimations || !IsVisible) return;
        BeginAnimation(ShineProperty, new DoubleAnimation(-0.3, 1.3, TimeSpan.FromMilliseconds(1300)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop });
    }

    private static void Build()
    {
        if (_emblem != null) return;
        _emblem = BrandGeometry.Emblem();
        _highlight = BrandGeometry.Highlight();
        var italic = FontStyles.Italic;
        _zero = BrandFonts.Text("ZERO", BrandFonts.Display, FontWeights.Black, 66, new Point(70, 60), italic);
        var zeroW = _zero.Bounds.Width;

        // OPTIMIZE: gleichmaessige Laufweite, bis knapp ueber die Breite von ZERO
        const string word = "OPTIMIZE";
        const double size = 31;
        var adv = word.Select(ch => BrandFonts.Width(ch.ToString(), BrandFonts.Display, FontWeights.ExtraBold, size, italic)).ToArray();
        var target = zeroW + 6;
        var spacing = Math.Max(1.5, (target - adv.Sum()) / (word.Length - 1));
        var grp = new GeometryGroup { FillRule = FillRule.Nonzero };
        double x = 80;
        for (int i = 0; i < word.Length; i++)
        {
            grp.Children.Add(BrandFonts.Text(word[i].ToString(), BrandFonts.Display, FontWeights.ExtraBold, size, new Point(x, 83), italic));
            x += adv[i] + spacing;
        }
        _optimize = grp;
        _zero.Freeze(); _optimize.Freeze();
        _boundsWord = Rect.Union(_zero.Bounds, _optimize.Bounds);
        _boundsWord.Inflate(4, 4);
        _boundsFull = Rect.Union(_boundsWord, _emblem.Bounds);
        _boundsFull.Inflate(6, 6);
    }

    private Rect Bounds => ShowEmblem ? _boundsFull : _boundsWord;

    protected override Size MeasureOverride(Size available)
    {
        Build();
        var b = Bounds;
        var ratio = b.Width / b.Height;
        bool wInf = double.IsInfinity(available.Width), hInf = double.IsInfinity(available.Height);
        if (!wInf && !hInf) { var w = Math.Min(available.Width, available.Height * ratio); return new Size(w, w / ratio); }
        if (!wInf) return new Size(available.Width, available.Width / ratio);
        if (!hInf) return new Size(available.Height * ratio, available.Height);
        return new Size(240, 240 / ratio);
    }

    private static Color ColorOf(Brush b) => b switch
    {
        SolidColorBrush s => s.Color,
        GradientBrush g when g.GradientStops.Count > 0 => g.GradientStops[g.GradientStops.Count / 2].Color,
        _ => Colors.MediumPurple,
    };

    private static Pen P(Brush b, double t) { var p = new Pen(b, t) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    private static SolidColorBrush A(Color c, double a) { var b = new SolidColorBrush(Color.FromArgb((byte)(255 * a), c.R, c.G, c.B)); b.Freeze(); return b; }

    protected override void OnRender(DrawingContext dc)
    {
        Build();
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var b = Bounds;
        var s = Math.Min(ActualWidth / b.Width, ActualHeight / b.Height);
        dc.PushTransform(new TranslateTransform((ActualWidth - b.Width * s) / 2 - b.X * s, (ActualHeight - b.Height * s) / 2 - b.Y * s));
        dc.PushTransform(new ScaleTransform(s, s));

        var logo = ColorOf(LogoBrush);
        var light = ThemeManager.Mix(logo, Colors.White, 0.55);
        var dark = ThemeManager.Mix(logo, Colors.Black, 0.45);
        var knock = ThemeManager.Current.Bg;

        if (ShowEmblem)
        {
            // Neon-Schein hinter der Bildmarke
            if (Glow)
            {
                dc.DrawGeometry(null, P(A(logo, 0.07), 22), _emblem);
                dc.DrawGeometry(null, P(A(logo, 0.12), 12), _emblem);
                dc.DrawGeometry(null, P(A(logo, 0.22), 6), _emblem);
            }
            var fill = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(light, 0), new GradientStop(logo, 0.42), new GradientStop(dark, 1),
            }, new Point(0.2, 0), new Point(0.8, 1));
            fill.Freeze();
            dc.DrawGeometry(fill, P(A(light, 0.85), 1.4), _emblem);
            // Glanz auf der oberen Haelfte
            dc.PushClip(_emblem);
            var gloss = new LinearGradientBrush(Color.FromArgb(0x70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90) { EndPoint = new Point(0, 0.5) };
            gloss.Freeze();
            dc.DrawRectangle(gloss, null, new Rect(-10, 0, 160, 50));
            dc.DrawGeometry(null, P(A(Colors.White, 0.8), 1.6), _highlight);
            dc.Pop();
        }

        // ZERO: Aussparung gegen die Bildmarke, Chrom-Fuellung, feine Akzentkante
        dc.DrawGeometry(null, P(new SolidColorBrush(knock), 7), _zero);
        dc.DrawGeometry(SubBrush, P(A(logo, 0.55), 1), _zero);

        // OPTIMIZE ueberlappt den unteren Bereich von ZERO
        dc.DrawGeometry(null, P(new SolidColorBrush(knock), 6), _optimize);
        if (Glow) dc.DrawGeometry(null, P(A(logo, 0.25), 4), _optimize);
        var optFill = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(ThemeManager.Mix(logo, Colors.White, 0.35), 0), new GradientStop(logo, 0.6), new GradientStop(ThemeManager.Mix(logo, Colors.Black, 0.15), 1),
        }, new Point(0, 0), new Point(0, 1));
        optFill.Freeze();
        dc.DrawGeometry(optFill, null, _optimize);

        // Lichtreflex (wandert von links nach rechts)
        var shine = (double)GetValue(ShineProperty);
        if (shine > -0.3 && shine < 1.3)
        {
            var x0 = b.X + b.Width * shine;
            var sweep = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x90, 255, 255, 255), 0.5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1),
            }, new Point(x0 - 30, 0), new Point(x0 + 10, 100)) { MappingMode = BrushMappingMode.Absolute };
            sweep.Freeze();
            var all = new GeometryGroup();
            if (ShowEmblem) all.Children.Add(_emblem);
            all.Children.Add(_zero); all.Children.Add(_optimize);
            dc.DrawGeometry(sweep, null, all);
        }
        dc.Pop(); dc.Pop();
    }
}

/// <summary>Bildmarke (App-Icon, Login): kursives Z auf dunkler Platte mit Neon-Schein.</summary>
public sealed class LogoMark : FrameworkElement
{
    public static readonly DependencyProperty RingBrushProperty = DependencyProperty.Register(nameof(RingBrush), typeof(Brush), typeof(LogoMark),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ZBrushProperty = DependencyProperty.Register(nameof(ZBrush), typeof(Brush), typeof(LogoMark),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PlateProperty = DependencyProperty.Register(nameof(Plate), typeof(Brush), typeof(LogoMark),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Bildmarke.</summary>
    public Brush RingBrush { get => (Brush)GetValue(RingBrushProperty); set => SetValue(RingBrushProperty, value); }
    /// <summary>Kantenfarbe.</summary>
    public Brush ZBrush { get => (Brush)GetValue(ZBrushProperty); set => SetValue(ZBrushProperty, value); }
    public Brush? Plate { get => (Brush?)GetValue(PlateProperty); set => SetValue(PlateProperty, value); }

    private static Geometry? _z;

    protected override void OnRender(DrawingContext dc)
    {
        _z ??= BrandGeometry.Emblem();
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        var s = size / 256.0;
        dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
        dc.PushTransform(new ScaleTransform(s, s));
        if (Plate != null) dc.DrawRoundedRectangle(Plate, new Pen(new SolidColorBrush(Color.FromArgb(0x66, 0x8F, 0x3D, 0xFF)), 3), new Rect(8, 8, 240, 240), 58, 58);
        var c = RingBrush is SolidColorBrush sb ? sb.Color : RingBrush is GradientBrush gb && gb.GradientStops.Count > 0 ? gb.GradientStops[gb.GradientStops.Count / 2].Color : Colors.MediumPurple;
        // Bildmarke (Breite ~134, Hoehe 100) mittig auf 256er Raster
        var b = _z.Bounds;
        var k = 150.0 / b.Width;
        dc.PushTransform(new TranslateTransform(128 - (b.X + b.Width / 2) * k, 128 - (b.Y + b.Height / 2) * k));
        dc.PushTransform(new ScaleTransform(k, k));
        Pen Pn(Color col, double a, double t) { var p = new Pen(new SolidColorBrush(Color.FromArgb((byte)(255 * a), col.R, col.G, col.B)), t) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        dc.DrawGeometry(null, Pn(c, 0.10, 16), _z);
        dc.DrawGeometry(null, Pn(c, 0.22, 7), _z);
        var fill = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(ThemeManager.Mix(c, Colors.White, 0.55), 0), new GradientStop(c, 0.45), new GradientStop(ThemeManager.Mix(c, Colors.Black, 0.45), 1),
        }, new Point(0.2, 0), new Point(0.8, 1));
        fill.Freeze();
        dc.DrawGeometry(fill, Pn(ThemeManager.Mix(c, Colors.White, 0.6), 0.9, 1.6), _z);
        dc.Pop(); dc.Pop();
        dc.Pop(); dc.Pop();
    }
}
