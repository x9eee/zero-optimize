using System.Windows;
using WinForms = System.Windows.Forms;

namespace ZeroOptimize.UI;

/// <summary>Infobereich-Symbol (Tray) mit Schnellaktionen.</summary>
public sealed class TrayService : IDisposable
{
    public static TrayService Instance { get; } = new();
    private WinForms.NotifyIcon? _icon;
    public event Action? OpenRequested;
    public event Action? ExitRequested;

    public void Init()
    {
        if (_icon != null) return;
        System.Drawing.Icon? ico = null;
        try
        {
            var s = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/zero.ico"))?.Stream;
            if (s != null) ico = new System.Drawing.Icon(s, new System.Drawing.Size(16, 16));
        }
        catch { }
        _icon = new WinForms.NotifyIcon { Icon = ico ?? System.Drawing.SystemIcons.Application, Text = "ZERO OPTIMIZE", Visible = true };
        _icon.DoubleClick += (_, _) => OpenRequested?.Invoke();
        BuildMenu();
        Loc.Instance.LanguageChanged += BuildMenu;
        Notifier.Tray += Balloon;
    }

    private void BuildMenu()
    {
        if (_icon == null) return;
        var m = new WinForms.ContextMenuStrip();
        m.Items.Add(Loc.T("Tray.Open"), null, (_, _) => OpenRequested?.Invoke());
        m.Items.Add(Loc.T("Tray.Overlay"), null, (_, _) => Application.Current.Dispatcher.Invoke(() => Overlay.OverlayService.Instance.Toggle()));
        m.Items.Add(new WinForms.ToolStripSeparator());
        m.Items.Add(Loc.T("Tray.Exit"), null, (_, _) => ExitRequested?.Invoke());
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = m;
        old?.Dispose();
    }

    private void Balloon(string text, ToastKind kind)
    {
        try
        {
            _icon?.ShowBalloonTip(3500, "ZERO OPTIMIZE", text, kind switch
            {
                ToastKind.Error => WinForms.ToolTipIcon.Error, ToastKind.Warning => WinForms.ToolTipIcon.Warning, _ => WinForms.ToolTipIcon.Info,
            });
        }
        catch { }
    }

    public void Dispose()
    {
        Notifier.Tray -= Balloon;
        if (_icon != null) { _icon.Visible = false; _icon.Dispose(); _icon = null; }
    }
}
