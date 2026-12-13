# Build-Anleitung

## Voraussetzungen

- Windows 10 (64 Bit) oder Windows 11
- .NET 10 SDK – `build.cmd` installiert es bei Bedarf automatisch per `winget install Microsoft.DotNet.SDK.10`
- Internetzugang beim ersten Build (NuGet-Pakete)

## Schnellstart

```bat
git clone https://github.com/<besitzer>/ZeroOptimize.git
cd ZeroOptimize
build.cmd
```

Ergebnis: `release\ZeroOptimize.exe` – eine einzelne, eigenständige 64-Bit-EXE (self-contained, ReadyToRun, komprimiert). Sie läuft ohne installiertes .NET.

| Befehl | Ergebnis |
|---|---|
| `build.cmd` | Release-Build nach `release\` |
| `build.cmd dev` | Debug-Build nach `build\dev\` (enthält den Selbsttest) |
| `dotnet build src\ZeroOptimize -c Debug -r win-x64` | Manueller Build |
| `dotnet publish src\ZeroOptimize -c Release -r win-x64 --self-contained true -o release` | Manueller Release |

Build-Ausgaben und Fehler stehen in `build\build.log`.

## Admin-Zugang einbetten (optional)

Ohne Konfiguration startet ZERO beim ersten Admin-Login mit einer **Erstkonfiguration**: Du legst einen Admin-Key (≥ 10 Zeichen) fest, ZERO erzeugt einen neuen Signaturschlüssel und speichert beides gesichert in `%LOCALAPPDATA%\ZeroOptimize\state\admin.json`.

Wenn deine verteilte EXE bereits einen Admin-Zugang und **deinen** öffentlichen Lizenzschlüssel enthalten soll:

1. Einmal einen Debug- oder Release-Build starten und den Admin-Key festlegen.
2. `%LOCALAPPDATA%\ZeroOptimize\state\admin.json` nach `src\ZeroOptimize\Config\admin-seed.json` kopieren.
3. Neu bauen. Die Datei wird als Ressource eingebettet.

`admin-seed.json` enthält nur Hash, Salt und den verschlüsselten Signaturschlüssel – nie den Key selbst. Sie ist trotzdem in `.gitignore` eingetragen, damit Forks nicht deine Lizenz-Identität übernehmen. Für GitHub Actions kann der Inhalt als Repository-Secret `ADMIN_SEED_JSON` hinterlegt werden (siehe `github/workflows/release.yml`).

## Selbsttest (Debug)

```bat
build\dev\ZeroOptimize.exe --selftest build\selftest
```

Prüft Lizenzsignatur und Manipulationserkennung, liest alle Systeminformationen, berechnet den Status aller Tweaks (ohne Änderung), führt alle Diagnose-Prüfungen aus, testet Anwenden/Drift-Erkennung/Zurücksetzen an einem eigenen Test-Registry-Schlüssel und einer Test-INI, rendert jede Seite als PNG und schreibt `report.txt`.

## Entwickler-Build-Wächter

`dev-watch.cmd` startet `tools\dev-watch.ps1`. Er wartet auf `build\trigger.txt` und führt nur fest definierte Schlüsselwörter aus (`dev`, `release`, `run-dev`, `run-release`, `selftest`, `kill`, `stop`). Der Dateiinhalt wird nie als Befehl ausgeführt. Praktisch für automatisierte Build-Schleifen; für normale Builds nicht nötig.

## Release auf GitHub

Den Ordner `github` vor dem ersten Push in `.github` umbenennen. Danach startet ein Tag `v*` (z. B. `v1.0.0`) `.github/workflows/release.yml`: Build auf `windows-latest`, SHA-256-Prüfsumme, Upload von `ZeroOptimize.exe` als Release-Asset.

## Portabler Modus

Leere Datei `zero.portable` neben die EXE legen → Daten in `.\ZeroData` statt `%LOCALAPPDATA%\ZeroOptimize`.
