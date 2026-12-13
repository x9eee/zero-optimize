using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;

namespace ZeroOptimize.Core;

/// <summary>Rechteverwaltung: ZERO laeuft mit Standardrechten und fordert Administratorrechte nur bei Bedarf an.</summary>
public static class Elevation
{
    public static bool IsElevated { get; } = Check();

    private static bool Check()
    {
        try { using var id = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    private sealed record Handoff(string Role, string Name, string? License, DateTime Expires, string Page);

    private static string HandoffFile => Path.Combine(AppPaths.State, "elevation-handoff.bin");

    /// <summary>Startet ZERO mit Administratorrechten neu. Die aktuelle Sitzung wird DPAPI-geschuetzt (60 s gueltig) uebergeben.</summary>
    public static bool RestartElevated(string role, string name, string? license, string page)
    {
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new Handoff(role, name, license, DateTime.UtcNow.AddSeconds(60), page));
            File.WriteAllBytes(HandoffFile, ProtectedData.Protect(payload, null, DataProtectionScope.CurrentUser));
            var psi = new ProcessStartInfo(AppPaths.ExePath, "--elevated") { UseShellExecute = true, Verb = "runas", WorkingDirectory = AppPaths.ExeDir };
            Process.Start(psi);
            Log.Info("Neustart mit Administratorrechten angefordert.");
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Log.Warn("UAC-Abfrage wurde abgelehnt.");
            try { File.Delete(HandoffFile); } catch { }
            return false;
        }
        catch (Exception ex)
        {
            Log.Error("Neustart mit Adminrechten fehlgeschlagen", ex);
            return false;
        }
    }

    public static (string Role, string Name, string? License, string Page)? ConsumeHandoff()
    {
        try
        {
            if (!File.Exists(HandoffFile)) return null;
            var bytes = File.ReadAllBytes(HandoffFile);
            File.Delete(HandoffFile);
            var h = JsonSerializer.Deserialize<Handoff>(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
            if (h == null || h.Expires < DateTime.UtcNow) return null;
            return (h.Role, h.Name, h.License, h.Page);
        }
        catch (Exception ex) { Log.Warn("Sitzungsuebergabe ungueltig: " + ex.Message); return null; }
    }
}
