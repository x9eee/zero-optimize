# ============================================================
#  ZERO OPTIMIZE - Build-Skript
#  build.ps1            -> Release: release\ZeroOptimize.exe (Single-File, self-contained, win-x64)
#  build.ps1 dev        -> Debug:   build\dev\ZeroOptimize.exe
#  Release erstellt zusaetzlich das Setup release\ZeroOptimize-Setup-<Version>.exe (Inno Setup 6,
#  wird bei Bedarf per winget fuer den aktuellen Benutzer installiert). Existiert build\installer-test.flag,
#  wird das Setup danach automatisch in einem Testordner installiert, gestartet und wieder deinstalliert.
#  Installiert bei Bedarf das .NET 10 SDK per winget.
#  Alle Schritte werden in build\build.log protokolliert.
# ============================================================
param([string]$Mode = 'release')

$ErrorActionPreference = 'Continue'
$root     = Split-Path -Parent $PSScriptRoot
$buildDir = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
$log = Join-Path $buildDir 'build.log'
Set-Location $root

function L([string]$text) {
    Add-Content -Path $log -Value $text -Encoding UTF8
    Write-Host $text
}

"[$(Get-Date -Format s)] ZERO OPTIMIZE Build gestartet ($Mode)" | Set-Content -Path $log -Encoding UTF8
Write-Host "ZERO OPTIMIZE Build ($Mode)"

# Niedrige Prioritaet: Builds sollen ein laufendes Spiel nicht ausbremsen (Kindprozesse erben die Klasse)
try { (Get-Process -Id $PID).PriorityClass = 'BelowNormal' } catch { }

$env:DOTNET_CLI_TELEMETRY_OPTOUT       = '1'
$env:DOTNET_NOLOGO                     = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

function Find-Dotnet {
    $candidates = New-Object System.Collections.Generic.List[string]
    $candidates.Add((Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'))
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $candidates.Add($cmd.Source) }
    foreach ($c in $candidates) {
        if ($c -and (Test-Path $c)) {
            $sdks = (& $c --list-sdks 2>&1 | Out-String)
            if ($sdks -match '(?m)^10\.') { return $c }
        }
    }
    return $null
}

L 'Suche .NET 10 SDK ...'
$dotnet = Find-Dotnet
if (-not $dotnet) {
    L '.NET 10 SDK nicht gefunden - Installation ueber winget (Microsoft.DotNet.SDK.10) ...'
    Write-Host 'Bitte die Windows-Sicherheitsabfrage (UAC) bestaetigen.' -ForegroundColor Yellow
    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if (-not $winget) {
        L 'FEHLER: winget wurde nicht gefunden. Bitte das .NET 10 SDK manuell installieren: https://dotnet.microsoft.com/download/dotnet/10.0'
        L 'EXITCODE=98'
        exit 98
    }
    & $winget.Source install --id Microsoft.DotNet.SDK.10 -e --source winget --accept-source-agreements --accept-package-agreements --disable-interactivity 2>&1 |
        ForEach-Object { $s = "$_".Trim(); if ($s -and $s -notmatch '^[\s\-\\|/]+$' -and $s.IndexOf([char]0x2588) -lt 0 -and $s.IndexOf([char]0x2592) -lt 0) { L "  $s" } }
    L "winget beendet (Code $LASTEXITCODE)"
    $dotnet = Find-Dotnet
    if (-not $dotnet) {
        L 'FEHLER: .NET 10 SDK konnte nicht installiert werden.'
        L 'EXITCODE=99'
        exit 99
    }
}

L "dotnet: $dotnet"
& $dotnet --list-sdks 2>&1 | ForEach-Object { L "  SDK $_" }

$proj = Join-Path $root 'src\ZeroOptimize\ZeroOptimize.csproj'
if ($Mode -eq 'dev') {
    $dnArgs = @('build', $proj, '-c', 'Debug', '-r', 'win-x64', '-o', (Join-Path $buildDir 'dev'), '-nologo', '-v:q', '-clp:NoSummary;ErrorsOnly')
} else {
    $dnArgs = @('publish', $proj, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-o', (Join-Path $root 'release'), '-nologo', '-v:q', '-clp:NoSummary;ErrorsOnly')
}
L ("dotnet " + ($dnArgs -join ' '))
& $dotnet @dnArgs 2>&1 | ForEach-Object { L "$_" }
$rc = $LASTEXITCODE

# ------------------------------------------------------------------ Setup (nur Release)
$AppId = '{D352ABE5-0288-4670-8371-76B9AC87B1DB}'

function Find-Iscc {
    $c = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    )
    foreach ($rk in @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
                        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
                        'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1')) {
        $loc = (Get-ItemProperty -Path $rk -ErrorAction SilentlyContinue).InstallLocation
        if ($loc) { $c += (Join-Path $loc 'ISCC.exe') }
    }
    foreach ($x in $c) { if ($x -and (Test-Path $x)) { return $x } }
    return $null
}

