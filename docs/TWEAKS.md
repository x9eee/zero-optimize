# Tweak-Dokumentation

Jeder Tweak in ZERO OPTIMIZE ist eine Liste symmetrischer Aktionen. Vor dem Schreiben wird der Originalwert im Journal
(`state\pending-journal.json` → `state\tweaks.json`) gespeichert und – bei Registry-Zielen – zusätzlich per `reg export`
im Sicherungsordner (`backups\<Datum>_<Tweak>`) abgelegt. Schlägt eine Aktion fehl, werden alle bereits ausgeführten
Aktionen desselben Tweaks sofort zurückgesetzt.

**Legende**

- **Risiko:** Niedrig / Mittel / Hoch – Hochrisiko-Tweaks sind nur für den Admin (oder nach Freigabe) verfügbar.
- **Evidenz:** *Messbar* (Benchmark/FPS zeigt den Effekt), *Erwartet* (technisch begründet, aber stark systemabhängig), *Nicht messbar* (Komfort, Eingabegefühl, Hintergrundlast).
- **Empfehlung:** wird zur Laufzeit von ZERO INTELLIGENCE aus Hardware, Windows-Build, Laptop/Desktop, Treibern und aktuellem Wert berechnet. Bereits optimale Werte werden als *Bereits optimal* angezeigt und nicht erneut geschrieben.

## WASD (Eingabe)

| ID | Änderung | Risiko | Evidenz |
|---|---|---|---|
| `wasd.mouse.accel` | „Zeigerbeschleunigung verbessern“ aus (`SPI_SETMOUSE` + `HKCU\Control Panel\Mouse` MouseSpeed/Threshold1/2 = 0) | Niedrig | Nicht messbar |
| `wasd.mouse.speed` | Zeigergeschwindigkeit 10 (= 6/11, Faktor 1:1) | Niedrig | Nicht messbar |
| `wasd.kb.delay` | Tastatur-Wiederholverzögerung 0 (kürzeste) | Niedrig | Nicht messbar |
| `wasd.kb.rate` | Wiederholrate 31 (maximal) | Niedrig | Nicht messbar |
| `wasd.access.sticky` / `.filter` / `.toggle` | Tastenkürzel für Einrastfunktion (5× Shift), Anschlagverzögerung, Statusanzeige deaktivieren – die Funktionen selbst bleiben in den Bedienungshilfen verfügbar | Niedrig | Nicht messbar |
| `wasd.usb.suspend` | Energieplan: Selektives USB-Energiesparen (Netzbetrieb) aus | Niedrig | Nicht messbar |
| `wasd.gamebar.nexus` | Xbox-Controller-Taste öffnet keine Game Bar (`HKCU\Software\Microsoft\GameBar\UseNexusForGameBarEnabled=0`) | Niedrig | Nicht messbar |

## NETWORK

ZERO zeigt pro Adapter nur die Treiberoptionen an, die der Treiber tatsächlich meldet (`HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e972…}\<Index>`). Nach Änderungen muss der Adapter neu gestartet werden (Button in der App).

| ID | Änderung | Risiko | Evidenz |
|---|---|---|---|
| `net.tcp.autotuning` | TCP-Empfangsfenster-Autotuning auf `normal` zurück (nur angeboten, wenn es von einem anderen Tool verstellt wurde) | Niedrig | Messbar |
| `net.deliveryopt` | Übermittlungsoptimierung: kein Peer-to-Peer-Upload an andere PCs (`DODownloadMode=0`, Updates selbst bleiben aktiv) | Niedrig | Erwartet |
| `net.throttling` | `NetworkThrottlingIndex=0xFFFFFFFF` (Multimedia-Drosselung aus) | Niedrig | Nicht messbar |
| `net.wifi.power` | WLAN-Energiesparmodus (Netzbetrieb) = Höchstleistung | Niedrig | Messbar |
| `net.dns.<anbieter>` | DNS des aktiven Adapters auf Cloudflare/Google/Quad9 – **nur empfohlen, wenn die Messung in der App einen klaren Vorteil gegenüber dem aktuellen DNS zeigt**; Rücksetzen stellt DHCP bzw. die alten statischen Server wieder her | Niedrig | Messbar |
| `net.adapter.<id>.pnp` | „Computer kann das Gerät ausschalten, um Energie zu sparen“ aus (`PnPCapabilities=24`) | Niedrig | Nicht messbar |
| `net.adapter.<id>.<keyword>` | Energiespar-Optionen des Treibers aus (z. B. `*EEE`, `EnableGreenEthernet`, `*SelectiveSuspend` …) – nur wenn vorhanden | Niedrig | Nicht messbar |
| `net.adapter.<id>.intmod` | Interrupt-Moderation aus (geringere Latenz, mehr CPU-Last) | Mittel | Nicht messbar |

