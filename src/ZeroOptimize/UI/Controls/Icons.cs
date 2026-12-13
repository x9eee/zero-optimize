using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace ZeroOptimize.UI.Controls;

/// <summary>Eigenes Strich-Iconset (24x24 Raster) fuer ZERO OPTIMIZE.</summary>
public static class Icons
{
    private static Geometry G(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }

    public static readonly Geometry Pulse = G("M2 12h4l3-7 4 14 3-7h6");
    public static readonly Geometry Sliders = G("M4 6h9 M17 6h3 M4 12h3 M11 12h9 M4 18h11 M19 18h1 M15 4v4 M9 10v4 M17 16v4");
    public static readonly Geometry Undo = G("M9 14L4 9l5-5 M4 9h10.5a5.5 5.5 0 0 1 0 11H11");
    public static readonly Geometry Scale = G("M12 4v16 M7 20h10 M5 7h14 M5 7l-3 6a3 3 0 0 0 6 0z M19 7l-3 6a3 3 0 0 0 6 0z M12 4h.01");
    public static readonly Geometry Diamond = G("M7 4h10l4 5-9 11L3 9z M3 9h18 M9 4l3 5 3-5 M12 9v11");
    public static readonly Geometry Block = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M5.6 5.6l12.8 12.8");
    public static readonly Geometry Pause = G("M8 5v14 M16 5v14");
    public static readonly Geometry Bell = G("M6 16V11a6 6 0 0 1 12 0v5l2 2H4z M10 20a2 2 0 0 0 4 0");
    public static readonly Geometry Edit = G("M4 20h4L19 9l-4-4L4 16z M13.5 6.5l4 4");
    public static readonly Geometry Code = G("M8 7l-5 5 5 5 M16 7l5 5-5 5 M14 4l-4 16");
    public static readonly Geometry Layers = G("M12 2.5l9.5 5-9.5 5-9.5-5z M2.5 12.5l9.5 5 9.5-5 M2.5 17l9.5 5 9.5-5");
    public static readonly Geometry Gamepad = G("M7 8h10a5 5 0 0 1 4.8 6.4l-.9 3a2.5 2.5 0 0 1-4.2 1L14.5 16h-5l-2.2 2.4a2.5 2.5 0 0 1-4.2-1l-.9-3A5 5 0 0 1 7 8z M7 10.5v3.5 M5.25 12.25h3.5 M15.5 11.5h.01 M17.5 13.5h.01");
    public static readonly Geometry Gear = G("M12 8.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7z M12 2v3 M12 19v3 M4.9 4.9l2.1 2.1 M17 17l2.1 2.1 M2 12h3 M19 12h3 M4.9 19.1l2.1-2.1 M17 7l2.1-2.1");
    public static readonly Geometry Logout = G("M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3 M10 17l5-5-5-5 M15 12H3");
    public static readonly Geometry Cpu = G("M7 7h10v10H7z M10 10h4v4h-4z M9.5 3v4 M14.5 3v4 M9.5 17v4 M14.5 17v4 M3 9.5h4 M3 14.5h4 M17 9.5h4 M17 14.5h4");
    public static readonly Geometry Gpu = G("M3 7h15a3 3 0 0 1 3 3v5a2 2 0 0 1-2 2H3z M3 5v14 M10.5 10a2 2 0 1 0 0 4 2 2 0 0 0 0-4z M15.5 11h2.5 M15.5 13.5h2.5 M7 17v2.5 M11 17v2.5");
    public static readonly Geometry Ram = G("M2.5 8h19v7.5h-19z M6 11v2 M10 11v2 M14 11v2 M18 11v2 M5 15.5v3 M19 15.5v3");
    public static readonly Geometry Network = G("M5 12.5a10 10 0 0 1 14 0 M8.5 16a5 5 0 0 1 7 0 M1.5 9a15 15 0 0 1 21 0 M12 19.5h.01");
    public static readonly Geometry Disk = G("M4 5h16v14H4z M4 14h16 M16.5 16.5h.01 M7 16.5h5");
    public static readonly Geometry Window = G("M3 5h18v14H3z M3 9h18 M6 7h.01 M8.5 7h.01");
    public static readonly Geometry Gauge = G("M12 14l4.5-4.5 M3.5 17.5a9 9 0 1 1 17 0 M12 5.5v1.5 M5.6 8.1l1.1 1 M18.4 8.1l-1.1 1");
    public static readonly Geometry Keyboard = G("M2.5 6h19v12h-19z M6 10h.01 M9.5 10h.01 M13 10h.01 M16.5 10h.01 M18 10h.01 M7 14h10");
    public static readonly Geometry Search = G("M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14z M20.5 20.5l-4.6-4.6");
    public static readonly Geometry Check = G("M5 12.5l4.5 4.5L19 7.5");
    public static readonly Geometry X = G("M6 6l12 12 M18 6L6 18");
    public static readonly Geometry Warning = G("M12 3.5l9.5 16.5h-19z M12 10v4.5 M12 17.5h.01");
    public static readonly Geometry Shield = G("M12 2.5l8 3v6c0 5-3.4 8.6-8 10-4.6-1.4-8-5-8-10v-6z M8.5 12l2.5 2.5 4.5-5");
    public static readonly Geometry Bolt = G("M13 2.5L4.5 14H12l-1 7.5L19.5 10H12z");
    public static readonly Geometry Play = G("M7 4.5v15l12.5-7.5z");
    public static readonly Geometry Stop = G("M6 6h12v12H6z");
    public static readonly Geometry Refresh = G("M20 11a8 8 0 0 0-14.6-4.5L3.5 8.5 M3.5 3.5v5h5 M4 13a8 8 0 0 0 14.6 4.5l1.9-2 M20.5 20.5v-5h-5");
    public static readonly Geometry Chart = G("M4 20V11 M10 20V4 M16 20v-7 M22 20H2");
    public static readonly Geometry Spark = G("M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8z M19 15.5l.8 2.2 2.2.8-2.2.8-.8 2.2-.8-2.2-2.2-.8 2.2-.8z");
    public static readonly Geometry Overlay = G("M3 4h18v14H3z M6 7h5v3H6z M8 21h8");
    public static readonly Geometry Folder = G("M3 6h6l2 2h10v11H3z");
    public static readonly Geometry Plus = G("M12 5v14 M5 12h14");
    public static readonly Geometry Trash = G("M4 7h16 M9 7V4h6v3 M6 7l1 13h10l1-13");
    public static readonly Geometry Clock = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M12 7.5V12l3 2");
    public static readonly Geometry User = G("M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8z M4 21c0-4 3.6-6.5 8-6.5s8 2.5 8 6.5");
    public static readonly Geometry Key = G("M7.5 16.5a4.5 4.5 0 1 1 4-6.5h9.5v3h-2v2.5h-3V13h-4.5a4.5 4.5 0 0 1-4 3.5z M6.5 12h.01");
    public static readonly Geometry Palette = G("M12 3a9 9 0 1 0 0 18c1 0 1.5-.8 1.5-1.6 0-1.2-1-1.5-1-2.5S13.3 15 14.5 15H17a4 4 0 0 0 4-4c0-4.5-4-8-9-8z M7.5 11h.01 M10 7.5h.01 M14.5 7.5h.01");
    public static readonly Geometry Globe = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M3 12h18 M12 3c2.5 2.5 3.5 5.5 3.5 9s-1 6.5-3.5 9c-2.5-2.5-3.5-5.5-3.5-9s1-6.5 3.5-9z");
    public static readonly Geometry Minimize = G("M5 12h14");
    public static readonly Geometry Maximize = G("M5 5h14v14H5z");
    public static readonly Geometry RestoreWin = G("M8 8h11v11H8z M5 16V5h11");
    public static readonly Geometry External = G("M14 4h6v6 M20 4l-9 9 M18 14v6H4V6h6");
    public static readonly Geometry InfoCircle = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M12 11v5.5 M12 7.5h.01");
    public static readonly Geometry Temp = G("M10 4a2 2 0 0 1 4 0v10a4 4 0 1 1-4 0z M12 9v7");
    public static readonly Geometry Broom = G("M9 3h6 M10 3v5L4 20h16L14 8V3 M7 15h10");
    public static readonly Geometry Power = G("M12 3v8 M6.3 6.3a8 8 0 1 0 11.4 0");
    public static readonly Geometry Mouse = G("M12 3a6 6 0 0 0-6 6v6a6 6 0 0 0 12 0V9a6 6 0 0 0-6-6z M12 7v3");
    public static readonly Geometry Download = G("M12 4v12 M7 11l5 5 5-5 M5 20h14");
    public static readonly Geometry Upload = G("M12 20V8 M7 13l5-5 5 5 M5 4h14");
    public static readonly Geometry Lock = G("M5 11h14v10H5z M8 11V7a4 4 0 0 1 8 0v4");
    public static readonly Geometry Copy = G("M8 8h12v12H8z M16 8V4H4v12h4");
    public static readonly Geometry Eye = G("M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z");
    public static readonly Geometry List = G("M8 6h13 M8 12h13 M8 18h13 M3.5 6h.01 M3.5 12h.01 M3.5 18h.01");
    public static readonly Geometry Image = G("M3 4h18v16H3z M3 16l5-5 4 4 3-3 6 6 M15.5 8.5h.01");
    public static readonly Geometry Crosshair = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M12 2v5 M12 17v5 M2 12h5 M17 12h5");
    public static readonly Geometry City = G("M3 21V10h5v11 M8 21V4h7v17 M15 21v-8h6v8 M2 21h20 M11 8h1 M11 11h1 M11 14h1");
    public static readonly Geometry Storm = G("M12 3a9 9 0 1 0 9 9 M12 7a5 5 0 1 0 5 5 M12 11a1 1 0 1 0 1 1 M21 3l-6 6");
    public static readonly Geometry Wifi = Network;
    public static readonly Geometry Home = G("M3 11l9-7.5 9 7.5 M5.5 9.5V20h5v-5.5h3V20h5V9.5");
    public static readonly Geometry Wrench = G("M14.5 3.5a5 5 0 0 0-4.6 6.9l-6.4 6.4a2 2 0 0 0 2.8 2.8l6.4-6.4a5 5 0 0 0 6.9-4.6l-3 3-2.8-.6-.6-2.8z");
    public static readonly Geometry Bin = G("M4 7h16 M9 7V4h6v3 M6 7l1 13h10l1-13 M10 11v6 M14 11v6");
    public static readonly Geometry Cube = G("M12 2.5l8.5 4.75v9.5L12 21.5l-8.5-4.75v-9.5z M3.5 7.25L12 12l8.5-4.75 M12 12v9.5");
    public static readonly Geometry Crown = G("M3.5 8l4.5 4 4-7 4 7 4.5-4-1.5 10h-14z M6 21h12");
    public static readonly Geometry Rocket = G("M9 12c1.5-5 5-8.5 11-9-.5 6-4 9.5-9 11z M9.5 14.5c-2 .5-3.5 2-4 5 3-.5 4.5-2 5-4 M9 12H5.5l2.5-3.5h3 M12 15v3.5l3.5-2.5v-3 M15 8.5h.01");
    public static readonly Geometry Monitor = G("M3 4h18v12H3z M8 20h8 M12 16v4");
    public static readonly Geometry Star = G("M12 3l2.8 5.8 6.2.9-4.5 4.4 1.1 6.2L12 17.4l-5.6 2.9 1.1-6.2L3 9.7l6.2-.9z");
    public static readonly Geometry ChevronRight = G("M9 5l7 7-7 7");
    public static readonly Geometry ArrowRight = G("M5 12h14 M13 6l6 6-6 6");
    public static readonly Geometry CheckCircle = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M8 12.5l3 3 5.5-6");
    public static readonly Geometry Brain = G("M9 4a3 3 0 0 0-3 3 3 3 0 0 0-2 5 3 3 0 0 0 2 5 3 3 0 0 0 5 1V5a3 3 0 0 0-2-1z M15 4a3 3 0 0 1 3 3 3 3 0 0 1 2 5 3 3 0 0 1-2 5 3 3 0 0 1-5 1V5a3 3 0 0 1 2-1z M8 9.5h2 M14 13.5h2");
    public static readonly Geometry Panes = G("M3 5.2l7.8-1.1v7.4H3z M13 3.8l8-1.1v8.8h-8z M3 13.3h7.8v7.4L3 19.6z M13 13.3h8v8.8l-8-1.1z");
    public static readonly Geometry Board = G("M4 4h16v16H4z M8 8h4v4H8z M15 7.5h2 M15 10.5h2 M7 15h10 M7 17.5h6");
    public static readonly Geometry Target = G("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M12 7a5 5 0 1 0 0 10 5 5 0 0 0 0-10z M12 11a1 1 0 1 0 0 2 1 1 0 0 0 0-2z");
}

/// <summary>Leichtgewichtiges Vektor-Icon, uebernimmt die Vordergrundfarbe des Elternelements.</summary>
public sealed class Icon : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(nameof(Data), typeof(Geometry), typeof(Icon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(Icon),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(Icon),
        new FrameworkPropertyMetadata(1.8, FrameworkPropertyMetadataOptions.AffectsRender));

    public Geometry? Data { get => (Geometry?)GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Icon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Optionale Flaechenfuellung (Duotone-Look).</summary>
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }

    public Icon() { Width = 18; Height = 18; SnapsToDevicePixels = false; }

    protected override void OnRender(DrawingContext dc)
    {
        if (Data == null || ActualWidth <= 0) return;
        var s = Math.Min(ActualWidth, ActualHeight) / 24.0;
        var ox = (ActualWidth - 24 * s) / 2; var oy = (ActualHeight - 24 * s) / 2;
        var pen = new Pen(Foreground, StrokeThickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.PushTransform(new MatrixTransform(s, 0, 0, s, ox, oy));
        dc.DrawGeometry(Fill, pen, Data);
        dc.Pop();
    }
}
