using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.UI.Controls;

/// <summary>
/// Angehaengte Effekte fuer das ZERO-Designsystem.
/// <c>Fx.Neon="True"</c> zeichnet leuchtende Neon-Kanten an zwei Ecken einer Karte (oben links Akzent, unten rechts Akzent 2),
/// die beim Darueberfahren aufleuchten und wachsen. Umgesetzt als Adorner: keine Aenderung am Layout, keine Effekte pro Frame.
/// </summary>
public static class Fx
{
    public static readonly DependencyProperty NeonProperty = DependencyProperty.RegisterAttached("Neon", typeof(bool), typeof(Fx),
        new PropertyMetadata(false, OnNeonChanged));
    public static bool GetNeon(DependencyObject d) => (bool)d.GetValue(NeonProperty);
    public static void SetNeon(DependencyObject d, bool v) => d.SetValue(NeonProperty, v);

    /// <summary>Staerke der Kanten (0..1), z. B. 1 fuer hervorgehobene Karten.</summary>
    public static readonly DependencyProperty NeonStrengthProperty = DependencyProperty.RegisterAttached("NeonStrength", typeof(double), typeof(Fx),
        new PropertyMetadata(0.55));
    public static double GetNeonStrength(DependencyObject d) => (double)d.GetValue(NeonStrengthProperty);
    public static void SetNeonStrength(DependencyObject d, double v) => d.SetValue(NeonStrengthProperty, v);

    private static readonly DependencyProperty AdornerProperty = DependencyProperty.RegisterAttached("NeonAdorner", typeof(NeonAdorner), typeof(Fx));

    private static void OnNeonChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe) return;
        if ((bool)e.NewValue)
        {
            fe.Loaded += Attach; fe.Unloaded += Detach;
            if (fe.IsLoaded) Attach(fe, null!);
        }
        else
        {
            fe.Loaded -= Attach; fe.Unloaded -= Detach;
            Detach(fe, null!);
        }
    }

    private static void Attach(object sender, RoutedEventArgs e)
    {
        var fe = (FrameworkElement)sender;
        if (fe.GetValue(AdornerProperty) != null) return;
        var layer = AdornerLayer.GetAdornerLayer(fe);
        if (layer == null) return;
        var a = new NeonAdorner(fe);
        layer.Add(a);
        fe.SetValue(AdornerProperty, a);
    }

    private static void Detach(object sender, RoutedEventArgs e)
    {
        var fe = (FrameworkElement)sender;
        if (fe.GetValue(AdornerProperty) is NeonAdorner a)
        {
            a.Release();
            AdornerLayer.GetAdornerLayer(fe)?.Remove(a);
            fe.ClearValue(AdornerProperty);
        }
    }
}