function Build-Setup {
    L 'Erstelle Setup (Inno Setup 6) ...'
    $iscc = Find-Iscc
    if (-not $iscc) {
        L 'Inno Setup 6 nicht gefunden - Installation fuer den aktuellen Benutzer ueber winget (JRSoftware.InnoSetup) ...'
        $winget = Get-Command winget -ErrorAction SilentlyContinue
        if (-not $winget) { L 'FEHLER: winget fehlt - Inno Setup 6 bitte manuell installieren: https://jrsoftware.org/isdl.php'; return 97 }
        & $winget.Source install --id JRSoftware.InnoSetup -e --scope user --source winget --silent --accept-source-agreements --accept-package-agreements --disable-interactivity 2>&1 |
            ForEach-Object { $s = "$_".Trim(); if ($s -and $s -notmatch '^[\s\-\\|/]+$' -and $s.IndexOf([char]0x2588) -lt 0 -and $s.IndexOf([char]0x2592) -lt 0) { L "  $s" } }
        $iscc = Find-Iscc
        if (-not $iscc) { L 'FEHLER: Inno Setup 6 konnte nicht installiert werden.'; return 97 }
    }
    L "ISCC: $iscc"
    Get-ChildItem (Join-Path $root 'release') -Filter 'ZeroOptimize-Setup-*.exe' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    & $iscc '/Q' (Join-Path $root 'installer\ZeroOptimize.iss') 2>&1 | ForEach-Object { L "  $_" }
    $code = $LASTEXITCODE
    $setup = Get-ChildItem (Join-Path $root 'release') -Filter 'ZeroOptimize-Setup-*.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($code -ne 0 -or -not $setup) { L "FEHLER: Setup-Erstellung fehlgeschlagen (Code $code)"; return 96 }
    L ("Setup: {0} ({1:N1} MB)" -f $setup.FullName, ($setup.Length / 1MB))
    return 0
}

