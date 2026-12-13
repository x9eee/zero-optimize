using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.UI.Controls;

/// <summary>Vektor-Illustrationen fuer die Kategorie-Kacheln (eigene Grafiken, keine Spiel-Logos).</summary>
public sealed class TileArt : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(TileArt),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }

    public TileArt()
    {
        Loaded += (_, _) => ThemeManager.ThemeChanged += InvalidateVisual;
        Unloaded += (_, _) => ThemeManager.ThemeChanged -= InvalidateVisual;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var t = ThemeManager.Current;
        var a = t.Accent; var b = t.Accent2;
        var grad = new LinearGradientBrush(a, b, new Point(0, 0), new Point(1, 1));
        var soft = new SolidColorBrush(Color.FromArgb(0x30, a.R, a.G, a.B));
        var faint = new SolidColorBrush(Color.FromArgb(0x14, a.R, a.G, a.B));
        var line = new Pen(grad, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var thin = new Pen(new SolidColorBrush(Color.FromArgb(0x55, b.R, b.G, b.B)), 1.2);
        var glow = new RadialGradientBrush(Color.FromArgb(0x55, a.R, a.G, a.B), Color.FromArgb(0, a.R, a.G, a.B));
        var cx = w / 2; var cy = h / 2; var s = Math.Min(w, h) / 100.0;
        dc.DrawEllipse(glow, null, new Point(cx, cy), 48 * s, 48 * s);

        switch (Kind)
        {
            case "Wasd":
            {
                void Key(double x, double y, string ch, bool hot)
                {
                    var r = new Rect(cx + x * s - 13 * s, cy + y * s - 13 * s, 26 * s, 26 * s);
                    dc.DrawRoundedRectangle(hot ? grad : faint, hot ? null : line, r, 5 * s, 5 * s);
                    var ft = new FormattedText(ch, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(BrandFonts.Display, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 12 * s, hot ? Brushes.White : grad, 1.0);
                    dc.DrawText(ft, new Point(r.X + (r.Width - ft.Width) / 2, r.Y + (r.Height - ft.Height) / 2));
                }
                Key(0, -16, "W", true); Key(-30, 14, "A", false); Key(0, 14, "S", false); Key(30, 14, "D", false);
                break;
            }
            case "Network":
            {
                for (int i = 1; i <= 3; i++)
                {
                    var r = 13 * i * s;
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx - r * 0.78, cy + 14 * s - r * 0.62), false, false);
                        c.ArcTo(new Point(cx + r * 0.78, cy + 14 * s - r * 0.62), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                    }
                    dc.DrawGeometry(null, line, g);
                }
                dc.DrawEllipse(grad, null, new Point(cx, cy + 16 * s), 4.5 * s, 4.5 * s);
                foreach (var (x, y) in new[] { (-38, -26), (40, -20), (-34, 30), (38, 28) }) { dc.DrawLine(thin, new Point(cx, cy + 16 * s), new Point(cx + x * s, cy + y * s)); dc.DrawEllipse(soft, thin, new Point(cx + x * s, cy + y * s), 4 * s, 4 * s); }
                break;
            }
            case "Windows":
            {
                for (int i = 2; i >= 0; i--)
                {
                    var r = new Rect(cx - 30 * s + i * 9 * s, cy - 24 * s + i * 8 * s, 46 * s, 34 * s);
                    dc.DrawRoundedRectangle(i == 0 ? faint : new SolidColorBrush(Color.FromArgb(0x0C, a.R, a.G, a.B)), i == 0 ? line : thin, r, 5 * s, 5 * s);
                    dc.DrawLine(i == 0 ? line : thin, new Point(r.X, r.Y + 8 * s), new Point(r.Right, r.Y + 8 * s));
                }
                break;
            }
            case "Fps":
            {
                var r = 34 * s;
                var arc = new StreamGeometry();
                using (var c = arc.Open())
                {
                    c.BeginFigure(new Point(cx - r, cy + 10 * s), false, false);
                    c.ArcTo(new Point(cx + r, cy + 10 * s), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                }
                dc.DrawGeometry(null, new Pen(faint, 7 * s), arc);
                dc.DrawGeometry(null, new Pen(grad, 3 * s) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
                for (int i = 0; i <= 6; i++)
                {
                    var ang = Math.PI + i * Math.PI / 6;
                    dc.DrawLine(thin, new Point(cx + Math.Cos(ang) * (r - 9 * s), cy + 10 * s + Math.Sin(ang) * (r - 9 * s)), new Point(cx + Math.Cos(ang) * (r - 4 * s), cy + 10 * s + Math.Sin(ang) * (r - 4 * s)));
                }
                var na = Math.PI * 1.78;
                dc.DrawLine(new Pen(Brushes.White, 2.4 * s) { EndLineCap = PenLineCap.Round }, new Point(cx, cy + 10 * s), new Point(cx + Math.Cos(na) * (r - 10 * s), cy + 10 * s + Math.Sin(na) * (r - 10 * s)));
                dc.DrawEllipse(grad, null, new Point(cx, cy + 10 * s), 4 * s, 4 * s);
                break;
            }
            case "Fortnite":
            {
                for (int i = 4; i >= 1; i--) dc.DrawEllipse(i == 1 ? soft : null, i == 1 ? line : thin, new Point(cx + (4 - i) * 2 * s, cy - (4 - i) * s), 10 * i * s, 10 * i * s);
                var tri = new StreamGeometry();
                using (var c = tri.Open()) { c.BeginFigure(new Point(cx + 6 * s, cy - 30 * s), true, true); c.LineTo(new Point(cx + 12 * s, cy - 18 * s), true, false); c.LineTo(new Point(cx, cy - 18 * s), true, false); }
                dc.DrawGeometry(grad, null, tri);
                break;
            }
            case "Valorant":
            {
                var p = new StreamGeometry();
                using (var c = p.Open())
                {
                    c.BeginFigure(new Point(cx - 30 * s, cy - 24 * s), false, false); c.LineTo(new Point(cx - 30 * s, cy - 6 * s), true, false); c.LineTo(new Point(cx - 12 * s, cy + 22 * s), true, false);
                    c.BeginFigure(new Point(cx + 30 * s, cy - 24 * s), false, false); c.LineTo(new Point(cx + 30 * s, cy - 6 * s), true, false); c.LineTo(new Point(cx + 12 * s, cy + 22 * s), true, false);
                }
                dc.DrawGeometry(null, new Pen(grad, 3 * s) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square, LineJoin = PenLineJoin.Miter }, p);
                dc.DrawEllipse(null, thin, new Point(cx, cy - 2 * s), 9 * s, 9 * s);
                dc.DrawLine(line, new Point(cx, cy - 16 * s), new Point(cx, cy - 10 * s)); dc.DrawLine(line, new Point(cx, cy + 6 * s), new Point(cx, cy + 12 * s));
                dc.DrawLine(line, new Point(cx - 14 * s, cy - 2 * s), new Point(cx - 8 * s, cy - 2 * s)); dc.DrawLine(line, new Point(cx + 8 * s, cy - 2 * s), new Point(cx + 14 * s, cy - 2 * s));
                dc.DrawEllipse(grad, null, new Point(cx, cy - 2 * s), 1.8 * s, 1.8 * s);
                break;
            }
            case "Gta":
            {
                dc.DrawEllipse(grad, null, new Point(cx + 20 * s, cy - 14 * s), 12 * s, 12 * s);
                var heights = new[] { 22, 34, 18, 46, 30, 40, 20, 28 };
                for (int i = 0; i < heights.Length; i++)
                {
                    var r = new Rect(cx - 44 * s + i * 11 * s, cy + 26 * s - heights[i] * s, 9.5 * s, heights[i] * s);
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xE6, t.Card.R, t.Card.G, t.Card.B)), thin, r);
                    for (double yy = r.Y + 4 * s; yy < r.Bottom - 3 * s; yy += 6 * s) dc.DrawRectangle(soft, null, new Rect(r.X + 3 * s, yy, 3.5 * s, 2 * s));
                }
                dc.DrawLine(line, new Point(cx - 48 * s, cy + 26 * s), new Point(cx + 48 * s, cy + 26 * s));
                break;
            }
            default:
            {
                var g = Icons.Gamepad.Clone();
                g.Transform = new MatrixTransform(3.4 * s, 0, 0, 3.4 * s, cx - 12 * 3.4 * s, cy - 12 * 3.4 * s);
                dc.DrawGeometry(faint, new Pen(grad, 2.2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                dc.DrawEllipse(grad, null, new Point(cx + 32 * s, cy - 24 * s), 8 * s, 8 * s);
                dc.DrawLine(new Pen(Brushes.White, 2 * s), new Point(cx + 28 * s, cy - 24 * s), new Point(cx + 36 * s, cy - 24 * s));
                dc.DrawLine(new Pen(Brushes.White, 2 * s), new Point(cx + 32 * s, cy - 28 * s), new Point(cx + 32 * s, cy - 20 * s));
                break;
            }
        }
    }
}
