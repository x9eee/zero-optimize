using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ZeroOptimize.UI.Themes;

namespace ZeroOptimize.UI.Controls;

/// <summary>
/// Themenabhaengiger Hintergrund: weiche Licht-Orbs + Partikel (Punkte, Schnee, Glut, Raster, Regen, Funken).
/// Ressourcenschonend: max. 30 FPS, pausiert wenn unsichtbar/minimiert, 12 FPS wenn das Fenster inaktiv ist.
/// </summary>
public sealed class AnimatedBackground : FrameworkElement
{
    private struct Particle { public double X, Y, Vx, Vy, Size, Phase, Life; }

    private readonly Random _rnd = new(7);
    private Particle[] _particles = Array.Empty<Particle>();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrame;
    private bool _hooked;
    private ThemePalette _theme = ThemeManager.Current;
    private BackgroundMode _mode = AppSettings.Current.Background;
    private RadialGradientBrush[] _orbBrushes = Array.Empty<RadialGradientBrush>();

    // Neon-Risse (vorgerendert, pulsieren nur ueber die Deckkraft)
    private ImageSource? _cracksA, _cracksB;
    private Size _crackSize;
    private readonly DispatcherTimer _crackDebounce = new() { Interval = TimeSpan.FromMilliseconds(220) };

    /// <summary>Neon-Lichtrisse an den Fensterraendern anzeigen.</summary>
    public bool ShowCracks { get; set; } = true;