Prüfungen ohne Änderung: Verbindungstyp (LAN/WLAN), Link-Geschwindigkeit, Gateway-/Internet-Latenz mit Jitter und Paketverlust, DNS-Antwortzeiten, MTU-Ermittlung per DF-Ping, Treiberalter.

## WINDOWS

| ID | Änderung | Risiko | Evidenz |
|---|---|---|---|
| `win.gamemode` | Windows-Spielmodus an (`AutoGameModeEnabled=1`) | Niedrig | Messbar |
| `win.gamebar.panel` | Game-Bar-Starthinweis aus | Niedrig | Nicht messbar |
| `win.visual.transparency` | Transparenzeffekte aus | Niedrig | Erwartet |
| `win.visual.animations` | Minimier-/Maximier- und Taskleistenanimationen aus | Niedrig | Nicht messbar |
| `win.visual.menudelay` | `MenuShowDelay` 400 → 100 ms | Niedrig | Nicht messbar |
| `win.bgapps` | Hintergrund-Apps (Store-Apps) global aus | Niedrig | Messbar |
| `win.suggestions` | Tipps, Vorschläge und „Einrichtung abschließen“-Hinweise aus | Niedrig | Nicht messbar |
| `win.startupdelay` | Künstliche Autostart-Verzögerung aufheben | Niedrig | Messbar |
| `win.power.high` / `win.power.ultimate` | Energieplan Höchstleistung bzw. Ultimative Leistung (schließen sich gegenseitig aus; auf Laptops im Akkubetrieb nicht empfohlen). Der vorherige Plan wird wiederhergestellt, ein von ZERO erzeugter Plan wird beim Zurücksetzen gelöscht | Niedrig / Mittel | Messbar |
| `win.power.pcie` | PCIe-Verbindungszustand-Energieverwaltung (Netz) aus | Niedrig | Nicht messbar |
| `win.power.diskidle` | Festplatten (Netz) nie abschalten – nur bei vorhandener HDD | Niedrig | Messbar |
| `win.svc.diagtrack` | Telemetriedienst „Benutzererfahrung und Telemetrie“ deaktiviert | Niedrig | Messbar |
| `win.svc.mapsbroker` | „Downloadmanager für Karten“ auf manuell | Niedrig | Messbar |
| `win.svc.fax` | Faxdienst deaktiviert (nur wenn kein Fax genutzt wird) | Niedrig | Messbar |
| `win.svc.remoteregistry` | Remoteregistrierung deaktiviert | Niedrig | Messbar |
| `win.svc.sysmain` | SysMain auf manuell – **nur bei SSD-only-Systemen mit ≥ 16 GB RAM** vorgeschlagen | Mittel | Messbar |
| `win.svc.wsearch` | Windows-Suche-Indizierung auf manuell (Suche funktioniert weiter, aber langsamer) | Mittel | Messbar |
| `win.svc.spooler` | Druckwarteschlange auf manuell – nur wenn kein Drucker installiert ist | Niedrig | Messbar |
| `win.maint.wake` | Automatische Wartung weckt den PC nicht | Niedrig | Nicht messbar |
| `win.storagesense` | Speicheroptimierung an | Niedrig | Messbar |
| `startup:<eintrag>` | Einzelne Autostart-Einträge über den offiziellen `StartupApproved`-Mechanismus deaktivieren (wie im Task-Manager). Hardware-/Treiber-Tools sind als Risiko *Mittel* markiert, Sicherheitssoftware wird nie angeboten | Niedrig / Mittel | Messbar |

Wartung (nicht umkehrbar, mit gesonderter Bestätigung): Bereinigung von Temp-Dateien, Absturzberichten und DirectX-Shadercache, jeweils nur Dateien älter als 24 h.

## FPS

| ID | Änderung | Risiko | Evidenz |
|---|---|---|---|
| `fps.gamedvr` | Hintergrundaufnahme (Game DVR / Captures) aus | Niedrig | Messbar |
| `fps.hags` | Hardwarebeschleunigte GPU-Planung an (`HwSchMode=2`) – nur bei WDDM ≥ 2.7, unterstützter GPU und Windows 10 2004+; Neustart nötig | Mittel | Messbar |
| `fps.windowedopt` | „Optimierungen für Spiele im Fenstermodus“ (Flip-Model-Upgrade, `SwapEffectUpgradeEnable=1`) | Niedrig | Erwartet |
| `fps.vrropt` | VRR-Optimierungen für G-Sync/FreeSync-Monitore | Niedrig | Nicht messbar |
| `fps.mmcss` | MMCSS-Profil „Games“: GPU Priority 8, Priority 6, Scheduling Category High | Niedrig | Nicht messbar |
| `fps.responsiveness` | `SystemResponsiveness` 20 → 10 | Niedrig | Nicht messbar |
| `fps.fso.global` | Vollbildoptimierungen global aus (GameConfigStore) | Mittel | Nicht messbar |
| `fps.refresh.<monitor>` | Monitor auf die höchste vom Treiber gemeldete Bildwiederholrate stellen (per `ChangeDisplaySettingsEx` getestet, bevor geschrieben wird) | Niedrig | Messbar |