# Automatischer Installations-/Deinstallationstest in einem Testordner (nur wenn build\installer-test.flag existiert)
function Test-Setup {
    $res = New-Object System.Collections.Generic.List[string]
    function Add-Result([bool]$ok, [string]$text) { $res.Add(("[{0}] {1}" -f $(if ($ok) { 'OK' } else { 'FEHLER' }), $text)); L ("  Test: {0} {1}" -f $(if ($ok) { 'OK' } else { 'FEHLER' }), $text) }
    $out = Join-Path $buildDir 'installer-test.txt'
    $setup = Get-ChildItem (Join-Path $root 'release') -Filter 'ZeroOptimize-Setup-*.exe' | Select-Object -First 1
    $keyU = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\${AppId}_is1"
    $keyM = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\${AppId}_is1"
    # Reste eines abgebrochenen frueheren Tests (Installation im Testordner) zuerst entfernen
    $prev = Get-ItemProperty -Path $keyU -ErrorAction SilentlyContinue
    if ($prev -and "$($prev.InstallLocation)" -like '*ZeroSetupTest*') {
        $old = Join-Path $prev.InstallLocation 'unins000.exe'
        if (Test-Path $old) { Start-Process -FilePath $old -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') -Wait | Out-Null }
        $t = 0; while ((Test-Path $keyU) -and $t -lt 60) { Start-Sleep -Seconds 1; $t++ }
        L '  Reste eines frueheren Tests entfernt'
    }
    if ((Test-Path $keyU) -or (Test-Path $keyM)) {
        "UEBERSPRUNGEN: ZERO OPTIMIZE ist auf diesem PC bereits per Setup installiert - der Test wuerde diese Installation veraendern." | Set-Content $out -Encoding UTF8
        L '  Test uebersprungen (bereits installiert)'; return
    }
    $dir = Join-Path $env:TEMP 'ZeroSetupTest'
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue }
    $desk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ZERO OPTIMIZE.lnk'
    $start = Join-Path ([Environment]::GetFolderPath('Programs')) 'ZERO OPTIMIZE.lnk'
    $dataDir = Join-Path $env:LOCALAPPDATA 'ZeroOptimize'
    $dataBefore = Test-Path $dataDir

    $logI = Join-Path $buildDir 'installer-install.log'
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $setup.FullName -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', "/DIR=`"$dir`"", '/TASKS="desktopicon"', "/LOG=`"$logI`"") -Wait -PassThru
    Add-Result ($p.ExitCode -eq 0) ("Stille Installation (Code {0}, {1:N1} s)" -f $p.ExitCode, $sw.Elapsed.TotalSeconds)
    $exe = Join-Path $dir 'ZeroOptimize.exe'
    Add-Result (Test-Path $exe) "Programmdatei installiert: $exe"
    if (Test-Path $exe) { Add-Result ((Get-Item $exe).Length -eq (Get-Item (Join-Path $root 'release\ZeroOptimize.exe')).Length) 'Programmdatei identisch mit dem Release-Build' }
    $u = Get-ItemProperty -Path $keyU -ErrorAction SilentlyContinue
    Add-Result ($null -ne $u) ("Eintrag in 'Apps & Features' (Version {0}, Herausgeber {1})" -f $u.DisplayVersion, $u.Publisher)
    Add-Result (Test-Path $start) 'Startmenue-Verknuepfung'
    Add-Result (Test-Path $desk) 'Desktop-Verknuepfung'

    # Start aus dem Installationsordner pruefen (Single-File-Entpacken, keine fehlenden Abhaengigkeiten)
    if (Test-Path $exe) {
        Get-Process -Name 'ZeroOptimize' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        # Minimiert (Tray) starten, damit kein Fenster vor ein laufendes Spiel springt
        $app = Start-Process -FilePath $exe -ArgumentList '--minimized' -WorkingDirectory $dir -PassThru
        Start-Sleep -Seconds 10
        $alive = -not $app.HasExited
        $mb = 0
        if ($alive) { $app.Refresh(); $mb = [math]::Round($app.WorkingSet64 / 1MB) }
        Add-Result $alive ("Installiertes Programm startet und laeuft ({0} MB Arbeitsspeicher)" -f $mb)
        Get-Process -Name 'ZeroOptimize' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1
    }

    # Deinstallation (das Deinstallationsprogramm kopiert sich in TEMP - daher auf das Ergebnis warten)
    $unins = Join-Path $dir 'unins000.exe'
    Add-Result (Test-Path $unins) 'Deinstallationsprogramm vorhanden'
    if (Test-Path $unins) {
        $logU = Join-Path $buildDir 'installer-uninstall.log'
        Start-Process -FilePath $unins -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$logU`"") -Wait | Out-Null
        $t = 0
        while (((Test-Path $exe) -or (Test-Path $keyU)) -and $t -lt 60) { Start-Sleep -Seconds 1; $t++ }
        Add-Result (-not (Test-Path $exe)) 'Programmdatei entfernt'
        Add-Result (-not (Test-Path $keyU)) "Eintrag in 'Apps & Features' entfernt"
        Add-Result (-not (Test-Path $start)) 'Startmenue-Verknuepfung entfernt'
        Add-Result (-not (Test-Path $desk)) 'Desktop-Verknuepfung entfernt'
        Add-Result ((-not (Test-Path $dir)) -or ((Get-ChildItem $dir -Force -ErrorAction SilentlyContinue | Measure-Object).Count -eq 0)) 'Installationsordner leer/entfernt'
        if ($dataBefore) { Add-Result (Test-Path $dataDir) 'Persoenliche Daten und Tweak-Sicherungen bleiben erhalten' }
        $runVal = (Get-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).ZeroOptimize
        Add-Result ($null -eq $runVal -or $runVal -notlike "*$dir*") 'Kein verwaister Autostart-Eintrag'
    }
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue }
    $fails = @($res | Where-Object { $_.StartsWith('[FEHLER]') }).Count
    (@("ZERO OPTIMIZE Setup-Test $(Get-Date -Format s) - Setup: $($setup.Name) - Fehler: $fails") + $res) | Set-Content $out -Encoding UTF8
}

if ($Mode -ne 'dev' -and $rc -eq 0) {
    $sc = Build-Setup
    if ($sc -ne 0) { $rc = $sc }
    elseif (Test-Path (Join-Path $buildDir 'installer-test.flag')) {
        Remove-Item (Join-Path $buildDir 'installer-test.flag') -Force -ErrorAction SilentlyContinue
        L 'Setup-Test (Installation -> Start -> Deinstallation) ...'
        try { Test-Setup } catch { L "FEHLER im Setup-Test: $_" }
    }
}

L "[$(Get-Date -Format s)] fertig"
L "EXITCODE=$rc"
exit $rc
