using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace ZeroOptimize.Auth;

public enum UserRole { User, Admin }

public sealed class Session
{
    public UserRole Role { get; init; }
    public string DisplayName { get; set; } = "";
    public string? LicenseKey { get; init; }
    public LicenseInfo? License { get; init; }
    public ECDsa? SigningKey { get; init; }
    public bool IsAdmin => Role == UserRole.Admin;
    public string AccountType => IsAdmin ? Loc.T("Auth.Role.Admin") : Loc.F("Auth.Role.License", License?.EditionName ?? "Standard");

    /// <summary>Hochrisiko-Tweaks sind Administratoren vorbehalten (optional fuer Lizenznutzer freigebbar).</summary>
    public bool CanApplyHighRisk => IsAdmin || AppSettings.Current.AllowHighRiskForUsers;
}

/// <summary>Gespeicherte Admin-Konfiguration: nur Hash + verschluesselter Signaturschluessel, niemals der Klartext-Key.</summary>
public sealed class AdminConfig
{
    public int Version { get; set; } = 1;
    public int KdfIterations { get; set; } = 600_000;
    public string HashSalt { get; set; } = "";
    public string Hash { get; set; } = "";
    public string EncSalt { get; set; } = "";
    public string Nonce { get; set; } = "";
    public string Cipher { get; set; } = "";
    public string Tag { get; set; } = "";
    public string PublicKey { get; set; } = "";
}

public sealed record IssuedLicense(string Licensee, DateTime Issued, DateTime? Expires, string KeyPreview);

public static class AuthService
{
    private static string LocalAdminFile => Path.Combine(AppPaths.State, "admin.json");
    private static string LockFile => Path.Combine(AppPaths.State, "auth-lock.json");
    private static string RememberFile => Path.Combine(AppPaths.State, "license.dat");
    private static string IssuedFile => Path.Combine(AppPaths.State, "issued-licenses.json");
    private static string SessionFile => Path.Combine(AppPaths.State, "session.dat");
    private static readonly byte[] SessionEntropy = Encoding.UTF8.GetBytes("ZeroOptimize.Session.v2");
    /// <summary>Wie lange eine gespeicherte Admin-Sitzung gueltig bleibt.</summary>
    private const int AdminSessionDays = 30;

    public static Session? Current { get; private set; }
    /// <summary>Selbsttest: gespeicherte Anmeldedaten des Nutzers niemals veraendern.</summary>
    internal static bool SelfTestMode { get; set; }
    public static event Action? SessionChanged;

    private sealed class LockState { public int Failures { get; set; } public DateTime LockedUntil { get; set; } }

    /// <summary>Lokale Admin-Konfiguration (nach Key-Aenderung) hat Vorrang vor dem eingebetteten Seed.</summary>
    public static AdminConfig? LoadAdminConfig()
    {
        try
        {
            if (File.Exists(LocalAdminFile))
                return JsonSerializer.Deserialize<AdminConfig>(File.ReadAllText(LocalAdminFile), JsonStore.Options);
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ZeroOptimize.admin-seed.json");
            if (s != null) return JsonSerializer.Deserialize<AdminConfig>(s, JsonStore.Options);
        }
        catch (Exception ex) { Log.Error("Admin-Konfiguration unlesbar", ex); }
        return null;
    }

    public static bool AdminConfigured => LoadAdminConfig() != null;