Prüfungen: GPU-Treiberalter und -Version, hybride Grafik (Laptop), aktueller vs. maximaler Takt des Monitors, VRAM, HAGS-Unterstützung.

## Spielprofile (FORTNITE, VALORANT, GTA, OTHER GAME)

Pro erkanntem Spiel:

| ID | Änderung | Risiko | Evidenz |
|---|---|---|---|
| `game:<spiel>:gpupref` | Windows-Grafikeinstellung „Hohe Leistung“ für die Spiel-EXE (`HKCU\Software\Microsoft\DirectX\UserGpuPreferences`) – nur bei mehreren GPUs | Niedrig | Messbar |
| `game:<spiel>:fso` | Vollbildoptimierungen für diese EXE aus (Kompatibilitätsflag) | Niedrig | Nicht messbar |
| `game:<spiel>:priority` | CPU-Priorität „Hoch“ per `Image File Execution Options\…\PerfOptions` – **nicht für Spiele mit Anti-Cheat** | Mittel | Messbar |

**FORTNITE** (`%LOCALAPPDATA%\FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini`, vor jeder Änderung gesichert; nicht während Fortnite läuft):
`fortnite.fpslimit` (FPS-Limit = Monitor-Hz), `fortnite.vsync` (VSync aus), `fortnite.motionblur`, `fortnite.competitive` (Schatten/GI/Reflexionen/Post-Processing/Vegetation niedrig, Texturen nach VRAM), `fortnite.perfmode` (Rendering-Modus „Performance“).

**GTA V** (Legacy & Enhanced, `Dokumente\Rockstar Games\GTA V\settings.xml`): `gta.*.refresh`, `gta.*.vsync`, `gta.*.msaa`, `gta.*.grass`, `gta.*.streaming`.

**VALORANT:** Spieleinstellungen werden **nur gelesen** und als Empfehlung angezeigt. Es gibt keine Spiel-, Speicher- oder Datei-Manipulation und keinerlei Eingriff in Riot Vanguard. Angeboten werden ausschließlich systemseitige Tweaks (Windows, FPS, Netzwerk, GPU-Präferenz).

## ZERO GAME MODE (temporär)

Startet über ZERO, per Klick für ein bereits laufendes Spiel oder – optional – automatisch, sobald ein erkanntes Spiel startet (Erkennung nur über Prozessnamen, kein Zugriff auf Spielprozesse). Zusätzlich bekommen unnötige Hintergrundprozesse (Updater, Browser ohne Fenster, Cloud-Sync, Windows-Hintergrund-Apps) vorübergehend die Priorität „Niedriger als normal“ – nie Voice-Chat, Aufnahme, Audio, Treiber, Sicherheit oder Anti-Cheat. Jede Prioritätsänderung wird mit PID und Startzeit protokolliert und exakt zurückgesetzt.

Während eines über ZERO gestarteten Spiels: Energieplan Höchstleistung, Prozesspriorität „Hoch“ (nicht bei Anti-Cheat), Benachrichtigungen pausiert, vom Nutzer freigegebene Apps geschlossen. Alle Änderungen werden in `state\gamemode-session.json` gesichert und beim Spielende – oder nach einem Absturz beim nächsten Start von ZERO – automatisch zurückgesetzt. System-, Sicherheits-, Treiber- und Anti-Cheat-Prozesse werden nie beendet.

## Neu in 2.0

| Tweak | Kategorie | Wirkung | Risiko |
|---|---|---|---|
| CPU-Mindestleistung 100 % (Netz) | WINDOWS / Energie | weniger Takt-Wechsel-Latenz, messbar im Frame-Pacing-Test | Niedrig (nur Desktop empfohlen) |
| Core Parking aus (Netz) | WINDOWS / Energie | keine Aufwach-Ruckler geparkter Kerne (v. a. Intel) | Niedrig |
| Power Throttling aus | WINDOWS / Energie | keine Drosselung von Spiel/Tools im „Hintergrund“ | Niedrig |
| Widgets & News aus | WINDOWS / Hintergrund | 100–300 MB weniger RAM, keine WebView-Prozesse | Niedrig |
| Edge-Vorstart & Hintergrundmodus aus | WINDOWS / Hintergrund | weniger Edge-Prozesse, schnellere Anmeldung | Niedrig |
| Websuche im Startmenü aus | WINDOWS / Hintergrund | keine Bing-Abfragen, ruhigeres Startmenü | Niedrig |
| Schnellstart aus | WINDOWS / Wartung | frische Treiberzustände bei jedem Start | Niedrig |
| Diagnosedaten minimal | WINDOWS / Hintergrund | weniger Datenerfassung | Niedrig |
| Vordergrund-Priorität (0x26) | FPS / Planung | Spiel bekommt bei Hintergrundlast Vorrang | Niedrig |
| Minecraft: VSync, FPS-Limit, Schatten, Biom-Übergänge, Sichtweite | OTHER GAME | weniger Input-Lag, mehr FPS | Niedrig |
| CS2: VSync aus, NVIDIA Reflex an | OTHER GAME | weniger Input-Lag | Niedrig |