    public AnimatedBackground()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => { ThemeManager.ThemeChanged += OnTheme; AppSettings.Changed += OnSettings; OnTheme(); };
        Unloaded += (_, _) => { ThemeManager.ThemeChanged -= OnTheme; AppSettings.Changed -= OnSettings; Unhook(); };
        IsVisibleChanged += (_, _) => UpdateHook();
        _crackDebounce.Tick += (_, _) => { _crackDebounce.Stop(); BuildCracks(); InvalidateVisual(); };
        SizeChanged += (_, _) => { _crackDebounce.Stop(); _crackDebounce.Start(); };
    }

    private void OnSettings() => Dispatcher.BeginInvoke(() => { _mode = AppSettings.Current.Background; UpdateHook(); InvalidateVisual(); });

    private void OnTheme()
    {
        _theme = ThemeManager.Current;
        _orbBrushes = _theme.Orbs.Select(c =>
        {
            var b = new RadialGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x55, c.R, c.G, c.B), 0),
                new GradientStop(Color.FromArgb(0x18, c.R, c.G, c.B), 0.45),
                new GradientStop(Color.FromArgb(0x00, c.R, c.G, c.B), 1),
            });
            b.Freeze();
            return b;
        }).ToArray();
        int n = _theme.Particles switch { ParticleStyle.Snow => 90, ParticleStyle.Rain => 70, ParticleStyle.Grid => 26, ParticleStyle.Embers => 55, ParticleStyle.Stars => 110, _ => 60 };
        _particles = new Particle[n];
        for (int i = 0; i < n; i++) _particles[i] = Spawn(true);
        _mode = AppSettings.Current.Background;
        BuildCracks();
        UpdateHook();
        InvalidateVisual();
    }

    /// <summary>Erzeugt gezackte Neon-Lichtrisse an den Raendern (deterministisch, themenabhaengig) als Bitmap.</summary>
    private void BuildCracks()
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 50 || h < 50 || !ShowCracks) { _cracksA = _cracksB = null; return; }
        var dpi = VisualTreeHelper.GetDpi(this);
        var rnd = new Random(1337);
        ImageSource Render(bool groupA)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var c1 = _theme.Accent; var c2 = _theme.Accent2;
                void Shard(Point a, Point b, Point c, Color col, byte alpha)
                {
                    var g = new StreamGeometry();
                    using (var ctx = g.Open()) { ctx.BeginFigure(a, true, true); ctx.LineTo(b, true, false); ctx.LineTo(c, true, false); }
                    g.Freeze();
                    var br = new LinearGradientBrush(Color.FromArgb(alpha, col.R, col.G, col.B), Color.FromArgb(0, col.R, col.G, col.B), new Point(0, 0), new Point(1, 1));
                    br.Freeze();
                    dc.DrawGeometry(br, null, g);
                }
                void Bolt(Point from, Point to, Color col, double scale, int branches)
                {
                    var pts = new List<Point> { from };
                    int n = 8 + rnd.Next(4);
                    var dx = to.X - from.X; var dy = to.Y - from.Y; var len = Math.Sqrt(dx * dx + dy * dy);
                    var nx = -dy / len; var ny = dx / len;
                    for (int i = 1; i < n; i++)
                    {
                        var f = (double)i / n;
                        var j = (rnd.NextDouble() - 0.5) * 34 * scale;
                        pts.Add(new Point(from.X + dx * f + nx * j, from.Y + dy * f + ny * j));
                    }
                    pts.Add(to);
                    var g = new StreamGeometry();
                    using (var ctx = g.Open()) { ctx.BeginFigure(pts[0], false, false); for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], true, true); }
                    g.Freeze();
                    var bright = ThemeManager.Mix(col, Colors.White, 0.55);
                    foreach (var (th, a, cc) in new[] { (18.0, 0.035, col), (9.0, 0.08, col), (4.0, 0.22, col), (1.4, 0.85, bright) })
                    {
                        var pen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(255 * a), cc.R, cc.G, cc.B)), th * scale) { LineJoin = PenLineJoin.Miter, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                        pen.Freeze();
                        dc.DrawGeometry(null, pen, g);
                    }
                    for (int b = 0; b < branches; b++)
                    {
                        var k = 2 + rnd.Next(Math.Max(1, pts.Count - 4));
                        var s = pts[k];
                        var ang = Math.Atan2(dy, dx) + (rnd.NextDouble() > 0.5 ? 1 : -1) * (0.5 + rnd.NextDouble() * 0.5);
                        var l = len * (0.18 + rnd.NextDouble() * 0.2);
                        Bolt2(s, new Point(s.X + Math.Cos(ang) * l, s.Y + Math.Sin(ang) * l), col, scale * 0.6);
                    }
                }
                void Bolt2(Point from, Point to, Color col, double scale) => Bolt(from, to, col, scale, 0);

                if (groupA)
                {
                    // oben links (hinter dem Logo) und unten links
                    Shard(new Point(0, h * 0.02), new Point(w * 0.26, 0), new Point(0, h * 0.30), c1, 0x30);
                    Shard(new Point(0, h * 0.70), new Point(0, h), new Point(w * 0.20, h), c1, 0x26);
                    Bolt(new Point(w * 0.215, -4), new Point(-4, h * 0.20), c1, 1.0, 2);
                    Bolt(new Point(w * 0.11, -4), new Point(-4, h * 0.09), c2, 0.7, 1);
                    Bolt(new Point(-4, h * 0.80), new Point(w * 0.17, h + 4), c1, 0.9, 1);
                    Bolt(new Point(-4, h * 0.93), new Point(w * 0.07, h + 4), c2, 0.6, 0);
                }
                else
                {
                    // oben rechts und unten rechts
                    Shard(new Point(w, 0), new Point(w * 0.80, 0), new Point(w, h * 0.30), c2, 0x22);
                    Shard(new Point(w, h), new Point(w, h * 0.66), new Point(w * 0.78, h), c1, 0x2A);
                    Bolt(new Point(w * 0.82, -4), new Point(w + 4, h * 0.24), c1, 0.9, 2);
                    Bolt(new Point(w * 0.93, -4), new Point(w + 4, h * 0.10), c2, 0.6, 0);
                    Bolt(new Point(w + 4, h * 0.70), new Point(w * 0.80, h + 4), c1, 1.0, 2);
                    Bolt(new Point(w + 4, h * 0.86), new Point(w * 0.90, h + 4), c2, 0.65, 1);
                }
            }
            var rtb = new RenderTargetBitmap(Math.Max(1, (int)(w * dpi.DpiScaleX)), Math.Max(1, (int)(h * dpi.DpiScaleY)), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }
        try
        {
            _cracksA = Render(true);
            _cracksB = Render(false);
            _crackSize = new Size(w, h);
        }
        catch (Exception ex) { Log.Warn("Hintergrund-Effekte: " + ex.Message); _cracksA = _cracksB = null; }
    }

    private Particle Spawn(bool anywhere)
    {
        var p = new Particle { X = _rnd.NextDouble(), Y = anywhere ? _rnd.NextDouble() : 0, Phase = _rnd.NextDouble() * Math.PI * 2, Life = _rnd.NextDouble() };
        switch (_theme.Particles)
        {
            case ParticleStyle.Snow: p.Size = 1 + _rnd.NextDouble() * 2.4; p.Vy = 0.02 + _rnd.NextDouble() * 0.035; p.Vx = 0.004; if (!anywhere) p.Y = -0.02; break;
            case ParticleStyle.Embers: p.Size = 1 + _rnd.NextDouble() * 2; p.Vy = -(0.015 + _rnd.NextDouble() * 0.03); if (!anywhere) p.Y = 1.02; break;
            case ParticleStyle.Rain: p.Size = 10 + _rnd.NextDouble() * 18; p.Vy = 0.25 + _rnd.NextDouble() * 0.2; if (!anywhere) p.Y = -0.05; break;
            case ParticleStyle.Grid: p.Size = 1.5 + _rnd.NextDouble() * 1.5; p.Vy = -(0.01 + _rnd.NextDouble() * 0.02); if (!anywhere) p.Y = 1.02; break;
            case ParticleStyle.Stars: p.Size = 0.5 + Math.Pow(_rnd.NextDouble(), 3) * 1.8; p.Vy = 0; p.Vx = 0.0006; p.Y = _rnd.NextDouble() * 0.75; if (!anywhere) p.X = -0.02; break;
            default: p.Size = 0.8 + _rnd.NextDouble() * 1.8; p.Vy = -(0.004 + _rnd.NextDouble() * 0.012); p.Vx = (_rnd.NextDouble() - 0.5) * 0.004; if (!anywhere) p.Y = 1.02; break;
        }
        return p;
    }

    private bool ShouldAnimate => IsVisible && (_mode == BackgroundMode.Animated || _mode == BackgroundMode.Particles) && !AppSettings.Current.ReduceAnimations
                                 && Application.Current?.MainWindow?.WindowState != WindowState.Minimized;

    private void UpdateHook()
    {
        if (ShouldAnimate && !_hooked) { CompositionTarget.Rendering += OnFrame; _hooked = true; }
        else if (!ShouldAnimate) Unhook();
    }

    private void Unhook() { if (_hooked) { CompositionTarget.Rendering -= OnFrame; _hooked = false; } }

    private void OnFrame(object? sender, EventArgs e)
    {
        var t = _clock.Elapsed.TotalSeconds;
        var active = Application.Current?.MainWindow?.IsActive ?? true;
        var fps = active ? 30.0 : 12.0;
        if (t - _lastFrame < 1.0 / fps) return;
        var dt = Math.Min(0.1, t - _lastFrame);
        _lastFrame = t;
        if (!ShouldAnimate) { Unhook(); return; }
        var speed = _theme.AnimationSpeed;
        for (int i = 0; i < _particles.Length; i++)
        {
            ref var p = ref _particles[i];
            p.Y += p.Vy * dt * speed;
            p.X += (p.Vx + (_theme.Particles == ParticleStyle.Snow ? Math.Sin(t * 0.8 + p.Phase) * 0.006 : 0)) * dt * speed;
            p.Life += dt * 0.25;
            if (p.Y < -0.05 || p.Y > 1.06 || p.X < -0.05 || p.X > 1.05) p = Spawn(false);
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        if (TryFindResource("Brush.BgGradient") is Brush bg) dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
        if (_mode == BackgroundMode.Off) return;

        var t = _clock.Elapsed.TotalSeconds * _theme.AnimationSpeed * (_mode == BackgroundMode.Animated && !AppSettings.Current.ReduceAnimations ? 1 : 0);
        double[,] anchors = { { 0.18, 0.12, 0.55 }, { 0.85, 0.30, 0.45 }, { 0.55, 0.95, 0.60 } };
        for (int i = 0; i < _orbBrushes.Length && i < 3; i++)
        {
            var cx = w * (anchors[i, 0] + 0.06 * Math.Sin(t * 0.05 + i * 2.1));
            var cy = h * (anchors[i, 1] + 0.07 * Math.Cos(t * 0.04 + i * 1.3));
            var r = Math.Max(w, h) * anchors[i, 2];
            dc.DrawEllipse(_orbBrushes[i], null, new Point(cx, cy), r, r * 0.8);
        }

        // Neon-Risse: pulsieren sanft gegeneinander versetzt
        if (_cracksA != null && _cracksB != null)
        {
            var rect = new Rect(0, 0, w, h);
            var animate = _mode != BackgroundMode.Static && !AppSettings.Current.ReduceAnimations;
            var tt = _clock.Elapsed.TotalSeconds;
            dc.PushOpacity(animate ? 0.72 + 0.28 * Math.Sin(tt * 0.55) : 0.9);
            dc.DrawImage(_cracksA, rect);
            dc.Pop();
            dc.PushOpacity(animate ? 0.72 + 0.28 * Math.Sin(tt * 0.55 + 2.2) : 0.9);
            dc.DrawImage(_cracksB, rect);
            dc.Pop();
        }

        if (_theme.Moon is Color moon) DrawMoon(dc, w, h, moon, _clock.Elapsed.TotalSeconds);
        if (_mode == BackgroundMode.Static) return;
        var accent = _theme.Accent; var accent2 = _theme.Accent2;
        if (_theme.Particles == ParticleStyle.Grid) DrawGrid(dc, w, h, t, accent2);
        foreach (var p in _particles)
        {
            var x = p.X * w; var y = p.Y * h;
            var tw = 0.5 + 0.5 * Math.Sin(_clock.Elapsed.TotalSeconds * 1.5 + p.Phase);
            switch (_theme.Particles)
            {
                case ParticleStyle.Snow:
                    dc.DrawEllipse(Br(Color.FromRgb(235, 245, 255), 90 + 110 * tw), null, new Point(x, y), p.Size, p.Size); break;
                case ParticleStyle.Embers:
                    var ember = ThemeManager.Mix(accent, Color.FromRgb(255, 210, 120), 0.35 * tw);
                    dc.DrawEllipse(Br(ember, 60 + 150 * tw), null, new Point(x, y), p.Size, p.Size); break;
                case ParticleStyle.Rain:
                    dc.DrawLine(PenOf(accent2, 70, 1), new Point(x, y), new Point(x, y + p.Size)); break;
                case ParticleStyle.Stars:
                    var sa = 40 + 200 * tw * tw;
                    dc.DrawEllipse(Br(Color.FromRgb(230, 236, 255), sa), null, new Point(x, y), p.Size, p.Size);
                    if (p.Size > 1.6 && tw > 0.9) { var sp = PenOf(accent2, sa * 0.6, 0.7); dc.DrawLine(sp, new Point(x - 5, y), new Point(x + 5, y)); dc.DrawLine(sp, new Point(x, y - 5), new Point(x, y + 5)); }
                    break;
                case ParticleStyle.Sparks:
                    var a = 40 + 180 * tw * tw;
                    dc.DrawEllipse(Br(accent, a), null, new Point(x, y), p.Size * 0.9, p.Size * 0.9);
                    if (tw > 0.85) { var pen = PenOf(accent, a, 0.8); dc.DrawLine(pen, new Point(x - 4, y), new Point(x + 4, y)); dc.DrawLine(pen, new Point(x, y - 4), new Point(x, y + 4)); }
                    break;
                default:
                    var c = FirstHalf(p.Phase) ? accent : accent2;
                    dc.DrawEllipse(Br(c, 35 + 110 * tw), null, new Point(x, y), p.Size, p.Size); break;
            }
        }
        static bool FirstHalf(double phase) => phase < Math.PI;
    }

    // ---------------- Pinsel-Cache: keine Neuanlage von Brushes/Pens pro Partikel und Frame (weniger GC-Last)
    private static readonly Dictionary<uint, SolidColorBrush> BrushCache = new();
    private static readonly Dictionary<ulong, Pen> PenCache = new();

    private static SolidColorBrush Br(Color c, double alpha)
    {
        var a = (byte)(Math.Clamp(alpha, 0, 255) / 16) * 16;
        var key = ((uint)a << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        if (!BrushCache.TryGetValue(key, out var b))
        {
            if (BrushCache.Count > 4000) BrushCache.Clear();
            b = new SolidColorBrush(Color.FromArgb((byte)a, c.R, c.G, c.B)); b.Freeze(); BrushCache[key] = b;
        }
        return b;
    }

    private static Pen PenOf(Color c, double alpha, double thickness)
    {
        var b = Br(c, alpha);
        var key = ((ulong)b.Color.A << 56) | ((ulong)c.R << 48) | ((ulong)c.G << 40) | ((ulong)c.B << 32) | (uint)(thickness * 100);
        if (!PenCache.TryGetValue(key, out var p))
        {
            if (PenCache.Count > 2000) PenCache.Clear();
            p = new Pen(b, thickness); p.Freeze(); PenCache[key] = p;
        }
        return p;
    }

    /// <summary>Mond fuer Midnight, Halloween und Bloodmoon: weicher Halo, Scheibe mit Kratern, ruhiges Leuchten.</summary>
    private static void DrawMoon(DrawingContext dc, double w, double h, Color c, double t)
    {
        // Gedimmt und klein: Atmosphaere ohne Kontrastverlust fuer halbtransparente Bedienelemente davor
        var center = new Point(w * 0.885, h * 0.115);
        var r = Math.Min(w, h) * 0.05;
        var pulse = 0.85 + 0.15 * Math.Sin(t * 0.4);
        dc.PushOpacity(0.5);
        var halo = new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb((byte)(70 * pulse), c.R, c.G, c.B), 0.0), new(Color.FromArgb((byte)(26 * pulse), c.R, c.G, c.B), 0.35), new(Color.FromArgb(0, c.R, c.G, c.B), 1.0),
        });
        halo.Freeze();
        dc.DrawEllipse(halo, null, center, r * 4.5, r * 4.5);
        var disc = new RadialGradientBrush(ThemeManager.Mix(c, Colors.White, 0.55), ThemeManager.Mix(c, Colors.Black, 0.15)) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.4, 0.35) };
        disc.Freeze();
        dc.DrawEllipse(disc, null, center, r, r);
        var crater = Br(ThemeManager.Mix(c, Colors.Black, 0.35), 70);
        dc.DrawEllipse(crater, null, new Point(center.X - r * 0.3, center.Y - r * 0.1), r * 0.22, r * 0.18);
        dc.DrawEllipse(crater, null, new Point(center.X + r * 0.25, center.Y + r * 0.3), r * 0.15, r * 0.13);
        dc.DrawEllipse(crater, null, new Point(center.X + r * 0.35, center.Y - r * 0.35), r * 0.1, r * 0.09);
        dc.Pop();
    }

    private static void DrawGrid(DrawingContext dc, double w, double h, double t, Color c)
    {
        var horizon = h * 0.62;
        var pen = PenOf(c, 26, 1);
        var off = (t * 0.25) % 1.0;
        for (int k = 0; k < 14; k++)
        {
            var z = (k + off) / 14.0;
            var y = horizon + (h - horizon) * z * z;
            dc.DrawLine(pen, new Point(0, y), new Point(w, y));
        }
        for (int k = -12; k <= 12; k++)
        {
            var x0 = w / 2 + k * w * 0.012;
            var x1 = w / 2 + k * w * 0.11;
            dc.DrawLine(pen, new Point(x0, horizon), new Point(x1, h));
        }
    }
}
