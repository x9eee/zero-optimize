using System.Windows;
using System.Windows.Media;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.UI.Controls;

/// <summary>
/// Saisonale Kartendekoration der Themes. Wird vom Neon-Adorner gezeichnet (kein Hit-Test, kein Layout).
/// Grundregel: Dekor sitzt ausschliesslich auf dem Rahmen bzw. im Innenabstand (Padding) der Karte und
/// verdeckt nie Text oder Bedienelemente. Kleine Karten (Chips, Buttons) erhalten kein Dekor.
/// </summary>
internal static class ThemeDecorations
{
    private static readonly Dictionary<uint, SolidColorBrush> Cache = new();

    private static SolidColorBrush B(Color c, double alpha = 1)
    {
        var a = (byte)Math.Clamp(c.A * alpha, 0, 255);
        var key = ((uint)a << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        if (!Cache.TryGetValue(key, out var b))
        {
            b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
            b.Freeze();
            Cache[key] = b;
        }
        return b;
    }

    private static Pen P(Color c, double alpha, double thickness)
    {
        var p = new Pen(B(c, alpha), thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        p.Freeze();
        return p;
    }

    /// <summary>Deterministischer Pseudozufall pro Karte (gleiches Bild bei jedem Neuzeichnen).</summary>
    private static double Rnd(int seed, int k)
    {
        unchecked
        {
            var x = (uint)(seed * 73856093) ^ (uint)(k * 19349663);
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            return (x % 10000) / 10000.0;
        }
    }

    public static void Draw(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed, double hover)
    {
        if (p.Decor == ThemeDecor.None || w < 180 || h < 90 || AppSettings.Current.ReduceAnimations && p.Decor == ThemeDecor.Neon) return;
        switch (p.Decor)
        {
            case ThemeDecor.Winter: Winter(dc, w, h, r, p, seed); break;
            case ThemeDecor.Christmas: Christmas(dc, w, h, r, p, seed); break;
            case ThemeDecor.Halloween: Halloween(dc, w, h, r, p, seed); break;
            case ThemeDecor.Bloodmoon: Bloodmoon(dc, w, h, r, p, seed); break;
            case ThemeDecor.Midnight: Midnight(dc, w, h, r, p, seed); break;
            case ThemeDecor.Cyberpunk: Cyberpunk(dc, w, h, r, p, seed); break;
            case ThemeDecor.Neon: Neon(dc, w, h, r, p, hover); break;
        }
    }

    // ------------------------------------------------------------------ WINTER
    private static void Winter(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed)
    {
        var ice = Color.FromRgb(0xD9, 0xF1, 0xFF);
        // Schneekappe auf der Oberkante (zwischen den Rundungen), mit kleinen Eiszapfen im Innenabstand
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            double x0 = r * 0.7, x1 = w - r * 0.7;
            c.BeginFigure(new Point(x0, 1.5), true, true);
            int bumps = Math.Max(4, (int)((x1 - x0) / 46));
            for (int i = 1; i <= bumps; i++)
            {
                var xa = x0 + (x1 - x0) * (i - 0.5) / bumps;
                var xb = x0 + (x1 - x0) * i / bumps;
                var hgt = 3.5 + Rnd(seed, i) * 3.5;
                c.QuadraticBezierTo(new Point(xa, -hgt), new Point(xb, i == bumps ? 1.5 : -0.5), true, true);
            }
            // Unterkante mit Eiszapfen (laufen rueckwaerts nach links)
            int icicles = 2 + (int)(Rnd(seed, 50) * 3);
            // Eiszapfen nur im linken Bereich (rechts oben sitzen Status-Badges)
            var spots = Enumerable.Range(0, icicles).Select(k => x0 + 24 + (x1 - x0) * 0.55 * Rnd(seed, 60 + k)).OrderByDescending(x => x).ToList();
            c.LineTo(new Point(x1, 3), true, true);
            foreach (var sx in spots)
            {
                var len = 4 + Rnd(seed, (int)sx) * 4; // kurz: reicht nie bis zu Text oder Badges
                c.LineTo(new Point(sx + 3.2, 3), true, true);
                c.LineTo(new Point(sx, 3 + len), true, true);
                c.LineTo(new Point(sx - 3.2, 3), true, true);
            }
            c.LineTo(new Point(x0, 3), true, true);
        }
        g.Freeze();
        var fill = new LinearGradientBrush(Color.FromArgb(245, 255, 255, 255), Color.FromArgb(215, ice.R, ice.G, ice.B), 90);
        fill.Freeze();
        dc.DrawGeometry(B(ice, 0.18), null, Inflate(g, 3));
        dc.DrawGeometry(fill, P(Colors.White, 0.55, 0.8), g);

        // kleine Schneeansammlung unten links
        var pile = new StreamGeometry();
        using (var c = pile.Open())
        {
            double px = r * 0.8, pw = 34 + Rnd(seed, 7) * 20;
            c.BeginFigure(new Point(px, h + 1), true, true);
            c.BezierTo(new Point(px + pw * 0.2, h - 4), new Point(px + pw * 0.7, h - 4.5), new Point(px + pw, h + 1), true, true);
        }
        pile.Freeze();
        dc.DrawGeometry(B(Colors.White, 0.85), null, pile);

        // Schneeflocken an der rechten oberen Ecke (ausserhalb bzw. auf dem Rahmen)
        // ueber der Oberkante (im Abstand zwischen den Karten), nie auf dem Inhalt
        for (int i = 0; i < 3; i++)
            Flake(dc, new Point(w - 14 - Rnd(seed, 20 + i) * 70, -9 + Rnd(seed, 30 + i) * 4), 2.4 + Rnd(seed, 40 + i) * 1.8, ice, 0.8);

        // eisiger Lichtreflex (sehr dezent)
        var sheen = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(22, 255, 255, 255), 0), new(Color.FromArgb(0, 255, 255, 255), 0.45),
        }, new Point(0, 0), new Point(1, 1));
        sheen.Freeze();
        dc.DrawRoundedRectangle(sheen, null, new Rect(0.5, 0.5, Math.Max(0, w * 0.5), Math.Max(0, h * 0.6)), r, r);
    }

    private static Geometry Inflate(Geometry g, double t)
    {
        var pen = new Pen(System.Windows.Media.Brushes.White, t * 2);
        var o = g.GetWidenedPathGeometry(pen);
        o.Freeze();
        return o;
    }

    private static void Flake(DrawingContext dc, Point c, double s, Color col, double a)
    {
        var pen = P(col, a, 1);
        for (int k = 0; k < 3; k++)
        {
            var ang = k * Math.PI / 3;
            var dx = Math.Cos(ang) * s; var dy = Math.Sin(ang) * s;
            dc.DrawLine(pen, new Point(c.X - dx, c.Y - dy), new Point(c.X + dx, c.Y + dy));
        }
        dc.DrawEllipse(B(col, a * 0.5), null, c, s * 0.35, s * 0.35);
    }

    // ------------------------------------------------------------------ CHRISTMAS
    private static void Christmas(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed)
    {
        // Lichterkette entlang der Oberkante
        double x0 = r, x1 = w - r, sag = 4;
        var wire = new StreamGeometry();
        using (var c = wire.Open())
        {
            c.BeginFigure(new Point(x0, 0.5), false, false);
            c.QuadraticBezierTo(new Point((x0 + x1) / 2, 0.5 + sag * 2), new Point(x1, 0.5), true, true);
        }
        wire.Freeze();
        dc.DrawGeometry(null, P(Color.FromRgb(0x2E, 0x4A, 0x33), 0.9, 1.1), wire);
        var cols = new[] { Color.FromRgb(0xFF, 0x3B, 0x4E), Color.FromRgb(0xFF, 0xD1, 0x66), Color.FromRgb(0x3F, 0xE0, 0x8A), Color.FromRgb(0x4C, 0xB8, 0xFF) };
        int n = Math.Max(4, (int)((x1 - x0) / 34));
        for (int i = 0; i <= n; i++)
        {
            var t = (double)i / n;
            var x = x0 + (x1 - x0) * t;
            var y = 0.5 + 4 * sag * t * (1 - t); // gleiche Parabel wie der Draht
            var col = cols[(i + seed) % cols.Length];
            dc.DrawEllipse(B(col, 0.22), null, new Point(x, y + 3), 6.5, 6.5);
            dc.DrawRoundedRectangle(B(col), null, new Rect(x - 2.3, y + 0.8, 4.6, 6.4), 2.3, 2.3);
            dc.DrawEllipse(B(Colors.White, 0.7), null, new Point(x - 0.8, y + 2.6), 0.9, 0.9);
        }
        // Stechpalme an jeder dritten Karte (obere linke Ecke, im Innenabstand)
        if (seed % 3 == 0)
        {
            var leaf = Color.FromRgb(0x1F, 0xA3, 0x5C);
            Leaf(dc, new Point(13, 13), -0.6, leaf); Leaf(dc, new Point(21, 9), 0.4, leaf);
            foreach (var (bx, by) in new[] { (15.0, 7.0), (19.5, 12.5), (13.5, 12.0) })
                dc.DrawEllipse(B(Color.FromRgb(0xE3, 0x26, 0x3A)), P(Colors.White, 0.25, 0.5), new Point(bx, by), 2.2, 2.2);
        }
    }

    private static void Leaf(DrawingContext dc, Point c, double ang, Color col)
    {
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new Point(-8, 0), true, true);
            x.QuadraticBezierTo(new Point(0, -6), new Point(8, 0), true, true);
            x.QuadraticBezierTo(new Point(0, 6), new Point(-8, 0), true, true);
        }
        g.Transform = new TransformGroup { Children = { new RotateTransform(ang * 180 / Math.PI), new TranslateTransform(c.X, c.Y) } };
        g.Freeze();
        dc.DrawGeometry(B(col, 0.95), P(Color.FromRgb(0x0E, 0x5E, 0x33), 0.9, 0.6), g);
    }

    // ------------------------------------------------------------------ HALLOWEEN
    private static void Halloween(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed)
    {
        var orange = Color.FromRgb(0xFF, 0x7A, 0x1A);
        // orangefarbener Lichtsaum unten
        var glow = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0, orange.R, orange.G, orange.B), 0), new(Color.FromArgb(70, orange.R, orange.G, orange.B), 0.5), new(Color.FromArgb(0, orange.R, orange.G, orange.B), 1),
        }, 0);
        glow.Freeze();
        dc.DrawRectangle(glow, null, new Rect(r, h - 1.6, Math.Max(0, w - 2 * r), 1.6));

        if (seed % 3 == 1) Cobweb(dc, r);
        if (seed % 3 == 0) Pumpkin(dc, new Point(w - 28, h + 2), 13); // sitzt auf der Unterkante, ragt nicht in Buttons
        else if (seed % 3 == 2) Bat(dc, new Point(w - 34, -4), 0.8);
    }

    private static void Cobweb(DrawingContext dc, double r)
    {
        var pen = P(Colors.White, 0.26, 0.7);
        const double R = 26;
        var angles = new[] { 0.0, 0.33, 0.78, 1.22, 1.5708 };
        foreach (var a in angles) dc.DrawLine(pen, new Point(1, 1), new Point(1 + Math.Cos(a) * R, 1 + Math.Sin(a) * R));
        foreach (var rr in new[] { 9.0, 16.0, 23.0 })
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(1 + rr, 1), false, false);
                for (int i = 1; i < angles.Length; i++)
                {
                    var a = angles[i]; var am = (angles[i] + angles[i - 1]) / 2;
                    c.QuadraticBezierTo(new Point(1 + Math.Cos(am) * rr * 0.82, 1 + Math.Sin(am) * rr * 0.82), new Point(1 + Math.Cos(a) * rr, 1 + Math.Sin(a) * rr), true, true);
                }
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
    }

    private static void Pumpkin(DrawingContext dc, Point c, double s)
    {
        var body = new LinearGradientBrush(Color.FromRgb(0xFF, 0x9A, 0x2E), Color.FromRgb(0xC2, 0x4A, 0x08), 90);
        body.Freeze();
        dc.DrawEllipse(B(Color.FromRgb(0xFF, 0x7A, 0x1A), 0.25), null, c, s * 1.9, s * 1.5);
        foreach (var (dx, k) in new[] { (-0.55, 0.62), (0.55, 0.62), (0.0, 0.78) })
            dc.DrawEllipse(body, P(Color.FromRgb(0x7A, 0x2A, 0x05), 0.6, 0.6), new Point(c.X + dx * s * 0.75, c.Y), s * k, s * 0.82);
        dc.DrawRoundedRectangle(B(Color.FromRgb(0x4E, 0x6B, 0x1A)), null, new Rect(c.X - 1.4, c.Y - s * 1.12, 2.8, s * 0.45), 1, 1);
        var face = B(Color.FromRgb(0xFF, 0xE2, 0x7A));
        foreach (var sx in new[] { -1, 1 })
        {
            var eye = new StreamGeometry();
            using (var g = eye.Open())
            {
                g.BeginFigure(new Point(c.X + sx * s * 0.34, c.Y - s * 0.28), true, true);
                g.LineTo(new Point(c.X + sx * s * 0.16, c.Y - s * 0.02), true, true);
                g.LineTo(new Point(c.X + sx * s * 0.52, c.Y - s * 0.02), true, true);
            }
            eye.Freeze();
            dc.DrawGeometry(face, null, eye);
        }
        var mouth = new StreamGeometry();
        using (var g = mouth.Open())
        {
            g.BeginFigure(new Point(c.X - s * 0.45, c.Y + s * 0.18), true, true);
            g.LineTo(new Point(c.X + s * 0.45, c.Y + s * 0.18), true, true);
            g.LineTo(new Point(c.X + s * 0.28, c.Y + s * 0.42), true, true);
            g.LineTo(new Point(c.X - s * 0.28, c.Y + s * 0.42), true, true);
        }
        mouth.Freeze();
        dc.DrawGeometry(face, null, mouth);
    }

    private static void Bat(DrawingContext dc, Point c, double k)
    {
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new Point(-14, 0), true, true);
            x.BezierTo(new Point(-9, -6), new Point(-4, -3), new Point(-2, 2), true, true);
            x.BezierTo(new Point(0, -2), new Point(0, -2), new Point(2, 2), true, true);
            x.BezierTo(new Point(4, -3), new Point(9, -6), new Point(14, 0), true, true);
            x.BezierTo(new Point(8, -1), new Point(4, 5), new Point(0, 5), true, true);
            x.BezierTo(new Point(-4, 5), new Point(-8, -1), new Point(-14, 0), true, true);
        }
        g.Transform = new TransformGroup { Children = { new ScaleTransform(k, k), new TranslateTransform(c.X, c.Y) } };
        g.Freeze();
        dc.DrawGeometry(B(Color.FromRgb(0x14, 0x0A, 0x08), 0.95), P(Color.FromRgb(0xFF, 0x7A, 0x1A), 0.35, 0.6), g);
    }

    // ------------------------------------------------------------------ BLOODMOON
    private static void Bloodmoon(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed)
    {
        var red = Color.FromRgb(0xB3, 0x12, 0x1F);
        var glow = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0, 255, 46, 59), 0), new(Color.FromArgb(90, 255, 46, 59), 0.5), new(Color.FromArgb(0, 255, 46, 59), 1),
        }, 0);
        glow.Freeze();
        dc.DrawRectangle(glow, null, new Rect(r, h - 1.6, Math.Max(0, w - 2 * r), 1.6));
        // wenige, kleine Tropfen an der Oberkante (im Innenabstand)
        int n = 1 + seed % 3;
        for (int i = 0; i < n; i++)
        {
            var x = r + 24 + (w - 2 * r) * 0.5 * Rnd(seed, 90 + i);
            var len = 4 + Rnd(seed, 95 + i) * 4;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x - 3.5, 0.5), true, true);
                c.LineTo(new Point(x + 3.5, 0.5), true, true);
                c.BezierTo(new Point(x + 2, 3), new Point(x + 2.6, len), new Point(x, len + 2.4), true, true);
                c.BezierTo(new Point(x - 2.6, len), new Point(x - 2, 3), new Point(x - 3.5, 0.5), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(B(red, 0.92), null, g);
            dc.DrawEllipse(B(Colors.White, 0.35), null, new Point(x - 0.8, len), 0.7, 1.1);
        }
    }

    // ------------------------------------------------------------------ MIDNIGHT
    private static void Midnight(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed)
    {
        var moonlight = new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(26, 220, 230, 255), 0), new(Color.FromArgb(0, 220, 230, 255), 1),
        }) { Center = new Point(1, 0), GradientOrigin = new Point(1, 0), RadiusX = 0.6, RadiusY = 0.9 };
        moonlight.Freeze();
        dc.DrawRoundedRectangle(moonlight, null, new Rect(0.5, 0.5, w - 1, h - 1), r, r);
        for (int i = 0; i < 3; i++)
            Star(dc, new Point(w - 16 - Rnd(seed, 70 + i) * 80, -8 + Rnd(seed, 75 + i) * 5), 1.8 + Rnd(seed, 80 + i) * 1.8, p.Accent2);
    }

    private static void Star(DrawingContext dc, Point c, double s, Color col)
    {
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new Point(c.X, c.Y - s * 1.6), true, true);
            x.QuadraticBezierTo(c, new Point(c.X + s * 1.6, c.Y), true, true);
            x.QuadraticBezierTo(c, new Point(c.X, c.Y + s * 1.6), true, true);
            x.QuadraticBezierTo(c, new Point(c.X - s * 1.6, c.Y), true, true);
            x.QuadraticBezierTo(c, new Point(c.X, c.Y - s * 1.6), true, true);
        }
        g.Freeze();
        dc.DrawEllipse(B(col, 0.18), null, c, s * 2.2, s * 2.2);
        dc.DrawGeometry(B(col, 0.95), null, g);
    }

    // ------------------------------------------------------------------ CYBERPUNK
    private static void Cyberpunk(DrawingContext dc, double w, double h, double r, ThemePalette p, int seed)
    {
        var y = p.Accent; var cy = p.Accent2;
        var pen = P(y, 0.95, 2);
        const double L = 14, o = 3;
        dc.DrawLine(pen, new Point(w - L - r, -o), new Point(w + o, -o)); dc.DrawLine(pen, new Point(w + o, -o), new Point(w + o, L + r));
        dc.DrawLine(pen, new Point(-o, h - L - r), new Point(-o, h + o)); dc.DrawLine(pen, new Point(-o, h + o), new Point(L + r, h + o));
        // Datenkerbe auf der Oberkante
        var nx = w * (0.3 + Rnd(seed, 3) * 0.3);
        dc.DrawRectangle(B(cy, 0.25), null, new Rect(nx - 4, -3, 46, 6));
        dc.DrawRectangle(B(cy, 0.95), null, new Rect(nx, -1, 38, 2));
        for (int i = 0; i < 4; i++) dc.DrawRectangle(B(y, 0.9), null, new Rect(nx + 44 + i * 5, -1, 2.5, 2));
    }

    // ------------------------------------------------------------------ NEON
    private static void Neon(DrawingContext dc, double w, double h, double r, ThemePalette p, double hover)
    {
        if (hover <= 0.01) return;
        var rect = new Rect(0.5, 0.5, w - 1, h - 1);
        dc.DrawRoundedRectangle(null, P(p.Accent, 0.12 * hover, 9), rect, r, r);
        dc.DrawRoundedRectangle(null, P(p.Accent2, 0.28 * hover, 3.5), rect, r, r);
        dc.DrawRoundedRectangle(null, P(ThemeManager.Mix(p.Accent, Colors.White, 0.4), 0.85 * hover, 1.1), rect, r, r);
    }
}
