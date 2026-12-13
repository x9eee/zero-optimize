using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using ZeroOptimize.UI.Controls;
using ZIcon = ZeroOptimize.UI.Controls.Icon;

namespace ZeroOptimize.UI;

public sealed class DialogResultEx
{
    public int Button { get; init; } = -1;
    public bool Checked { get; init; }
    public string Text { get; init; } = "";
    public bool Ok => Button == 0;
}

/// <summary>Einheitlicher, gebrandeter Dialog (Sicherheitsabfragen, Eingaben, Hinweise).</summary>
public sealed class ZeroDialog : Window
{
    private int _result = -1;
    private CheckBox? _check;
    private TextBox? _text;
    private PasswordBox? _pwd;

    private ZeroDialog(string title, string message, IEnumerable<string>? details, string[] buttons, string? checkText, bool checkDefault,
                       string? inputPlaceholder, bool password, Geometry icon, string accentKey, bool danger)
    {
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent;
        SizeToContent = SizeToContent.Height; Width = 520; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(FontFamilyProperty, "Font.Sans");
        SetResourceReference(ForegroundProperty, "Brush.Text");
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
        if (owner != null && owner != this && owner.IsVisible) Owner = owner; else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var card = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Padding = new Thickness(26, 22, 26, 22), Margin = new Thickness(18) };
        card.SetResourceReference(Border.BackgroundProperty, "Brush.Card");
        card.SetResourceReference(Border.BorderBrushProperty, "Brush.BorderStrong");
        card.SetResourceReference(EffectProperty, "Effect.Shadow");
        var root = new StackPanel();
        card.Child = root;

        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var iconBox = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 12, 0) };
        iconBox.SetResourceReference(Border.BackgroundProperty, accentKey + "Soft");
        var ic = new ZIcon { Data = icon, Width = 18, Height = 18, StrokeThickness = 2 };
        ic.SetResourceReference(ZIcon.ForegroundProperty, accentKey);
        iconBox.Child = ic;
        head.Children.Add(iconBox);
        var t = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 400 };
        t.SetResourceReference(StyleProperty, "Text.H2");
        head.Children.Add(t);
        root.Children.Add(head);

        var msg = new TextBlock { Text = message, Margin = new Thickness(0, 0, 0, 10) };
        msg.SetResourceReference(StyleProperty, "Text.Body");
        root.Children.Add(msg);

        var detailList = details?.Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
        if (detailList is { Count: > 0 })
        {
            var box = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 12), BorderThickness = new Thickness(1) };
            box.SetResourceReference(Border.BackgroundProperty, "Brush.Panel");
            box.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
            var sp = new StackPanel();
            foreach (var d in detailList.Take(14))
            {
                var tb = new TextBlock { Text = "•  " + d, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2), FontSize = 12.5 };
                tb.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text2");
                sp.Children.Add(tb);
            }
            if (detailList.Count > 14) sp.Children.Add(new TextBlock { Text = $"… +{detailList.Count - 14}", Opacity = 0.7 });
            box.Child = new ScrollViewer { Content = sp, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            root.Children.Add(box);
        }

        if (inputPlaceholder != null)
        {
            if (password)
            {
                _pwd = new PasswordBox { Margin = new Thickness(0, 0, 0, 12) };
                root.Children.Add(new TextBlock { Text = inputPlaceholder, Margin = new Thickness(0, 0, 0, 6), FontSize = 12, Opacity = 0.8 });
                root.Children.Add(_pwd);
                Loaded += (_, _) => _pwd.Focus();
            }
            else
            {
                _text = new TextBox { Tag = inputPlaceholder, Margin = new Thickness(0, 0, 0, 12) };
                root.Children.Add(_text);
                Loaded += (_, _) => _text.Focus();
            }
        }
        if (checkText != null)
        {
            _check = new CheckBox { Content = checkText, IsChecked = checkDefault, Margin = new Thickness(0, 2, 0, 14) };
            _check.SetResourceReference(StyleProperty, "Check");
            root.Children.Add(_check);
        }

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            var idx = i;
            var b = new Button { Content = buttons[i], Margin = new Thickness(10, 0, 0, 0), MinWidth = 110, IsDefault = i == 0, IsCancel = i == buttons.Length - 1 && buttons.Length > 1 };
            b.SetResourceReference(StyleProperty, i == 0 ? (danger ? "Btn.Danger" : "Btn.Primary") : "Btn.Secondary");
            b.Click += (_, _) => { _result = idx; Close(); };
            btns.Children.Add(b);
        }
        root.Children.Add(btns);
        Content = card;
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
        Opacity = 0;
        Loaded += (_, _) => BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { _result = -1; Close(); } };
    }

    private DialogResultEx Run()
    {
        ShowDialog();
        return new DialogResultEx { Button = _result, Checked = _check?.IsChecked == true, Text = _pwd?.Password ?? _text?.Text ?? "" };
    }

    public static DialogResultEx Confirm(string title, string message, IEnumerable<string>? details = null, string? ok = null, string? cancel = null,
                                         string? checkText = null, bool checkDefault = false, bool danger = false)
        => new ZeroDialog(title, message, details, new[] { ok ?? Loc.T("Common.Confirm"), cancel ?? Loc.T("Common.Cancel") }, checkText, checkDefault, null, false,
                          danger ? Icons.Warning : Icons.Shield, danger ? "Brush.Danger" : "Brush.Accent", danger).Run();

    public static int Choice(string title, string message, IEnumerable<string>? details, params string[] buttons)
        => new ZeroDialog(title, message, details, buttons, null, false, null, false, Icons.Warning, "Brush.Warning", false).Run().Button;

    public static void Info(string title, string message, IEnumerable<string>? details = null)
        => new ZeroDialog(title, message, details, new[] { Loc.T("Common.Ok") }, null, false, null, false, Icons.InfoCircle, "Brush.Accent", false).Run();

    public static void Error(string title, string message)
        => new ZeroDialog(title, message, null, new[] { Loc.T("Common.Ok") }, null, false, null, false, Icons.X, "Brush.Danger", false).Run();

    public static string? Prompt(string title, string message, string placeholder, bool password = false)
    {
        var r = new ZeroDialog(title, message, null, new[] { Loc.T("Common.Ok"), Loc.T("Common.Cancel") }, null, false, placeholder, password, Icons.Key, "Brush.Accent", false).Run();
        return r.Ok ? r.Text : null;
    }
}
