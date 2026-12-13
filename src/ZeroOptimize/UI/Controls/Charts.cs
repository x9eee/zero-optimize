using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ZeroOptimize.UI.Controls;

/// <summary>Flaechen-Liniendiagramm fuer Live-Verlaeufe.</summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(nameof(Values), typeof(double[]), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty Values2Property = DependencyProperty.Register(nameof(Values2), typeof(double[]), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty Stroke2Property = DependencyProperty.Register(nameof(Stroke2), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.DeepSkyBlue, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ShowGridProperty = DependencyProperty.Register(nameof(ShowGrid), typeof(bool), typeof(Sparkline),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public double[]? Values { get => (double[]?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public double[]? Values2 { get => (double[]?)GetValue(Values2Property); set => SetValue(Values2Property, value); }
    /// <summary>0 = automatische Skalierung.</summary>
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public Brush Stroke2 { get => (Brush)GetValue(Stroke2Property); set => SetValue(Stroke2Property, value); }
    public bool ShowGrid { get => (bool)GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }

    private static readonly Pen GridPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)), 1) { DashStyle = new DashStyle(new double[] { 2, 4 }, 0) });
    private static Pen Freeze(Pen p) { p.Freeze(); return p; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 2 || h <= 2) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        if (ShowGrid) for (int i = 1; i < 4; i++) dc.DrawLine(GridPen, new Point(0, h * i / 4), new Point(w, h * i / 4));
        var max = Maximum;
        if (max <= 0)
        {
            var all = (Values ?? Array.Empty<double>()).Concat(Values2 ?? Array.Empty<double>()).Where(v => !double.IsNaN(v)).ToArray();
            max = all.Length == 0 ? 1 : Math.Max(1e-6, all.Max() * 1.15);
        }
        if (Values2 is { Length: > 1 }) DrawSeries(dc, Values2, Stroke2, max, w, h, 0.18);
        if (Values is { Length: > 1 }) DrawSeries(dc, Values, Stroke, max, w, h, 0.32);
    }

    private static void DrawSeries(DrawingContext dc, double[] v, Brush stroke, double max, double w, double h, double fillAlpha)
    {
        var pts = new Point[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var val = double.IsNaN(v[i]) ? 0 : Math.Clamp(v[i] / max, 0, 1);
            pts[i] = new Point(w * i / (v.Length - 1), h - 2 - (h - 4) * val);
        }
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(pts[0], false, false);
            for (int i = 1; i < pts.Length; i++)
            {
                var mid = new Point((pts[i - 1].X + pts[i].X) / 2, (pts[i - 1].Y + pts[i].Y) / 2);
                g.QuadraticBezierTo(pts[i - 1], mid, true, true);
            }
            g.LineTo(pts[^1], true, true);
        }
        line.Freeze();
        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new Point(0, h), true, true);
            g.LineTo(pts[0], false, false);
            for (int i = 1; i < pts.Length; i++)
            {
                var mid = new Point((pts[i - 1].X + pts[i].X) / 2, (pts[i - 1].Y + pts[i].Y) / 2);
                g.QuadraticBezierTo(pts[i - 1], mid, false, true);
            }
            g.LineTo(pts[^1], false, false);
            g.LineTo(new Point(w, h), false, false);
        }
        area.Freeze();
        var c = stroke is SolidColorBrush sb ? sb.Color : stroke is GradientBrush gb && gb.GradientStops.Count > 0 ? gb.GradientStops[0].Color : Colors.MediumPurple;
        var fill = new LinearGradientBrush(Color.FromArgb((byte)(255 * fillAlpha), c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B), 90);
        dc.DrawGeometry(fill, null, area);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(0x30, c.R, c.G, c.B)), 6) { LineJoin = PenLineJoin.Round }, line);
        dc.DrawGeometry(null, new Pen(stroke, 2) { LineJoin = PenLineJoin.Round }, line);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x40, c.R, c.G, c.B)), null, pts[^1], 7, 7);
        dc.DrawEllipse(stroke, null, pts[^1], 3.2, 3.2);
    }
}

