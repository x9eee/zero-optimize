# Architektur

```
src/ZeroOptimize/
├── App.xaml(.cs)          Start, Einzelinstanz, Fehlerbehandlung, Login → Hauptfenster
├── Core/                  Pfade, Log, JSON-Speicher, Einstellungen, Rechteerhöhung, Shell, Win32-P/Invoke
├── Auth/                  LicenseCodec (ECDSA-Lizenzen), AuthService (Admin/Lizenz, Sperre, DPAPI)
├── Localization/          Loc (DE/EN, Laufzeitwechsel), Strings (alle Texte)
├── Monitoring/            HardwareInfo (WMI/Registry), LiveMonitor (1 Hz), GpuMonitor (NVML + Leistungsindikatoren),
│                          ProcessMonitor, FpsMonitor (ETW: DXGI/D3D9/DxgKrnl Present-Events)
├── Analysis/              SystemContext (Momentaufnahme für Regeln), AnalysisEngine (Befunde, Score, Empfehlungen)
├── Tweaks/
│   ├── Model.cs           TweakDefinition, Compat, Recommendation, Records, Ergebnisse
│   ├── Actions/           Symmetrische Aktionen: Registry, SPI, Dienste, Energie, DNS, INI, XML, Anzeige, Autostart
│   ├── Catalog/           Tweak- und Prüfungs-Kataloge je Kategorie
│   ├── SafetyGuard.cs     Deny-Listen + Wiederherstellungspunkte
│   └── TweakEngine.cs     Journal, Anwenden mit Rollback, Drift-Erkennung, Zurücksetzen, Protokoll
├── Network/               NetworkAnalyzer (Latenz, Jitter, Verlust, DNS-Messung, MTU)
├── Benchmark/             BenchmarkRunner (CPU/RAM/Disk/Reaktion/Netz), GpuBench (Direct3D 11 Compute + Render)
├── Games/                 KnownGames, GameScanner (Launcher), GameConfigs (Fortnite/GTA/Valorant lesen), GameModeService
├── Input/                 XInput, HID, Raw-Input-Messung der Polling-Rate
├── Overlay/               OverlayView/Window (klick-durchlässig, topmost), HotkeyManager
├── UI/                    Themes (7 Paletten), Styles/Templates, eigene Controls (Logo, Icons, Gauges, Sparklines,
│                          animierter Hintergrund, Kachel-Grafiken), Dialoge, Tray, Benachrichtigungen
└── Views/                 LoginWindow, MainWindow, Pages (Info, Tweak, Remove, Extras, Games, Settings)
```

## Ablauf einer Optimierung

1. `SystemContext.BuildAsync` sammelt Hardware, Windows-Build, Treiber, Laufwerke, Adapter, Monitore, Spiele.
2. `TweakCatalog.Build(ctx)` erzeugt nur Tweaks, die für das System sinnvoll sind (z. B. Adapter-Optionen nur, wenn der Treiber sie anbietet).
3. `TweakEngine.ComputeStatus` liest den Ist-Zustand jeder Aktion → *Nicht angewendet*, *Bereits optimal*, *Angewendet*, *Extern verändert*, *Nicht anwendbar*.
4. **Anwenden:** Rechte-, Kompatibilitäts-, Konflikt- und SafetyGuard-Prüfung → optional Wiederherstellungspunkt → Originalwerte ins Journal (atomar auf Platte) → `reg export`-Sicherung → Aktionen schreiben → Verifikation → Eintrag in `tweaks.json` und `changelog.jsonl`. Bei Fehler: Rollback in umgekehrter Reihenfolge.
5. **Zurücksetzen:** Für jede Aktion wird geprüft, ob der aktuelle Wert noch dem von ZERO geschriebenen entspricht. Wenn nicht, wird der Nutzer gewarnt (Original trotzdem herstellen / nur aus Liste entfernen / abbrechen).
6. Absturzsicherheit: Ein beim Start gefundenes `pending-journal.json` wird ausgewertet und unvollständige Tweaks werden zurückgesetzt.

## Datenablage

`%LOCALAPPDATA%\ZeroOptimize\` (bzw. `.\ZeroData` im portablen Modus)

| Pfad | Inhalt |
|---|---|
| `settings.json` | Einstellungen |
| `state\tweaks.json` | Angewendete Tweaks inkl. Originalwerten |
| `state\changelog.jsonl` | Vollständiges Änderungsprotokoll |
| `state\admin.json` | Admin-Konfiguration nach Key-Änderung (Hash + verschlüsselter Schlüssel) |
| `state\license.dat` | Gemerkter Lizenzschlüssel (DPAPI) |
| `state\benchmarks.json`, `last-analysis.json`, `games.json`, `gamemode-session.json` | Messungen, Analyse, Spiele, Game-Mode-Wiederherstellung |
| `backups\` | Registry- und Dateisicherungen je Tweak |
| `logs\zero-JJJJMMTT.log` | Protokoll (14 Tage) |

## Leistung

- Live-Monitoring läuft nur, solange eine Seite/Overlay es abonniert; 1 Hz, Verlauf 60 Werte.
- WMI-/Registry-Abfragen laufen im Hintergrund; das UI bleibt reaktionsfähig.
- Hintergrundanimationen max. 30 FPS und pausieren bei minimiertem Fenster.
- Release-Build: ReadyToRun für schnellen Start, eine komprimierte EXE.