Alle neuen Tweaks werden vor der Anwendung gesichert, einzeln umkehrbar und von der Drift-Erkennung überwacht. Spielkonfigurationen werden nur geändert, wenn der jeweilige Schlüssel in deiner Datei bereits existiert.

## Neu in 2.1

| Tweak / Funktion | Bereich | Wirkung | Risiko |
|---|---|---|---|
| Werbe-ID deaktivieren | WINDOWS / Privatsphäre | kein App-übergreifendes Werbe-Tracking – keine FPS-Wirkung | Niedrig |
| Maßgeschneiderte Erfahrungen aus | WINDOWS / Privatsphäre | keine personalisierten Tipps/Werbung aus Diagnosedaten | Niedrig |
| Feedback-Anfragen aus | WINDOWS / Privatsphäre | keine Feedback-Popups mitten im Spiel | Niedrig |
| Eingabe-Personalisierung aus | WINDOWS / Privatsphäre | keine Tipp-/Freihand-Datensammlung | Niedrig |
| Aktivitätsverlauf aus (Richtlinie) | WINDOWS / Privatsphäre | kein gespeicherter/hochgeladener App-Verlauf | Niedrig |
| TRIM für SSDs aktivieren | WINDOWS / Speicher | korrigiert nur abgeschaltetes TRIM (Windows-Standard) – sonst nicht angeboten | Niedrig |
| Background Optimizer | HINTERGRUND | schließt nach Bestätigung unnötige Hintergrundprozesse; dauerhafte Änderungen über die Tweak-Engine (Sicherung + Rückgängig) | Niedrig |

Bewusst **ohne** Leistungsversprechen: Die Datenschutz-Tweaks verbessern keine FPS und sind entsprechend gekennzeichnet.

## Bewusst ausgeschlossen

| Tweak / Mythos | Grund |
|---|---|
| `TcpAckFrequency`, `TCPNoDelay`, `TcpDelAckTicks` pauschal | Wirken nur auf bestimmte TCP-Verbindungen; fast alle Spiele nutzen UDP. Kein belegbarer Ping-Vorteil, teils Nachteile. |
| „Ping-Booster“, QoS-Hacks, `NetworkThrottlingIndex` als Ping-Fix | Ping hängt von Route und Server ab; Software kann ihn nicht verlässlich senken. |
| Defender, Firewall, SmartScreen, UAC, Windows Update deaktivieren | Sicherheitsrisiko; kein messbarer FPS-Gewinn auf aktuellen Systemen. |
| Spectre/Meltdown-Mitigations, VBS/HVCI ausschalten | Sicherheitsfunktionen – werden nicht verändert. |
| `bcdedit /set useplatformclock`, `disabledynamictick`, Timer-Resolution-Tricks | Uneinheitliche Wirkung, auf Windows 11 teils kontraproduktiv, betrifft den Bootloader. |
| Core Parking / C-States per Registry | Hardwareabhängig, besser über den Energieplan; erhöht Temperatur und Verbrauch. |
| `Win32PrioritySeparation`-Werte | Kein reproduzierbarer Effekt, schwer verständlich für Nutzer. |
| „RAM-Cleaner“ / Standby-Liste leeren | Windows verwaltet den Cache selbst; Leeren verschlechtert meist die Ladezeiten. |
| Treiber löschen oder Debloat-Skripte | Nicht umkehrbar, Gefahr für Systemstabilität. |
| Controller-Polling-Rate erzwingen (hidusbf o. ä.) | Benötigt unsignierte Treiber bzw. Test-Signing – Sicherheitsrisiko und Anti-Cheat-Konflikt. ZERO misst die Rate nur. |
| BIOS-/Firmware-Änderungen | Nicht über Windows sicher umsetzbar. |
| Änderungen an Spieldateien oder Anti-Cheat (Vanguard, EAC, BattlEye) | Verstößt gegen Nutzungsbedingungen, Bann-Risiko. |
