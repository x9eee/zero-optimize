# ============================================================
#  ZERO OPTIMIZE - Entwickler-Build-Waechter
#  Wartet auf build\trigger.txt und fuehrt nur fest definierte
#  Aktionen aus (Build, Start, Selbsttest). Der Inhalt der Datei
#  wird nie als Befehl ausgefuehrt, sondern nur als Schluesselwort
#  gelesen. Beenden: Fenster schliessen oder Schluesselwort "stop".
# ============================================================
$ErrorActionPreference = 'Continue'
$root    = Split-Path -Parent $PSScriptRoot
$build   = Join-Path $root 'build'
$trigger = Join-Path $build 'trigger.txt'
$status  = Join-Path $build 'watch-status.txt'
New-Item -ItemType Directory -Force -Path $build | Out-Null
$host.UI.RawUI.WindowTitle = 'ZERO OPTIMIZE - Build-Waechter'

function Set-Status($text) {
    "$text | $(Get-Date -Format o)" | Set-Content -Path $status -Encoding UTF8
    Write-Host "[$(Get-Date -Format HH:mm:ss)] $text"
}

function Stop-Zero {
    Get-Process -Name 'ZeroOptimize' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
}

Set-Status 'gestartet - erster Build (installiert ggf. .NET 10 SDK)'
& cmd.exe /c "`"$root\build.cmd`" dev"
Set-Status "bereit (erster Build beendet, Code $LASTEXITCODE)"

while ($true) {
    if (Test-Path $trigger) {
        $cmd = ((Get-Content -Path $trigger -Raw -ErrorAction SilentlyContinue) + '').Trim().ToLowerInvariant()
        Remove-Item -Path $trigger -Force -ErrorAction SilentlyContinue
        Set-Status "laeuft: $cmd"
        switch ($cmd) {
            'dev'         { Stop-Zero; & cmd.exe /c "`"$root\build.cmd`" dev"; Set-Status "fertig: dev (Code $LASTEXITCODE)" }
            'release'     { Stop-Zero; & cmd.exe /c "`"$root\build.cmd`""; Set-Status "fertig: release (Code $LASTEXITCODE)" }
            'run-dev'     { Stop-Zero; Start-Process -FilePath (Join-Path $build 'dev\ZeroOptimize.exe') -WorkingDirectory (Join-Path $build 'dev'); Set-Status 'fertig: run-dev' }
            'run-release' { Stop-Zero; Start-Process -FilePath (Join-Path $root 'release\ZeroOptimize.exe') -WorkingDirectory (Join-Path $root 'release'); Set-Status 'fertig: run-release' }
            'selftest'    {
                Stop-Zero
                $out = Join-Path $build 'selftest'
                if (Test-Path $out) { Remove-Item -Recurse -Force $out }
                $p = Start-Process -FilePath (Join-Path $build 'dev\ZeroOptimize.exe') -ArgumentList @('--selftest', "`"$out`"") -WorkingDirectory (Join-Path $build 'dev') -PassThru
                if (-not $p.WaitForExit(240000)) { $p | Stop-Process -Force; Set-Status 'fertig: selftest (Timeout)' } else { Set-Status "fertig: selftest (Code $($p.ExitCode))" }
            }
            'setup-test'  { Stop-Zero; New-Item -ItemType File -Force -Path (Join-Path $build 'installer-test.flag') | Out-Null; & cmd.exe /c "`"$root\build.cmd`""; Set-Status "fertig: setup-test (Code $LASTEXITCODE)" }
            'kill'        { Stop-Zero; Set-Status 'fertig: kill' }
            'stop'        { Set-Status 'beendet'; exit 0 }
            default       { Set-Status "unbekannt: $cmd" }
        }
    }
    Start-Sleep -Milliseconds 1500
}