    private static ECDsa? PublicKey()
    {
        var cfg = LoadAdminConfig();
        if (cfg == null) return null;
        var ec = ECDsa.Create();
        ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(cfg.PublicKey), out _);
        return ec;
    }

    public static TimeSpan LockRemaining()
    {
        var st = JsonStore.Load(LockFile, () => new LockState());
        var r = st.LockedUntil - DateTime.UtcNow;
        return r > TimeSpan.Zero ? r : TimeSpan.Zero;
    }

    private static void RegisterFailure()
    {
        var st = JsonStore.Load(LockFile, () => new LockState());
        st.Failures++;
        if (st.Failures >= 5) { st.LockedUntil = DateTime.UtcNow.AddSeconds(30 * Math.Pow(2, Math.Min(5, st.Failures - 5))); }
        JsonStore.Save(LockFile, st);
    }

    private static void ResetFailures() { try { File.Delete(LockFile); } catch { } }

    private static byte[] Kdf(string secret, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(secret), salt, iterations, HashAlgorithmName.SHA256, 32);

    // ---------------- Admin ----------------

    public static (bool ok, string error) LoginAdmin(string adminKey)
    {
        if (LockRemaining() > TimeSpan.Zero) return (false, "Auth.Err.Locked");
        var cfg = LoadAdminConfig();
        if (cfg == null) return (false, "Auth.Err.NoAdmin");
        var hash = Kdf(adminKey, Convert.FromBase64String(cfg.HashSalt), cfg.KdfIterations);
        if (!CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(cfg.Hash)))
        {
            RegisterFailure();
            Log.Warn("Admin-Login fehlgeschlagen.");
            return (false, "Auth.Err.AdminKey");
        }
        ECDsa? signer = null;
        try
        {
            var key = Kdf(adminKey, Convert.FromBase64String(cfg.EncSalt), cfg.KdfIterations);
            var cipher = Convert.FromBase64String(cfg.Cipher);
            var plain = new byte[cipher.Length];
            using (var gcm = new AesGcm(key, 16))
                gcm.Decrypt(Convert.FromBase64String(cfg.Nonce), cipher, Convert.FromBase64String(cfg.Tag), plain);
            signer = ECDsa.Create();
            signer.ImportPkcs8PrivateKey(plain, out _);
            CryptographicOperations.ZeroMemory(plain);
        }
        catch (Exception ex) { Log.Error("Signaturschluessel konnte nicht entsperrt werden", ex); }
        ResetFailures();
        Current = new Session { Role = UserRole.Admin, DisplayName = AppSettings.Current.AdminDisplayName, SigningKey = signer };
        Log.Info("Admin angemeldet.");
        SessionChanged?.Invoke();
        return (true, "");
    }

    /// <summary>Erstkonfiguration (nur wenn kein Seed eingebettet ist) oder Aenderung des Admin-Keys.</summary>
    public static void SetAdminKey(string newKey, ECDsa? existingSigner)
    {
        if (newKey.Length < 10) throw new ArgumentException("Auth.Err.KeyTooShort");
        var signer = existingSigner ?? ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var cfg = new AdminConfig();
        var hashSalt = RandomNumberGenerator.GetBytes(16);
        var encSalt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var pkcs8 = signer.ExportPkcs8PrivateKey();
        var cipher = new byte[pkcs8.Length];
        var tag = new byte[16];
        using (var gcm = new AesGcm(Kdf(newKey, encSalt, cfg.KdfIterations), 16))
            gcm.Encrypt(nonce, pkcs8, cipher, tag);
        CryptographicOperations.ZeroMemory(pkcs8);
        cfg.HashSalt = Convert.ToBase64String(hashSalt);
        cfg.Hash = Convert.ToBase64String(Kdf(newKey, hashSalt, cfg.KdfIterations));
        cfg.EncSalt = Convert.ToBase64String(encSalt);
        cfg.Nonce = Convert.ToBase64String(nonce);
        cfg.Cipher = Convert.ToBase64String(cipher);
        cfg.Tag = Convert.ToBase64String(tag);
        cfg.PublicKey = Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo());
        JsonStore.Save(LocalAdminFile, cfg);
        Log.Info("Admin-Key wurde gesetzt/geaendert.");
    }

    // ---------------- Lizenz ----------------

    public static (bool ok, string error) LoginLicense(string key, bool remember)
    {
        if (LockRemaining() > TimeSpan.Zero) return (false, "Auth.Err.Locked");
        using var pub = PublicKey();
        if (pub == null) return (false, "Auth.Err.NoAdmin");
        if (!LicenseCodec.TryVerify(key, pub, out var info, out var err))
        {
            if (err != "Auth.Err.Expired") RegisterFailure();
            return (false, err);
        }
        ResetFailures();
        Current = new Session { Role = UserRole.User, DisplayName = info!.Licensee, LicenseKey = key.Trim(), License = info };
        if (!SelfTestMode)
        {
            AppSettings.Current.RememberLicense = remember;
            AppSettings.Save();
            if (remember) SaveRemembered(key.Trim()); else ForgetRemembered();
        }
        Log.Info($"Lizenz-Login: {info.Licensee} ({info.EditionName}).");
        SessionChanged?.Invoke();
        return (true, "");
    }

    public static string? LoadRemembered()
    {
        try
        {
            if (!File.Exists(RememberFile)) return null;
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(RememberFile), null, DataProtectionScope.CurrentUser));
        }
        catch { return null; }
    }

    private static void SaveRemembered(string key)
    {
        try { File.WriteAllBytes(RememberFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser)); }
        catch (Exception ex) { Log.Warn("Lizenz konnte nicht gemerkt werden: " + ex.Message); }
    }

    public static void ForgetRemembered() { try { File.Delete(RememberFile); } catch { } }

    public static string IssueLicense(string licensee, DateTime? expires, int edition = 1)
    {
        if (Current?.IsAdmin != true || Current.SigningKey == null) throw new UnauthorizedAccessException("Auth.Err.NotAdmin");
        var key = LicenseCodec.Create(Current.SigningKey, licensee, expires, edition);
        var list = JsonStore.Load(IssuedFile, () => new List<IssuedLicense>());
        list.Insert(0, new IssuedLicense(licensee, DateTime.Now, expires, key[..Math.Min(17, key.Length)] + "…"));
        JsonStore.Save(IssuedFile, list);
        Log.Info($"Lizenz ausgestellt fuer {licensee}.");
        return key;
    }

    public static List<IssuedLicense> IssuedLicenses() => JsonStore.Load(IssuedFile, () => new List<IssuedLicense>());

    /// <summary>Wiederherstellung einer Sitzung nach UAC-Neustart.</summary>
    public static bool RestoreHandoff((string Role, string Name, string? License, string Page) h)
    {
        if (h.Role == "Admin")
        {
            // Admin-Sitzungen werden ohne Signaturschluessel uebergeben (der Key wird nie gespeichert).
            Current = new Session { Role = UserRole.Admin, DisplayName = h.Name };
            SessionChanged?.Invoke();
            return true;
        }
        if (h.License != null)
        {
            using var pub = PublicKey();
            if (pub != null && LicenseCodec.TryVerify(h.License, pub, out var info, out _))
            {
                Current = new Session { Role = UserRole.User, DisplayName = info!.Licensee, LicenseKey = h.License, License = info };
                SessionChanged?.Invoke();
                return true;
            }
        }
        return false;
    }

