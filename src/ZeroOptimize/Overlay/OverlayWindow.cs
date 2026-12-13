using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ZeroOptimize.Core.Native;
using ZeroOptimize.Monitoring;

namespace ZeroOptimize.Overlay;

/// <summary>Overlay-Inhalt (wird im Ingame-Fenster und in der Live-Vorschau verwendet).</summary>
public sealed class OverlayView : Border
{
    private readonly StackPanel _panel = new();
    private readonly Dictionary<string, (TextBlock label, TextBlock value)> _rows = new();
    public bool PreviewMode { get; set; }

    public OverlayView() { Child = _panel; ApplyStyle(); }

    public void ApplyStyle()
    {
        var o = AppSettings.Current.Overlay;
        Color fg, acc;
        try { fg = (Color)ColorConverter.ConvertFromString(o.Color); } catch { fg = Colors.White; }
        try { acc = (Color)ColorConverter.ConvertFromString(o.AccentColor); } catch { acc = Color.FromRgb(0x7C, 0x5C, 0xFF); }
        _panel.Orientation = o.Horizontal ? Orientation.Horizontal : Orientation.Vertical;
        Padding = new Thickness(o.Style == OverlayStyle.Clean || o.Style == OverlayStyle.Minimal ? 2 : o.Padding);
        CornerRadius = new CornerRadius(o.Style == OverlayStyle.Box ? 4 : 10);
        BorderThickness = new Thickness(0);
        Effect = null;
        switch (o.Style)
        {
            case OverlayStyle.Glass:
                Background = new SolidColorBrush(Color.FromArgb(0x7A, 0x0A, 0x0E, 0x18));
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)); BorderThickness = new Thickness(1);
                break;
            case OverlayStyle.Box:
                Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x05, 0x06, 0x0A));
                break;
            case OverlayStyle.Neon:
                Background = new SolidColorBrush(Color.FromArgb(0x99, 0x08, 0x05, 0x14));
                BorderBrush = new SolidColorBrush(acc); BorderThickness = new Thickness(1.5);
                Effect = new DropShadowEffect { Color = acc, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.8 };
                break;
            default:
                Background = Brushes.Transparent;
                break;
        }
        Opacity = Math.Clamp(o.Opacity, 0.2, 1);
        foreach (var (label, value) in _rows.Values) StyleRow(label, value, o, fg, acc);
    }

    private static void StyleRow(TextBlock label, TextBlock value, OverlaySettings o, Color fg, Color acc)
    {
        var font = new FontFamily(new Uri("pack://application:,,,/"), "./Assets/Fonts/#JetBrains Mono");
        label.FontFamily = value.FontFamily = font;
        label.FontSize = Math.Max(8, o.FontSize * 0.82); value.FontSize = Math.Max(8, o.FontSize);
        label.FontWeight = FontWeights.Bold; value.FontWeight = FontWeights.SemiBold;
        label.Foreground = new SolidColorBrush(o.Style == OverlayStyle.Neon ? acc : Color.FromArgb(0xC0, fg.R, fg.G, fg.B));
        value.Foreground = new SolidColorBrush(fg);
        Effect? shadow = o.Style is OverlayStyle.Clean or OverlayStyle.Minimal ? new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Opacity = 0.9 } : null;
        label.Effect = shadow; value.Effect = shadow;
        label.Visibility = o.Style == OverlayStyle.Minimal ? Visibility.Collapsed : Visibility.Visible;
        label.Width = o.Style == OverlayStyle.Minimal ? double.NaN : Math.Max(8, o.FontSize) * 3.6;
    }

    private void SetRow(string key, string label, string value)
    {
        if (!_rows.TryGetValue(key, out var r))
        {
            var o = AppSettings.Current.Overlay;
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = o.Horizontal ? new Thickness(0, 0, 14, 0) : new Thickness(0, 1, 0, 1) };
            var l = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            var v = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(l); sp.Children.Add(v);
            _panel.Children.Add(sp);
            Color fg; try { fg = (Color)ColorConverter.ConvertFromString(o.Color); } catch { fg = Colors.White; }
            Color acc; try { acc = (Color)ColorConverter.ConvertFromString(o.AccentColor); } catch { acc = Colors.MediumPurple; }
            StyleRow(l, v, o, fg, acc);
            r = (l, v); _rows[key] = r;
        }
        r.label.Text = label;
        if (r.value.Text != value) r.value.Text = value;
    }

    public void Rebuild() { _panel.Children.Clear(); _rows.Clear(); ApplyStyle(); }

    /// <summary>Aktualisiert die Werte. FPS stammen vom Vordergrundprozess (ETW-Present-Ereignisse).</summary>
    public void Update(LiveSnapshot s, double? pingMs)
    {
        var o = AppSettings.Current.Overlay;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        if (o.ShowFps || o.ShowFrameTime)
        {
            FpsReading? fps = null;
            if (!PreviewMode)
            {
                Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out var pid);
                fps = FpsMonitor.Instance.Read((int)pid);
            }
            else fps = new FpsReading(144, 118, 6.9, 0);
            var state = FpsMonitor.Instance.State;
            if (o.ShowFps) SetRow("fps", "FPS", fps.HasValue ? $"{fps.Value.Fps:0}{(double.IsNaN(fps.Value.Low1Pct) ? "" : $"  1%{fps.Value.Low1Pct:0}")}" : state == FpsState.NeedsAdmin ? "Admin" : "—");
            if (o.ShowFrameTime) SetRow("ft", "MS", fps.HasValue && !double.IsNaN(fps.Value.FrameTimeMs) ? fps.Value.FrameTimeMs.ToString("0.0", ci) : "—");
        }
        if (o.ShowCpu || o.ShowCpuTemp)
            SetRow("cpu", "CPU", (o.ShowCpu ? $"{s.CpuUsage:0}%" : "") + (o.ShowCpuTemp && s.CpuTemp.HasValue ? $"  {s.CpuTemp:0}°" : ""));
        if (o.ShowGpu || o.ShowGpuTemp)
            SetRow("gpu", "GPU", (o.ShowGpu && !double.IsNaN(s.Gpu.Usage) ? $"{s.Gpu.Usage:0}%" : o.ShowGpu ? "—" : "") + (o.ShowGpuTemp && s.Gpu.Temperature.HasValue ? $"  {s.Gpu.Temperature:0}°" : ""));
        if (o.ShowRam) SetRow("ram", "RAM", $"{s.RamPct:0}%  {s.RamUsedBytes / 1073741824.0:0.0}G");
        if (o.ShowVram) SetRow("vram", "VRAM", double.IsNaN(s.Gpu.VramUsedBytes) ? "—" : $"{s.Gpu.VramUsedBytes / 1073741824.0:0.0}/{(double.IsNaN(s.Gpu.VramTotalBytes) ? 0 : s.Gpu.VramTotalBytes / 1073741824.0):0}G");
        if (o.ShowPing) SetRow("ping", "NET", pingMs.HasValue ? $"{pingMs:0} ms" : "—");
        if (o.ShowClock) SetRow("clock", "TIME", DateTime.Now.ToString("HH:mm"));
    }
}

