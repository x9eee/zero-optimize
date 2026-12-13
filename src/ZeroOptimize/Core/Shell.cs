using System.Diagnostics;

namespace ZeroOptimize.Core;

public sealed record ShellResult(int ExitCode, string Output, string Error, bool TimedOut)
{
    public bool Ok => ExitCode == 0 && !TimedOut;
}

/// <summary>Startet ausschliesslich Windows-eigene Werkzeuge (reg, netsh, powershell, powercfg) unsichtbar und mit Zeitlimit.</summary>
public static class Shell
{
    public static string System32 => Environment.GetFolderPath(Environment.SpecialFolder.System);

    public static ShellResult Run(string exe, string args, int timeoutMs = 20000)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi)!;
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(true); } catch { }
                return new ShellResult(-1, "", "Timeout", true);
            }
            return new ShellResult(p.ExitCode, outTask.Result, errTask.Result, false);
        }
        catch (Exception ex)
        {
            Log.Warn($"Shell-Aufruf fehlgeschlagen: {exe} {args} -> {ex.Message}");
            return new ShellResult(-1, "", ex.Message, false);
        }
    }

    public static Task<ShellResult> RunAsync(string exe, string args, int timeoutMs = 20000) => Task.Run(() => Run(exe, args, timeoutMs));

    /// <summary>PowerShell-Befehl ausfuehren (UTF-8-Ausgabe, keine Profile).</summary>
    public static ShellResult PowerShell(string script, int timeoutMs = 30000)
    {
        var wrapped = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue'; " + script;
        var b64 = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
        return Run(Path.Combine(System32, @"WindowsPowerShell\v1.0\powershell.exe"),
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {b64}", timeoutMs);
    }

    public static ShellResult Netsh(string args, int timeoutMs = 20000) => Run(Path.Combine(System32, "netsh.exe"), args, timeoutMs);
    public static ShellResult Reg(string args, int timeoutMs = 20000) => Run(Path.Combine(System32, "reg.exe"), args, timeoutMs);

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn("Konnte nicht oeffnen: " + url + " " + ex.Message); }
    }

    public static void OpenFolder(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn("Ordner konnte nicht geoeffnet werden: " + ex.Message); }
    }

    public static string Quote(string s) => "\"" + s.Replace("\"", "\\\"") + "\"";
    public static string PsQuote(string s) => "'" + s.Replace("'", "''") + "'";
}
