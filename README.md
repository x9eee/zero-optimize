<p align="center">
  <img src="assets/branding/zero-logo.png" alt="ZERO OPTIMIZE" width="420">
</p>

<p align="center">
  <b>Open-Source-Optimierung für Windows 10 & 11 – transparent, messbar und jederzeit umkehrbar.</b><br>
  <i>Open-source optimization for Windows 10 & 11 – transparent, measurable and always reversible.</i>
</p>

---

## Was ist ZERO OPTIMIZE?

ZERO OPTIMIZE ist eine native Windows-Desktop-App (C# / .NET 10 / WPF, 64 Bit), die deinen PC analysiert,
für **genau dein System** passende Optimierungen vorschlägt und jede Änderung **vor dem Anwenden dokumentiert
und sichert**. Alles lässt sich einzeln anwenden und einzeln wieder zurücksetzen.

Grundsätze:

- **Keine Fake-Werte.** Was nicht gemessen werden kann, wird als „nicht verfügbar“ bzw. „nicht messbar“ angezeigt.
- **Keine Versprechen.** Tweaks werden unterschieden in *per Benchmark messbar*, *erwartete Verbesserung* und *nicht messbare Veränderung*.
- **Keine gefährlichen Eingriffe.** Defender, Firewall, Windows Update, Sicherheitsdienste, Treiber, BIOS/Firmware und Anti-Cheat-Systeme werden nie angefasst. Ein eingebauter `SafetyGuard` blockiert solche Ziele technisch.
- **Offline.** Login, Lizenzprüfung und alle Funktionen arbeiten ohne Internet. Einzige optionale Online-Funktion: Update-Prüfung gegen GitHub-Releases (standardmäßig aus) sowie Ping/DNS-Messungen, die du selbst startest.

## Funktionen

| Bereich | Inhalt |
|---|---|
| **INFO** | Live-Werte für CPU (Auslastung, Takt, Temperatur*), GPU (Auslastung, Temperatur, VRAM – NVIDIA via NVML, andere via Windows-Leistungsindikatoren), RAM, Datenträger, Netzwerk (Up/Down); vollständige Systeminfos (Mainboard, BIOS, Treiber, Monitore); Prozessliste mit CPU/RAM/GPU je Prozess; Tweak-Statistik; **Benchmark** mit *VORHER MESSEN* / *NACHHER MESSEN* (CPU, RAM, eigener Direct3D-11-GPU-Test, Datenträger, Systemreaktion, Netzwerk) inkl. Prüfung gleicher Testbedingungen; **Intelligente PC-Analyse** mit Bericht und Empfehlungen. |
| **TWEAK** | Kachel-Bibliothek: WASD · NETWORK · WINDOWS · FPS · FORTNITE · VALORANT · GTA · OTHER GAME. Jede Kachel mit Analyse, Prüfungen und Tweaks inkl. Risiko, Potenzial, Kompatibilität, Umkehrbarkeit und Status. |
| **HINTERGRUND** | **Background Optimizer:** Live-Prozessmonitor (CPU, RAM, Datenträger, Kategorie, Einschätzung „Notwendig / In Benutzung / Optional / Nicht benötigt“), manuelles Beenden nur unkritischer Benutzerprozesse; **„Hintergrundprozesse optimieren“** mit Analyse, erklärten Optionen, Bestätigung, Ausführung und gemessenem Vorher/Nachher; **Gaming Mode** mit automatischer Spielerkennung und exakter Wiederherstellung; „Änderungen wiederherstellen“. |
| **ENTFERNEN** | Alle aktiven Änderungen je Kategorie mit Änderungsdatum, Originalwert, aktuellem Wert und Status. Wiederherstellen einzeln, je Kategorie oder komplett. **Drift-Erkennung**: Wurde ein Wert inzwischen extern verändert, warnt ZERO, statt blind zurückzuschreiben. Vollständiges Änderungsprotokoll. |
| **EXTRAS** | Ingame-**Overlay** (FPS, Frametime, CPU/GPU-Last und -Temperatur, RAM, VRAM, Ping, Uhrzeit; 9 Positionen; Stile CLEAN/GLASS/BOX/MINIMAL/NEON; Schrift, Transparenz, Farben, Abstände, Hotkey). **Controller-Analyse** (XInput/HID/Maus, Verbindung, Akku, gemessene Polling-Rate und Jitter). **ZERO GAME MODE** (Spiel starten, temporär Höchstleistung, Priorität, Benachrichtigungen pausieren, freigegebene Apps schließen – danach automatische Wiederherstellung inkl. Absturzschutz). |
| **SPIELE** | Automatische Erkennung (Steam, Epic, Riot, GOG, Ubisoft, Xbox/Microsoft Store, Minecraft, Roblox) + manuelles Hinzufügen; Cover, Installationsort, Hardwareanforderungen vs. dein System, mögliche Performance-Probleme, Gaming-Boost pro Spiel. |
| **SETTINGS** | Themes (DEFAULT DARK, WINTER, CHRISTMAS, HALLOWEEN, BLOODMOON, MIDNIGHT, CYBERPUNK, NEON PURPLE, NEON BLUE, CUSTOM – mit saisonalen Details, die nie Inhalte verdecken), Tweak-Profile exportieren/importieren (mit Konflikt-Vorschau), Logo-Farbe, Hintergrund (animiert/statisch/Partikel/aus), Autostart, Tray, Sprache (DE/EN), Benachrichtigungen, Wiederherstellungspunkte, Benchmark, Updates, Profil, Admin-Bereich (Lizenzen ausstellen, Admin-Key ändern). |

\* Ohne Kernel-Treiber stellt Windows für die CPU nur ACPI-Thermalzonen bereit. ZERO kennzeichnet die Quelle offen.

## Sicherheit der Änderungen

1. Automatische Sicherung vor jeder Änderung (Journal + `reg export` + Datei-Backups)
2. Windows-Wiederherstellungspunkt vor größeren Änderungen (einstellbar)
3. Originalwerte sämtlicher Einstellungen werden gespeichert
4. Prüfung der Windows-Version
5. Prüfung der Hardwarekompatibilität
6. Prüfung vorhandener Treiber (Netzwerk-Treiberoptionen nur, wenn der Treiber sie anbietet)
7. Erkennung bereits angewendeter / bereits optimaler Einstellungen
8. Konflikterkennung zwischen Tweaks
9. Fehlerbehandlung mit automatischem Rollback halb angewendeter Tweaks
10. Vollständiges Änderungsprotokoll

Details: [docs/TWEAKS.md](docs/TWEAKS.md) · [SECURITY.md](SECURITY.md)

## Download & Start

1. **Setup:** `ZeroOptimize-Setup-<Version>.exe` ausführen – Installationsordner wählen, optional Desktop-Verknüpfung. Keine weiteren Voraussetzungen (.NET ist enthalten). Updates: neue Setup-Version einfach drüberinstallieren. Deinstallation über *Apps & Features*; persönliche Daten und Tweak-Sicherungen bleiben auf Wunsch erhalten.
   *Alternativ:* `ZeroOptimize.exe` direkt starten (eigenständig, keine Installation).
   Hinweis: Das Setup ist nicht code-signiert – Windows SmartScreen zeigt beim ersten Start „Unbekannter Herausgeber“ (*Weitere Informationen → Trotzdem ausführen*).
2. Starten. Für System-Tweaks (Dienste, HKLM, Netzwerk) und FPS-Messung fragt ZERO bei Bedarf nach Administratorrechten – nicht vorher.
3. Mit Lizenzschlüssel oder als Administrator anmelden.

**Portabler Modus:** Eine leere Datei `zero.portable` neben die EXE legen – dann speichert ZERO alles in `.\ZeroData` statt in `%LOCALAPPDATA%\ZeroOptimize`.

## Selbst bauen

```bat
build.cmd          :: Release: release\ZeroOptimize.exe + release\ZeroOptimize-Setup-<Version>.exe
build.cmd dev      :: Debug-Build: build\dev\ZeroOptimize.exe
```

`build.cmd` installiert das .NET 10 SDK und (für das Setup) Inno Setup 6 bei Bedarf per `winget`. Liegt `build\installer-test.flag` vor, wird das Setup nach dem Bauen automatisch still installiert, gestartet und wieder deinstalliert (Ergebnis: `build\installer-test.txt`). Vollständige Anleitung: [docs/BUILD.md](docs/BUILD.md)

## Login & Lizenzen

- **Admin-Zugang:** Der Admin-Key steht **nicht** im Quellcode. Gespeichert wird nur ein PBKDF2-SHA256-Hash (600.000 Runden) und ein mit dem Key AES-GCM-verschlüsselter Signaturschlüssel. Ohne eingebettete Konfiguration startet ZERO mit einer Erstkonfiguration, in der du deinen eigenen Admin-Key festlegst.
- **Lizenzschlüssel:** ECDSA-P-256-signiert (Format `ZERO-XXXXX-…`), offline prüfbar. Nur der Admin kann mit dem entsperrten Signaturschlüssel neue Lizenzen ausstellen.
- **Rechte:** Lizenznutzer können alle Tweaks mit niedrigem/mittlerem Risiko nutzen; Hochrisiko-Tweaks, Lizenzverwaltung und Admin-Einstellungen sind dem Admin vorbehalten (optional freigebbar).

Siehe [SECURITY.md](SECURITY.md).

## Bewusst NICHT enthalten

Pauschale TCP-„Ping-Hacks“ (`TcpAckFrequency`, `TCPNoDelay` …), Defender-/Firewall-/Update-Deaktivierung, Abschalten von Spectre/Meltdown-Schutz, `bcdedit`-Timer-Tricks, Löschen von Treibern, Registry-Dateien ohne Prüfung, Änderungen an Anti-Cheat (Vanguard, EAC, BattlEye), Firmware-/BIOS-Änderungen, erzwungene Controller-Polling-Raten über unsignierte Treiber. Begründungen in [docs/TWEAKS.md](docs/TWEAKS.md#bewusst-ausgeschlossen).

## Mitmachen

Beiträge sind willkommen – bitte zuerst [CONTRIBUTING.md](CONTRIBUTING.md) lesen. Jeder neue Tweak muss symmetrisch (lesen → sichern → schreiben → zurücksetzen), dokumentiert und begründet sein.

## Lizenz

[MIT](LICENSE). Schriften: Inter, Space Grotesk, JetBrains Mono – SIL Open Font License (siehe `src/ZeroOptimize/Assets/Fonts`).

---

### English summary

ZERO OPTIMIZE is a native, open-source Windows 10/11 optimizer (C#/.NET 10/WPF). It analyzes your hardware and configuration,
recommends only tweaks that fit your system, backs up every original value before changing it, detects external changes before
reverting, never touches security features or anti-cheat, works fully offline, and shows only real, measured values. Build with
`build.cmd` (installs the .NET 10 SDK via winget if needed). Licensed under MIT.
