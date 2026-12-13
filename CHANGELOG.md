# Changelog

Alle nennenswerten Änderungen an ZERO OPTIMIZE. Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionierung nach [SemVer](https://semver.org/lang/de/).

## [2.1.2] – 2026-12-14

### Verbessert
- Nach einem Update meldet ZERO beim nächsten Start „Update erfolgreich – Version X ist installiert“.

## [2.1.1] – 2026-12-14

### Behoben / Verbessert
- **Updates funktionieren jetzt richtig:** Standard-Repository `x9eee/zero-optimize`; „Auf Updates prüfen“ unterscheidet aktuell / Update verfügbar / noch kein Release / Fehler. Ein Update wird nach Bestätigung heruntergeladen, auf Größe und SHA-256 geprüft, still installiert und ZERO danach automatisch neu gestartet. Einstellungen, Lizenz und Sicherungen bleiben erhalten.
- Neuer Menüpunkt **Speicher** (Speicher-Analyse).

## [2.1.0] – 2026-12-12

### Hinzugefügt
- **Speicher-Analyse** (neuer Menüpunkt „Speicher“): Belegung aller Laufwerke, größte Platzfresser (Caches, Update-Dateien, Papierkorb, Spiele, Downloads, Ruhezustands-/Auslagerungsdatei) mit Hinweis, was gefahrlos bereinigt werden kann, sowie eine Ordner-Analyse mit Drill-down und den größten Dateien. Nur lesend – es wird nichts gelöscht.
- **Background Optimizer** (neuer Menüpunkt „Hintergrund“): Live-Prozessmonitor (CPU, RAM, Datenträger-Durchsatz, Kategorie, Einschätzung) mit Sortierung und Filter; Prozesse werden pro App gruppiert und sicher eingestuft (System, Sicherheit, Anti-Cheat, Treiber/Hardware, Spiel, Launcher, Chat, Browser, Updater, Cloud-Sync …). System-, Sicherheits-, Treiber- und Anti-Cheat-Prozesse sind nie beendbar.
- **„Hintergrundprozesse optimieren“:** Analyse → konkrete Optionen mit Erklärung (Prozesse, Autostarts, optionale Dienste, Hintergrund-Einstellungen) → Bestätigung → Ausführung → gemessenes Vorher/Nachher. Dauerhafte Änderungen laufen über die Tweak-Engine (Sicherung, Protokoll, Rückgängig); „Änderungen wiederherstellen“ setzt alles zurück und startet geschlossene Apps auf Wunsch neu.
- **Gaming Mode 2.0:** automatische Spielerkennung (nur Prozessnamen, kein Zugriff auf Spielprozesse), Aktivierung für bereits laufende Spiele, vorübergehend niedrigere Priorität für unnötige Hintergrundprozesse, exakte Wiederherstellung nach Spielende (PID + Startzeit geprüft). Anti-Cheat, Treiber, Sicherheit, Voice-Chat und Aufnahme bleiben unangetastet.
- **Themes:** Christmas, Midnight, Bloodmoon; saisonale Kartendekoration (Schnee und Eiszapfen, Kürbisse/Spinnennetze/Fledermäuse, Lichterketten und Stechpalme, Sterne, Tropfen, Cyberpunk-Klammern, Neon-Glühen) ausschließlich auf Rahmen und Innenabständen; Mond- und Sternenhimmel im Hintergrund.
- **Spiel-Cover** für Fortnite, VALORANT und GTA (vollständig sichtbar mit unscharfem Hintergrund, „Nächstes Cover“).
- **Neue Tweaks:** Werbe-ID, maßgeschneiderte Erfahrungen, Feedback-Anfragen, Eingabe-Personalisierung, Aktivitätsverlauf, TRIM-Prüfung für SSDs (nur angeboten, wenn TRIM abgeschaltet ist).
- **Tweak-Profile:** Export der angewendeten Tweaks, Import mit Vorschau (anwendbar / bereits aktiv / nicht verfügbar / Konflikt / gesperrt).
- **Installer:** `ZeroOptimize-Setup-<Version>.exe` (Inno Setup) mit wählbarem Pfad, Desktop-Verknüpfung, Update-Installation und sauberer Deinstallation; automatischer Installations-/Deinstallationstest im Build.

### Geändert
- Prozessmonitor misst zusätzlich den Datenträger-Durchsatz je Prozess.
- Hintergrund-Partikel nutzen zwischengespeicherte Pinsel (weniger Speicher-Churn).
- Seitenleiste kompakter (7 Menüpunkte).

## [2.0.0] – 2026-12-12

### Hinzugefügt
- **Benchmark 2.0:** Frame-Pacing-Test mit hochauflösendem Wartetimer (240 Hz, Median und p99), Hintergrund-CPU-Last ohne die Eigenlast von ZERO, Prozesszählung, Aufwärmlauf + drei Messläufe mit Median, gemessene Streuung als Messtoleranz, Ruhephase vor der Messung, statischer Benchmark-Modus (alle eigenen Animationen pausiert), Hinweis auf ausstehende Neustarts und veraltete Vorher-Messungen.
- **Neue Tweaks:** CPU-Mindestleistung 100 % (Netz), Core Parking aus (Netz), Power Throttling aus, Widgets/News aus, Edge-Vorstart & Hintergrundmodus aus, Websuche im Startmenü aus, Schnellstart aus, Diagnosedaten minimal, Vordergrund-Priorität (Win32PrioritySeparation).
- **Neue Spielprofile:** Minecraft Java (VSync, FPS-Limit, Objektschatten, Biom-Übergänge, Sichtweite) und Counter-Strike 2 (VSync, NVIDIA Reflex) – nur vorhandene Schlüssel werden geändert (versionssicher).
- **Angemeldet bleiben** für Lizenz *und* Admin (DPAPI-verschlüsselte Sitzung, nie der Admin-Key; Admin-Sitzung verfällt nach 30 Tagen oder bei Key-Änderung).
- **Kachelbilder:** Artwork installierter Spiele aus dem lokalen Launcher-Cache, eigene Bilder pro Kachel („Bild ändern“).
- Neuigkeiten-Dialog nach dem Update.

### Geändert
- Dashboard-Benchmark zeigt die spielrelevantesten Werte (Frame-Pacing, CPU Multi-Thread, GPU-FPS, Hintergrundlast) und „≈ gleich“ innerhalb der Messtoleranz.
- Lastwerte werden absolut (Prozentpunkte) statt relativ bewertet.
- Selbsttest verändert keine gespeicherten Anmeldedaten oder Design-Einstellungen mehr.

## [1.0.0] – 2026-12-11

### Hinzugefügt
- Native WPF-App (.NET 10, win-x64, eine EXE) mit eigenem ZERO-OPTIMIZE-Branding, Logo-Farbe und App-Icon.
- Login per signiertem Lizenzschlüssel (ECDSA P-256, offline) oder Admin-Key (PBKDF2-Hash, nie im Klartext gespeichert); Sperre nach Fehlversuchen; „Angemeldet bleiben“ via DPAPI; Rechtetrennung Admin/Lizenz.
- **INFO:** Live-Monitoring (CPU, GPU inkl. NVML, RAM, Laufwerke, Netzwerk), Systeminformationen, Prozessliste mit GPU-Anteil, Tweak-Statistik, Vorher/Nachher-Benchmark (CPU, RAM, Direct3D-11-GPU, Datenträger, Systemreaktion, Netzwerk) mit Bedingungsprüfung, intelligente PC-Analyse mit Gesundheitswert und Empfehlungen.
- **TWEAK:** 8 Kategorien (WASD, NETWORK, WINDOWS, FPS, FORTNITE, VALORANT, GTA, OTHER GAME) mit Diagnose-Prüfungen und systemabhängigen Tweaks; Bewertung nach Potenzial, Kompatibilität, Risiko, Umkehrbarkeit und Status.
- **ENTFERNEN:** Wiederherstellung einzeln/je Kategorie/komplett, Drift-Erkennung, Sicherungsordner, Änderungsprotokoll.
- **EXTRAS:** Overlay (9 Positionen, 5 Stile, Hotkey, ETW-FPS-Messung), Controller-Analyse mit Polling-Messung, ZERO GAME MODE mit automatischer Wiederherstellung.
- **SPIELE:** Erkennung von Steam, Epic, Riot, GOG, Ubisoft, Xbox, Minecraft, Roblox; manuelles Hinzufügen; Anforderungen, Problemanalyse, Gaming-Boost.
- **SETTINGS:** 7 Themes inkl. Custom, Logo-Farben, Hintergrundmodi, Autostart, Tray, DE/EN, Wiederherstellungspunkt-Richtlinie, Benchmark-Optionen, optionale Update-Prüfung, Profilbild, Lizenzverwaltung.
- Debug-Selbsttest (`--selftest`) mit Screenshots aller Seiten.
- **Gaming-Design:** neues Z-Emblem und kursives ZERO-OPTIMIZE-Logo (Exo 2, Chrom-Verlauf, Glanz-Animation), animierter Neon-Blitz-Hintergrund, Karten mit Tiefe und leuchtenden Neon-Ecken, überarbeitete Navigation mit Glow-Auswahl, Status-Banner, neues INFO-Dashboard (Ring-Anzeigen, Intelligente Analyse, Prozesse, Tweak-Ring, Quick Tools, Benchmark, Spiele), Theme-Vorschaubilder, einheitliches Designsystem für Buttons, Eingaben, Schalter und Kacheln; automatische Schriftfarbe auf hellen Akzenten.
- **Design-Ausbau nach Vorlage:** eigene Illustrationen für alle Tweak-Kategorien, Themes und Hintergründe (keine Marken-Logos), 3D-Navigationssymbole, Tweak-Kacheln mit echten Kennzeichnungen („x empfohlen“, „Optimiert“), Bild-Zoom beim Überfahren, echte Programmsymbole in der Prozessliste, Vorher/Nachher-Diagramm im Dashboard.
- **Tweak-Suche** über alle Kategorien und **„Empfohlene anwenden“** für alle offenen Empfehlungen (mit Sicherheitsabfrage); Spielauswahl direkt auf der OTHER-GAME-Kachel.
- **Performance-Profile** (Balanced, Performance, Ultra, Custom): wenden nur geprüfte, kompatible Tweaks gesammelt an – vollständig unter ENTFERNEN umkehrbar.
- Einstellungen neu gegliedert: Theme-Vorschaubilder, Logo-Farbkreise, Hintergrund-Vorschauen, Allgemein mit Symbolen, Erweitert (Debug-Log, Datenordner, Systemwiederherstellung, Diagnose), Über-Karte, „Design zurücksetzen“.
- Dokumentation: README, BUILD, TWEAKS, ARCHITECTURE, SECURITY, CONTRIBUTING; GitHub-Actions-Release-Workflow.