internal sealed class NeonAdorner : Adorner
{
    private static readonly DependencyProperty HoverProperty = DependencyProperty.Register("Hover", typeof(double), typeof(NeonAdorner),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly FrameworkElement _el;
    private static int _counter;
    /// <summary>Stabile Nummer je Karte: bestimmt, welche Karten z. B. einen Kuerbis tragen.</summary>
    private readonly int _seed = Interlocked.Increment(ref _counter);

    public NeonAdorner(FrameworkElement el) : base(el)
    {
        _el = el;
        IsHitTestVisible = false;
        el.MouseEnter += OnEnter;
        el.MouseLeave += OnLeave;
        el.IsVisibleChanged += OnVis;
        ThemeManager.ThemeChanged += OnTheme;
    }

    public void Release()
    {
        _el.MouseEnter -= OnEnter; _el.MouseLeave -= OnLeave; _el.IsVisibleChanged -= OnVis;
        ThemeManager.ThemeChanged -= OnTheme;
    }

    private void OnTheme() => Dispatcher.BeginInvoke(InvalidateVisual);
    private void OnVis(object s, DependencyPropertyChangedEventArgs e) => InvalidateVisual();

    private void Animate(double to, int ms) =>
        BeginAnimation(HoverProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

    private void OnEnter(object s, System.Windows.Input.MouseEventArgs e) { if (!AppSettings.Current.ReduceAnimations) Animate(1, 260); else SetValue(HoverProperty, 1.0); }
    private void OnLeave(object s, System.Windows.Input.MouseEventArgs e) { if (!AppSettings.Current.ReduceAnimations) Animate(0, 420); else SetValue(HoverProperty, 0.0); }

    protected override void OnRender(DrawingContext dc)
    {
        if (!_el.IsVisible) return;
        double w = _el.ActualWidth, h = _el.ActualHeight;
        if (w < 40 || h < 30) return;
        var p = ThemeManager.Current;
        var hover = (double)GetValue(HoverProperty);
        var strength = Math.Clamp(Fx.GetNeonStrength(_el) + hover * 0.45, 0, 1);
        var r = _el is Border b ? Math.Max(2, b.CornerRadius.TopLeft) : 14;
        var inset = 0.5;

        // Laenge der leuchtenden Kanten waechst beim Hover
        var lenTop = Math.Min(w * 0.42, 70 + 90 * hover);
        var lenSide = Math.Min(h * 0.55, 34 + 46 * hover);

        Corner(dc, true, p.Accent, strength, r, inset, w, h, lenTop, lenSide);
        Corner(dc, false, p.Accent2, strength * 0.7, r, inset, w, h, lenTop * 0.75, lenSide * 0.8);
        ThemeDecorations.Draw(dc, w, h, r, p, _seed, hover);
    }

    /// <summary>Zeichnet eine leuchtende Ecke: Bogen + auslaufende Linien entlang der Kanten, mit weichem Schein.</summary>
    private static void Corner(DrawingContext dc, bool topLeft, Color c, double strength, double r, double inset, double w, double h, double lenX, double lenY)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            if (topLeft)
            {
                ctx.BeginFigure(new Point(inset, r + lenY), false, false);
                ctx.LineTo(new Point(inset, r), true, true);
                ctx.ArcTo(new Point(r, inset), new Size(r - inset, r - inset), 0, false, SweepDirection.Clockwise, true, true);
                ctx.LineTo(new Point(r + lenX, inset), true, true);
            }
            else
            {
                ctx.BeginFigure(new Point(w - inset, h - r - lenY), false, false);
                ctx.LineTo(new Point(w - inset, h - r), true, true);
                ctx.ArcTo(new Point(w - r, h - inset), new Size(r - inset, r - inset), 0, false, SweepDirection.Clockwise, true, true);
                ctx.LineTo(new Point(w - r - lenX, h - inset), true, true);
            }
        }
        g.Freeze();

        // Verlauf entlang der Kante: hell an der Ecke, auslaufend an den Enden
        var start = topLeft ? new Point(0, 0) : new Point(w, h);
        var bright = ThemeManager.Mix(c, Colors.White, 0.35);
        Brush Fade(byte a, Color col)
        {
            var br = new RadialGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(a, col.R, col.G, col.B), 0),
                new GradientStop(Color.FromArgb((byte)(a * 0.55), col.R, col.G, col.B), 0.55),
                new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 1),
            })
            {
                MappingMode = BrushMappingMode.Absolute, Center = start, GradientOrigin = start,
                RadiusX = Math.Max(lenX, lenY) + r, RadiusY = Math.Max(lenX, lenY) + r,
            };
            br.Freeze();
            return br;
        }
        var cap = new Func<Brush, double, Pen>((br, th) => { var pen = new Pen(br, th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; pen.Freeze(); return pen; });
        dc.DrawGeometry(null, cap(Fade((byte)(40 * strength), c), 7), g);
        dc.DrawGeometry(null, cap(Fade((byte)(90 * strength), c), 3.2), g);
        dc.DrawGeometry(null, cap(Fade((byte)(255 * strength), bright), 1.4), g);
    }
}