/// <summary>
/// Ingame-Overlay: transparentes, klick-durchlaessiges, immer oben liegendes Fenster ohne Taskleisteneintrag.
/// Funktioniert ueber Spielen im Fenster-/Rahmenlos-Modus (und exklusivem Vollbild mit aktiven Vollbildoptimierungen).
/// </summary>
public sealed class OverlayWindow : Window
{
    private readonly OverlayView _view = new();
    private int _tick;

    public OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Focusable = false;
        Title = "ZERO Overlay";
        Content = _view;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            var ex = Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE).ToInt64();
            ex |= Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOPMOST;
            Win32.SetWindowLongPtr(h, Win32.GWL_EXSTYLE, new IntPtr(ex));
        };
        SizeChanged += (_, _) => Reposition();
    }

    public void Rebuild() => _view.Rebuild();

    public void Update(LiveSnapshot s, double? pingMs)
    {
        _view.Update(s, pingMs);
        if (++_tick % 3 == 0) KeepOnTop();
    }

    private void KeepOnTop()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h != IntPtr.Zero) Win32.SetWindowPos(h, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        Reposition();
    }

    /// <summary>Positioniert das Overlay auf dem Monitor des Vordergrundfensters (9 Positionen + Abstand).</summary>
    public void Reposition()
    {
        var o = AppSettings.Current.Overlay;
        var mon = Win32.MonitorFromWindow(Win32.GetForegroundWindow(), 2);
        var mi = new Win32.MONITORINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Win32.MONITORINFO>() };
        if (!Win32.GetMonitorInfo(mon, ref mi)) return;
        var src = PresentationSource.FromVisual(this);
        var scale = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        double left = mi.rcMonitor.Left * scale, top = mi.rcMonitor.Top * scale;
        double w = (mi.rcMonitor.Right - mi.rcMonitor.Left) * scale, h = (mi.rcMonitor.Bottom - mi.rcMonitor.Top) * scale;
        double aw = ActualWidth, ah = ActualHeight, m = o.Margin;
        var (x, y) = o.Position switch
        {
            OverlayPosition.TopLeft => (left + m, top + m),
            OverlayPosition.TopCenter => (left + (w - aw) / 2, top + m),
            OverlayPosition.TopRight => (left + w - aw - m, top + m),
            OverlayPosition.MiddleLeft => (left + m, top + (h - ah) / 2),
            OverlayPosition.Center => (left + (w - aw) / 2, top + (h - ah) / 2),
            OverlayPosition.MiddleRight => (left + w - aw - m, top + (h - ah) / 2),
            OverlayPosition.BottomLeft => (left + m, top + h - ah - m),
            OverlayPosition.BottomCenter => (left + (w - aw) / 2, top + h - ah - m),
            _ => (left + w - aw - m, top + h - ah - m),
        };
        if (Math.Abs(Left - x) > 0.5) Left = x;
        if (Math.Abs(Top - y) > 0.5) Top = y;
    }
}