#if DEBUG
    /// <summary>Nur Debug-Selbsttest: Admin-Sitzung ohne Key (existiert im Release-Build nicht).</summary>
    internal static void SelfTestLogin()
    {
        Current = new Session { Role = UserRole.Admin, DisplayName = "Selbsttest" };
        SessionChanged?.Invoke();
    }
#endif

    // ---------------- Angemeldet bleiben ----------------
    // Gespeichert wird nur eine per Windows-DPAPI (aktueller Benutzer) verschluesselte Sitzungsinfo – niemals der Admin-Key.
    // Admin-Sitzungen werden ungueltig, sobald der Admin-Key geaendert wird (Fingerabdruck) oder nach 30 Tagen.
    private sealed class SavedSession
    {
        public string Role { get; set; } = "";
        public string Name { get; set; } = "";
        public string? License { get; set; }
        public string AdminFp { get; set; } = "";
        public DateTime Created { get; set; }
    }

    private static string AdminFingerprint()
    {
        var cfg = LoadAdminConfig();
        return cfg == null ? "" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cfg.Hash + "|" + cfg.PublicKey)))[..24];
    }

    public static bool HasSavedSession => File.Exists(SessionFile);

    public static void KeepSignedIn(bool keep)
    {
        AppSettings.Current.KeepSignedIn = keep;
        AppSettings.Save();
        if (!keep || Current == null) { ForgetSession(); return; }
        try
        {
            var s = new SavedSession
            {
                Role = Current.IsAdmin ? "Admin" : "User", Name = Current.DisplayName, License = Current.LicenseKey,
                AdminFp = Current.IsAdmin ? AdminFingerprint() : "", Created = DateTime.UtcNow,
            };
            File.WriteAllBytes(SessionFile, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(s), SessionEntropy, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) { Log.Error("Sitzung konnte nicht gespeichert werden", ex); }
    }

    /// <summary>Stellt eine gespeicherte Sitzung wieder her (Lizenz wird erneut kryptografisch geprueft).</summary>
    public static bool TryRestoreSession()
    {
        if (!AppSettings.Current.KeepSignedIn || !File.Exists(SessionFile)) return false;
        try
        {
            var s = JsonSerializer.Deserialize<SavedSession>(ProtectedData.Unprotect(File.ReadAllBytes(SessionFile), SessionEntropy, DataProtectionScope.CurrentUser));
            if (s == null) { ForgetSession(); return false; }
            if (s.Role == "Admin")
            {
                var fp = AdminFingerprint();
                if (fp == "" || s.AdminFp != fp || (DateTime.UtcNow - s.Created).TotalDays > AdminSessionDays) { ForgetSession(); return false; }
                Current = new Session { Role = UserRole.Admin, DisplayName = AppSettings.Current.AdminDisplayName };
                Log.Info("Admin-Sitzung wiederhergestellt (ohne Signaturschluessel).");
            }
            else
            {
                using var pub = PublicKey();
                if (pub == null || s.License == null || !LicenseCodec.TryVerify(s.License, pub, out var info, out _)) { ForgetSession(); return false; }
                Current = new Session { Role = UserRole.User, DisplayName = info!.Licensee, LicenseKey = s.License, License = info };
                Log.Info($"Lizenz-Sitzung wiederhergestellt: {info.Licensee}.");
            }
            SessionChanged?.Invoke();
            return true;
        }
        catch (Exception ex) { Log.Warn("Gespeicherte Sitzung ungueltig: " + ex.Message); ForgetSession(); return false; }
    }

    public static void ForgetSession() { try { File.Delete(SessionFile); } catch { } }

    public static void Logout()
    {
        if (!SelfTestMode) ForgetSession(); // Abmelden beendet auch "Angemeldet bleiben"
        Current?.SigningKey?.Dispose();
        Current = null;
        Log.Info("Abgemeldet.");
        SessionChanged?.Invoke();
    }

    public static string AvatarPath(Session s) =>
        Path.Combine(AppPaths.Profiles, s.IsAdmin ? "avatar-admin.png"
            : $"avatar-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.DisplayName)))[..12].ToLowerInvariant()}.png");

    /// <summary>Sensible Admin-Aktionen verlangen den aktuellen Admin-Key erneut (Re-Authentifizierung).</summary>
    public static bool VerifyAdminKey(string adminKey)
    {
        var cfg = LoadAdminConfig();
        if (cfg == null || LockRemaining() > TimeSpan.Zero) return false;
        var ok = CryptographicOperations.FixedTimeEquals(Kdf(adminKey, Convert.FromBase64String(cfg.HashSalt), cfg.KdfIterations), Convert.FromBase64String(cfg.Hash));
        if (!ok) RegisterFailure(); else ResetFailures();
        return ok;
    }

    /// <summary>Entsperrt den Signaturschluessel (z. B. nach UAC-Neustart) fuer die Lizenz-Ausstellung.</summary>
    public static bool UnlockSigning(string adminKey)
    {
        var r = LoginAdmin(adminKey);
        return r.ok && Current?.SigningKey != null;
    }
}