/// <summary>Ringanzeige (270 Grad) mit animiertem Wert 0..100.</summary>
public sealed class RingGauge : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(RingGauge),
        new FrameworkPropertyMetadata(0.0, OnValueChanged));
    private static readonly DependencyProperty DisplayValueProperty = DependencyProperty.Register("DisplayValue", typeof(double), typeof(RingGauge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(nameof(Thickness), typeof(double), typeof(RingGauge),
        new FrameworkPropertyMetadata(9.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(RingGauge),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(nameof(TrackBrush), typeof(Brush), typeof(RingGauge),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)), FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public Brush Brush { get => (Brush)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var g = (RingGauge)d;
        var to = double.IsNaN((double)e.NewValue) ? 0 : Math.Clamp((double)e.NewValue, 0, 100);
        g.BeginAnimation(DisplayValueProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(600)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    public static readonly DependencyProperty GlowProperty = DependencyProperty.Register(nameof(Glow), typeof(bool), typeof(RingGauge),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));
    public bool Glow { get => (bool)GetValue(GlowProperty); set => SetValue(GlowProperty, value); }
    public static readonly DependencyProperty FullCircleProperty = DependencyProperty.Register(nameof(FullCircle), typeof(bool), typeof(RingGauge),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>360-Grad-Ring statt 270-Grad-Bogen.</summary>
    public bool FullCircle { get => (bool)GetValue(FullCircleProperty); set => SetValue(FullCircleProperty, value); }

    private static Color MainColor(Brush b) => b is SolidColorBrush s ? s.Color : b is GradientBrush g && g.GradientStops.Count > 0 ? g.GradientStops[^1].Color : Colors.MediumPurple;

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= Thickness * 4) return;
        var pad = Glow ? Thickness * 0.9 : 0;
        var r = (size - Thickness) / 2 - pad;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double start = FullCircle ? -90 : 135, sweep = FullCircle ? 359.9 : 270;
        // Skalenstriche aussen
        var tick = new Pen(new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)), 1.2); tick.Freeze();
        int ticks = FullCircle ? 40 : 30;
        for (int i = 0; i <= ticks; i++)
        {
            if (FullCircle && i == ticks) break;
            var a = (start + sweep * i / ticks) * Math.PI / 180;
            var r1 = r + Thickness * 0.85; var r2 = r1 + (i % 5 == 0 ? Thickness * 0.6 : Thickness * 0.3);
            dc.DrawLine(tick, new Point(c.X + r1 * Math.Cos(a), c.Y + r1 * Math.Sin(a)), new Point(c.X + r2 * Math.Cos(a), c.Y + r2 * Math.Sin(a)));
        }
        // Innerer feiner Ring fuer Tiefe
        var inner = new Pen(new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)), 1); inner.Freeze();
        dc.DrawEllipse(null, inner, c, r - Thickness * 1.1, r - Thickness * 1.1);
        dc.DrawGeometry(null, new Pen(TrackBrush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Arc(c, r, start, sweep));
        var v = (double)GetValue(DisplayValueProperty);
        if (v > 0.3)
        {
            var arc = Arc(c, r, start, Math.Min(sweep, sweep * v / 100));
            if (Glow)
            {
                var mc = MainColor(Brush);
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(0x1E, mc.R, mc.G, mc.B)), Thickness * 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(0x38, mc.R, mc.G, mc.B)), Thickness * 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
            }
            dc.DrawGeometry(null, new Pen(Brush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
            var ea = (start + Math.Min(sweep, sweep * v / 100)) * Math.PI / 180;
            var ep = new Point(c.X + r * Math.Cos(ea), c.Y + r * Math.Sin(ea));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF)), null, ep, Thickness * 0.32, Thickness * 0.32);
        }
    }

    private static Geometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        Point P(double deg) { var a = deg * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(P(startDeg), false, false);
            ctx.ArcTo(P(startDeg + sweepDeg), new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>Animierte Ladeanzeige.</summary>
public sealed class Spinner : FrameworkElement
{
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(Spinner),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Brush { get => (Brush)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }
    private readonly RotateTransform _rot = new();

    public Spinner()
    {
        Width = 22; Height = 22;
        RenderTransform = _rot; RenderTransformOrigin = new Point(0.5, 0.5);
        Loaded += (_, _) => _rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
        Unloaded += (_, _) => _rot.BeginAnimation(RotateTransform.AngleProperty, null);
        IsVisibleChanged += (_, e) =>
        {
            if ((bool)e.NewValue) _rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
            else _rot.BeginAnimation(RotateTransform.AngleProperty, null);
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        var s = Math.Min(ActualWidth, ActualHeight); if (s <= 4) return;
        var t = Math.Max(2, s / 9); var r = (s - t) / 2; var c = new Point(ActualWidth / 2, ActualHeight / 2);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)), t), c, r, r);
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(c.X, c.Y - r), false, false);
            ctx.ArcTo(new Point(c.X + r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, new Pen(Brush, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
    }
}

/// <summary>Rundes Profilbild mit Initialen-Fallback.</summary>
public sealed class Avatar : FrameworkElement
{
    public static readonly DependencyProperty ImagePathProperty = DependencyProperty.Register(nameof(ImagePath), typeof(string), typeof(Avatar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((Avatar)d)._img = null));
    public static readonly DependencyProperty NameTextProperty = DependencyProperty.Register(nameof(NameText), typeof(string), typeof(Avatar),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Avatar),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty RingProperty = DependencyProperty.Register(nameof(Ring), typeof(Brush), typeof(Avatar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public string? ImagePath { get => (string?)GetValue(ImagePathProperty); set => SetValue(ImagePathProperty, value); }
    public string NameText { get => (string)GetValue(NameTextProperty); set => SetValue(NameTextProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Ring { get => (Brush?)GetValue(RingProperty); set => SetValue(RingProperty, value); }

    private ImageSource? _img;
    public void Reload() { _img = null; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        var s = Math.Min(ActualWidth, ActualHeight); if (s <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2); var r = s / 2;
        if (_img == null && !string.IsNullOrEmpty(ImagePath) && File.Exists(ImagePath))
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bi.DecodePixelWidth = 192; bi.UriSource = new Uri(ImagePath); bi.EndInit(); bi.Freeze();
                _img = bi;
            }
            catch { _img = null; }
        }
        if (_img != null)
        {
            var ib = new ImageBrush(_img) { Stretch = Stretch.UniformToFill };
            dc.DrawEllipse(ib, null, c, r, r);
        }
        else
        {
            dc.DrawEllipse(Fill, null, c, r, r);
            var initials = string.Concat((NameText ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
            if (initials.Length == 0) initials = "?";
            var ft = new FormattedText(initials, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(BrandFonts.Display, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), s * 0.38, Brushes.White, 1.0);
            dc.DrawText(ft, new Point(c.X - ft.Width / 2, c.Y - ft.Height / 2));
        }
        if (Ring != null)
        {
            var rc = Ring is SolidColorBrush rs ? rs.Color : Ring is GradientBrush rg && rg.GradientStops.Count > 0 ? rg.GradientStops[0].Color : Colors.MediumPurple;
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x40, rc.R, rc.G, rc.B)), 5), c, r - 1.5, r - 1.5);
            dc.DrawEllipse(null, new Pen(Ring, 2.2), c, r - 1.2, r - 1.2);
        }
    }
}