/// <summary>Steuert Overlay-Fenster, Hotkey, FPS-Messung und Ping (ressourcenschonend, 1 Hz).</summary>
public sealed class OverlayService
{
    public static OverlayService Instance { get; } = new();
    private OverlayWindow? _win;
    private int _hotkeyId = -1;
    private double? _ping;
    private DateTime _lastPing;
    private bool _pinging;
    public bool IsVisible => _win?.IsVisible == true;
    public event Action? VisibilityChanged;

    public void Init()
    {
        RegisterHotkey();
        if (AppSettings.Current.Overlay.Enabled) Show();
    }

    public void RegisterHotkey()
    {
        HotkeyManager.Instance.Unregister(_hotkeyId);
        _hotkeyId = HotkeyManager.Instance.Register(AppSettings.Current.Overlay.Hotkey, Toggle);
    }

    public bool HotkeyOk => _hotkeyId >= 0;

    public void Toggle() { if (IsVisible) Hide(); else Show(); }

    public void Show()
    {
        if (_win == null)
        {
            _win = new OverlayWindow();
            LiveMonitor.Instance.Updated += OnUpdate;
        }
        LiveMonitor.Instance.Subscribe(this);
        if (AppSettings.Current.Overlay.ShowFps || AppSettings.Current.Overlay.ShowFrameTime) FpsMonitor.Instance.Subscribe(this);
        _win.Rebuild();
        _win.Show();
        AppSettings.Current.Overlay.Enabled = true; AppSettings.Save();
        VisibilityChanged?.Invoke();
    }

    public void Hide()
    {
        if (_win == null) return;
        _win.Hide();
        LiveMonitor.Instance.Unsubscribe(this);
        FpsMonitor.Instance.Unsubscribe(this);
        AppSettings.Current.Overlay.Enabled = false; AppSettings.Save();
        VisibilityChanged?.Invoke();
    }

    public void Refresh()
    {
        if (_win == null || !_win.IsVisible) return;
        _win.Rebuild();
        if (AppSettings.Current.Overlay.ShowFps || AppSettings.Current.Overlay.ShowFrameTime) FpsMonitor.Instance.Subscribe(this);
        else FpsMonitor.Instance.Unsubscribe(this);
    }

    private void OnUpdate(LiveSnapshot s)
    {
        var o = AppSettings.Current.Overlay;
        if (o.ShowPing && !_pinging && (DateTime.Now - _lastPing).TotalSeconds >= 2)
        {
            _pinging = true; _lastPing = DateTime.Now;
            Task.Run(async () =>
            {
                try
                {
                    using var p = new System.Net.NetworkInformation.Ping();
                    var r = await p.SendPingAsync(string.IsNullOrWhiteSpace(o.PingHost) ? "1.1.1.1" : o.PingHost, 1000);
                    _ping = r.Status == System.Net.NetworkInformation.IPStatus.Success ? r.RoundtripTime : null;
                }
                catch { _ping = null; }
                finally { _pinging = false; }
            });
        }
        _win?.Dispatcher.BeginInvoke(() => { if (_win.IsVisible) _win.Update(s, _ping); });
    }

    public void Shutdown()
    {
        HotkeyManager.Instance.Unregister(_hotkeyId);
        if (_win != null) { LiveMonitor.Instance.Updated -= OnUpdate; _win.Close(); _win = null; }
        LiveMonitor.Instance.Unsubscribe(this);
        FpsMonitor.Instance.Unsubscribe(this);
    }
}
