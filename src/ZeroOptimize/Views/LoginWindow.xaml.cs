using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ZeroOptimize.Auth;

namespace ZeroOptimize.Views;

public partial class LoginWindow : Window
{
    private bool _setupMode;
    private bool _loggedIn;

    public LoginWindow()
    {
        InitializeComponent();
        VersionText.Text = $"v{UpdateChecker.Current.ToString(3)} · Open Source (MIT) · {(Elevation.IsElevated ? Loc.T("Common.Elevated") : Loc.T("Common.Standard"))}";
        LangBox.SelectedIndex = Loc.Instance.Language == "en" ? 1 : 0;
        RememberBox.IsChecked = AppSettings.Current.KeepSignedIn || AppSettings.Current.RememberLicense;
        if (AppSettings.Current.RememberLicense && AuthService.LoadRemembered() is { } k) LicenseBox.Text = k;
        _setupMode = !AuthService.AdminConfigured;
        if (_setupMode)
        {
            TabAdmin.IsChecked = true;
            SetupPanel.Visibility = Visibility.Visible;
            AdminLabel.Text = Loc.T("Login.AdminKeyNew");
        }
        Loaded += (_, _) => (TabAdmin.IsChecked == true ? (UIElement)AdminBox : LicenseBox).Focus();
        Closed += (_, _) => { if (!_loggedIn && Application.Current.MainWindow == this) App.ExitApp(); };
    }

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (LicensePanel == null) return;
        var admin = TabAdmin.IsChecked == true;
        LicensePanel.Visibility = admin ? Visibility.Collapsed : Visibility.Visible;
        AdminPanel.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        LoginText.Text = admin && _setupMode ? Loc.T("Login.SetupButton") : Loc.T("Login.Button");
        ErrorBox.Visibility = Visibility.Collapsed;
    }

    private void Input_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Login_Click(sender, e); }

    private void Paste_Click(object sender, RoutedEventArgs e)
    {
        try { if (Clipboard.ContainsText()) LicenseBox.Text = Clipboard.GetText().Trim(); } catch { }
    }

    private void Lang_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LangBox.SelectedItem is ComboBoxItem { Tag: string lang } && lang != Loc.Instance.Language)
        {
            Loc.Instance.SetLanguage(lang);
            AppSettings.Current.Language = lang; AppSettings.Save();
            Tab_Checked(this, e);
        }
    }

    private void ShowError(string key)
    {
        var text = key == "Auth.Err.Locked" ? Loc.F("Auth.Err.LockedFor", (int)Math.Ceiling(AuthService.LockRemaining().TotalSeconds)) : Loc.T(key);
        ErrorText.Text = text;
        ErrorBox.Visibility = Visibility.Visible;
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        if (Busy.Visibility == Visibility.Visible) return;
        ErrorBox.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible; LoginButton.IsEnabled = false;
        try
        {
            (bool ok, string error) r;
            if (TabAdmin.IsChecked == true)
            {
                var key = AdminBox.Password;
                if (_setupMode)
                {
                    if (key.Length < 10) { ShowError("Auth.Err.KeyTooShort"); return; }
                    if (key != AdminBox2.Password) { ShowError("Auth.Err.KeyMismatch"); return; }
                    await Task.Run(() => AuthService.SetAdminKey(key, null));
                }
                r = await Task.Run(() => AuthService.LoginAdmin(key));
            }
            else
            {
                var lic = LicenseBox.Text;
                var remember = RememberBox.IsChecked == true;
                r = await Task.Run(() => AuthService.LoginLicense(lic, remember));
            }
            if (!r.ok) { ShowError(r.error); return; }
            AuthService.KeepSignedIn(RememberBox.IsChecked == true);
            _loggedIn = true;
            App.OpenMain();
            Close();
        }
        catch (Exception ex) { Log.Error("Login-Fehler", ex); ErrorText.Text = ex.Message; ErrorBox.Visibility = Visibility.Visible; }
        finally { Busy.Visibility = Visibility.Collapsed; LoginButton.IsEnabled = true; }
    }

    private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
