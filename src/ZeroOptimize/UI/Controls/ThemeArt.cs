using System.Windows;
using System.Windows.Media;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.UI.Controls;

/// <summary>Vektor-Vorschaubild je Theme (Berge, Schnee, Halloween, Neon-Stadt, Neon-Wellen, Raster, Eigenes).</summary>
public sealed class ThemePreview : FrameworkElement
{
    public static readonly DependencyProperty ThemeIdProperty = DependencyProperty.Register(nameof(ThemeId), typeof(string), typeof(ThemePreview),
        new FrameworkPropertyMetadata("DefaultDark", FrameworkPropertyMetadataOptions.AffectsRender));
    public string ThemeId { get => (string)GetValue(ThemeIdProperty); set => SetValue(ThemeIdProperty, value); }

    private static SolidColorBrush B(Color c, double a = 1) { var b = new SolidColorBrush(Color.FromArgb((byte)(255 * a), c.R, c.G, c.B)); b.Freeze(); return b; }
    private static Pen P(Color c, double a, double t) { var p = new Pen(B(c, a), t) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10) return;
        var p = ThemeManager.Build(ThemeId);
        var clip = new RectangleGeometry(new Rect(0, 0, w, h), 9, 9);
        dc.PushClip(clip);
        var sky = new LinearGradientBrush(ThemeManager.Mix(p.Bg2, p.Accent, 0.25), p.Bg, 90);
        dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));
        var rnd = new Random(ThemeId.GetHashCode() & 0xFFFF);
        void Stars(int n, Color c) { for (int i = 0; i < n; i++) dc.DrawEllipse(B(c, 0.4 + rnd.NextDouble() * 0.5), null, new Point(rnd.NextDouble() * w, rnd.NextDouble() * h * 0.55), 0.6 + rnd.NextDouble() * 0.7, 0.6 + rnd.NextDouble() * 0.7); }
        Geometry Ridge(double baseY, double amp, int peaks, int seed)
        {
            var r = new Random(seed);
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(0, h), true, true);
                ctx.LineTo(new Point(0, baseY), true, false);
                for (int i = 1; i <= peaks * 2; i++)
                {
                    var x = w * i / (peaks * 2.0);
                    var y = i % 2 == 1 ? baseY - amp * (0.55 + r.NextDouble() * 0.45) : baseY - amp * r.NextDouble() * 0.25;
                    ctx.LineTo(new Point(x, y), true, false);
                }
                ctx.LineTo(new Point(w, h), true, false);
            }
            g.Freeze();
            return g;
        }

        switch (ThemeId)
        {
            case "Winter":
                Stars(18, Colors.White);
                dc.DrawGeometry(B(ThemeManager.Mix(p.Accent, Colors.White, 0.4), 0.55), null, Ridge(h * 0.62, h * 0.42, 3, 3));
                dc.DrawGeometry(B(ThemeManager.Mix(p.Bg2, p.Accent, 0.3)), P(Colors.White, 0.85, 1.2), Ridge(h * 0.8, h * 0.35, 4, 9));
                for (int i = 0; i < 26; i++) dc.DrawEllipse(B(Colors.White, 0.7), null, new Point(rnd.NextDouble() * w, rnd.NextDouble() * h), 0.9, 0.9);
                break;
            case "Halloween":
                dc.DrawEllipse(B(Color.FromRgb(0xFF, 0xB0, 0x40), 0.25), null, new Point(w * 0.72, h * 0.32), h * 0.3, h * 0.3);
                dc.DrawEllipse(B(Color.FromRgb(0xFF, 0xC8, 0x6A), 0.95), null, new Point(w * 0.72, h * 0.32), h * 0.17, h * 0.17);
                dc.DrawGeometry(B(Color.FromRgb(0x12, 0x07, 0x05)), null, Ridge(h * 0.78, h * 0.25, 3, 5));
                var pc = new Point(w * 0.3, h * 0.78);
                dc.DrawEllipse(B(Color.FromRgb(0xFF, 0x74, 0x10)), P(Color.FromRgb(0x8A, 0x30, 0x00), 1, 1), pc, h * 0.17, h * 0.13);
                dc.DrawLine(P(Color.FromRgb(0x4C, 0x7A, 0x22), 1, 2.2), new Point(pc.X, pc.Y - h * 0.12), new Point(pc.X + 2, pc.Y - h * 0.2));
                dc.DrawEllipse(B(Color.FromRgb(0xFF, 0xE2, 0x7A)), null, new Point(pc.X - 4, pc.Y - 2), 1.8, 1.8);
                dc.DrawEllipse(B(Color.FromRgb(0xFF, 0xE2, 0x7A)), null, new Point(pc.X + 4, pc.Y - 2), 1.8, 1.8);
                break;
            case "Cyberpunk":
                dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 255, 0, 60), Color.FromArgb(0x90, 255, 0, 60), 90), null, new Rect(0, h * 0.35, w, h * 0.45));
                for (int i = 0; i < 11; i++)
                {
                    var bw = w / 11.0; var bh = h * (0.3 + rnd.NextDouble() * 0.55);
                    var rect = new Rect(i * bw, h - bh, bw - 1.5, bh);
                    dc.DrawRectangle(B(Color.FromRgb(0x0C, 0x0B, 0x16)), P(i % 2 == 0 ? p.Accent2 : p.Accent, 0.6, 0.8), rect);
                    for (int k = 0; k < 4; k++)
                        if (rnd.NextDouble() > 0.4) dc.DrawRectangle(B(rnd.NextDouble() > 0.5 ? p.Accent : p.Accent2, 0.85), null, new Rect(rect.X + 2 + rnd.NextDouble() * (bw - 6), rect.Y + 3 + rnd.NextDouble() * (bh - 8), 2, 2));
                }
                break;
            case "NeonPurple":
                Stars(14, Colors.White);
                for (int k = 0; k < 4; k++)
                {
                    var g = new StreamGeometry();
                    using (var ctx = g.Open())
                    {
                        ctx.BeginFigure(new Point(0, h * (0.45 + k * 0.12)), false, false);
                        for (int x = 4; x <= w; x += 4) ctx.LineTo(new Point(x, h * (0.45 + k * 0.12) + Math.Sin(x / w * Math.PI * 2 + k) * h * 0.08), true, true);
                    }
                    g.Freeze();
                    var c = k % 2 == 0 ? p.Accent : p.Accent2;
                    dc.DrawGeometry(null, P(c, 0.22, 5), g);
                    dc.DrawGeometry(null, P(ThemeManager.Mix(c, Colors.White, 0.3), 0.9, 1.3), g);
                }
                break;
            case "NeonBlue":
                var hor = h * 0.48;
                dc.DrawEllipse(B(p.Accent2, 0.35), null, new Point(w / 2, hor), w * 0.18, h * 0.2);
                for (int k = 0; k < 8; k++) { var y = hor + (h - hor) * Math.Pow((k + 1) / 8.0, 1.6); dc.DrawLine(P(p.Accent, 0.6, 0.9), new Point(0, y), new Point(w, y)); }
                for (int k = -6; k <= 6; k++) dc.DrawLine(P(p.Accent2, 0.5, 0.9), new Point(w / 2 + k * w * 0.02, hor), new Point(w / 2 + k * w * 0.16, h));
                dc.DrawLine(P(p.Accent2, 0.9, 1.4), new Point(0, hor), new Point(w, hor));
                break;
            case "Custom":
                dc.DrawRectangle(new LinearGradientBrush(p.Accent, p.Accent2, 35) { Opacity = 0.55 }, null, new Rect(0, 0, w, h));
                for (int i = 0; i < 5; i++)
                    dc.DrawLine(P(Colors.White, 0.25, 2), new Point(w * (0.1 + i * 0.2), h), new Point(w * (0.35 + i * 0.2), 0));
                var ic = Icons.Palette;
                dc.PushTransform(new MatrixTransform(1.3, 0, 0, 1.3, w / 2 - 15.6, h / 2 - 15.6));
                dc.DrawGeometry(null, P(Colors.White, 0.95, 1.6), ic);
                dc.Pop();
                break;
            default: // DefaultDark: violette Neon-Berge
                Stars(22, Colors.White);
                dc.DrawEllipse(B(p.Accent2, 0.25), null, new Point(w * 0.5, h * 0.55), w * 0.35, h * 0.3);
                var back = Ridge(h * 0.7, h * 0.5, 3, 11);
                dc.DrawGeometry(B(ThemeManager.Mix(p.Bg2, p.Accent, 0.35)), P(p.Accent2, 0.9, 1.2), back);
                var front = Ridge(h * 0.9, h * 0.32, 4, 21);
                dc.DrawGeometry(B(ThemeManager.Mix(p.Bg, p.Accent, 0.15)), P(p.Accent, 0.9, 1.2), front);
                break;
        }
        // Lichtkante oben
        dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0x30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90) { EndPoint = new Point(0, 0.4) }, null, new Rect(0, 0, w, h));
        dc.Pop();
    }
}
