using System.Management;
using ZeroOptimize.Analysis;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Tweaks.Catalog;

public static partial class TweakCatalog
{
    private const string DxKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private const string DxGlobal = "DirectXUserGlobalSettings";

    // =====================================================================================  WINDOWS
    private static IEnumerable<TweakDefinition> WindowsTweaks(SystemContext ctx)
    {
        var gaming = new LText("Gaming", "Gaming");
        var visual = new LText("Darstellung", "Visuals");
        var bg = new LText("Hintergrundaktivität", "Background activity");
        var power = new LText("Energie", "Power");
        var svc = new LText("Dienste", "Services");
        var maint = new LText("Wartung & Speicher", "Maintenance & storage");

        yield return new TweakDefinition
        {
            Id = "win.gamemode", Category = TweakCategory.Windows, Group = gaming,
            Name = ("Windows-Spielmodus aktivieren", "Enable Windows Game Mode"),
            Description = ("Der Spielmodus priorisiert das Spiel, unterdrückt Windows-Update-Installationen und Treiber-Neustarts während des Spielens.",
                           "Game Mode prioritizes the game and suppresses Windows Update installs and driver restarts while playing."),
            Benefit = ("Stabilere Frametimes bei Hintergrundlast.", "Steadier frame times under background load."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1), Dw("HKCU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1)),
            Recommend = _ => Recommendation.Yes(65, "Unter Windows 10/11 sinnvoll und von Microsoft für Spiele empfohlen.", "Useful on Windows 10/11 and recommended by Microsoft for games."),
        };
        yield return new TweakDefinition
        {
            Id = "win.gamebar.panel", Category = TweakCategory.Windows, Group = gaming,
            Name = ("Game-Bar-Starthinweise aus", "Disable Game Bar startup tips"),
            Description = ("Keine 'Drücke Win+G'-Einblendungen beim Spielstart.", "No 'Press Win+G' pop-ups when a game starts."),
            Benefit = ("Weniger Einblendungen über dem Spiel.", "Fewer pop-ups over the game."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\GameBar", "ShowStartupPanel", 0)),
            Recommend = _ => Recommendation.Opt(30, "Komfort.", "Comfort."),
        };
        yield return new TweakDefinition
        {
            Id = "win.visual.transparency", Category = TweakCategory.Windows, Group = visual,
            Name = ("Transparenzeffekte aus", "Disable transparency effects"),
            Description = ("Schaltet die Acryl-/Glas-Transparenz von Taskleiste, Startmenü und Fenstern aus.", "Turns off the acrylic/glass transparency of taskbar, Start and windows."),
            Benefit = ("Entlastet den Desktop-Compositor (DWM) - spürbar vor allem mit integrierter Grafik.", "Reduces Desktop Window Manager load - noticeable mostly with integrated graphics."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Expected,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0)),
            Recommend = c => c.OnlyIntegratedGpu ? Recommendation.Yes(50, "Nur integrierte Grafik erkannt.", "Only integrated graphics detected.") : Recommendation.Opt(20, "Mit dedizierter GPU kaum Effekt.", "Barely any effect with a dedicated GPU."),
        };
        yield return new TweakDefinition
        {
            Id = "win.visual.animations", Category = TweakCategory.Windows, Group = visual,
            Name = ("Fenster- und Taskleistenanimationen aus", "Disable window and taskbar animations"),
            Description = ("Fenster minimieren/maximieren und Taskleisten-Effekte ohne Animation.", "Windows minimize/maximize and taskbar effects without animation."),
            Benefit = ("Das System fühlt sich reaktionsschneller an (Alt-Tab, Fensterwechsel).", "The system feels snappier (Alt-Tab, window switching)."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.Logoff,
            ActionsFactory = () => A(new MinAnimateAction(), Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0)),
            Recommend = _ => Recommendation.Opt(30, "Geschmackssache.", "Matter of taste."),
        };
        yield return new TweakDefinition
        {
            Id = "win.visual.menudelay", Category = TweakCategory.Windows, Group = visual,
            Name = ("Kürzere Menüverzögerung", "Shorter menu delay"),
            Description = ("Untermenüs öffnen nach 100 ms statt 400 ms.", "Submenus open after 100 ms instead of 400 ms."),
            Benefit = ("Schnellere Bedienung von Kontextmenüs.", "Faster context menu navigation."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.Logoff,
            ActionsFactory = () => A(Sz("HKCU", @"Control Panel\Desktop", "MenuShowDelay", "100")),
            Recommend = _ => Recommendation.Opt(25, "Komfort.", "Comfort."),
        };
        yield return new TweakDefinition
        {
            Id = "win.bgapps", Category = TweakCategory.Windows, Group = bg,
            Name = ("Hintergrund-Apps deaktivieren", "Disable background apps"),
            Description = ("Store-Apps dürfen nicht mehr im Hintergrund laufen (Benachrichtigungen dieser Apps entfallen ggf.).", "Store apps can no longer run in the background (their notifications may stop)."),
            Benefit = ("Weniger Prozesse, RAM- und CPU-Last im Hintergrund.", "Fewer processes, less background RAM and CPU usage."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1)),
            Compatibility = c => c.IsWin11 ? Compat.Limited("Unter Windows 11 regeln viele Apps dies einzeln - Wirkung eingeschränkt.", "On Windows 11 many apps control this individually - limited effect.") : Compat.Ok,
            Recommend = c => c.RamGb <= 8.5 ? Recommendation.Yes(50, "Wenig Arbeitsspeicher erkannt.", "Low memory detected.") : Recommendation.Opt(30, "Optional.", "Optional."),
        };
        yield return new TweakDefinition
        {
            Id = "win.suggestions", Category = TweakCategory.Windows, Group = bg,
            Name = ("Windows-Tipps und Vorschläge aus", "Disable Windows tips and suggestions"),
            Description = ("Keine 'Tipps', App-Vorschläge und Willkommens-Erlebnisse mehr (Content Delivery Manager).", "No more tips, app suggestions and welcome experiences (Content Delivery Manager)."),
            Benefit = ("Weniger Hintergrund-Downloads und Einblendungen.", "Fewer background downloads and pop-ups."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(
                Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0),
                Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0),
                Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0),
                Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)),
            Recommend = _ => Recommendation.Opt(35, "Empfehlenswert für ruhigere Systeme.", "Recommended for a quieter system."),
        };
        yield return new TweakDefinition
        {
            Id = "win.startupdelay", Category = TweakCategory.Windows, Group = bg,
            Name = ("Autostart-Verzögerung aufheben", "Remove startup app delay"),
            Description = ("Windows startet Autostart-Programme ohne die künstliche Verzögerung nach der Anmeldung.", "Windows launches startup programs without the artificial delay after sign-in."),
            Benefit = ("Programme sind nach der Anmeldung schneller bereit; der Desktop kann kurz träger wirken.", "Programs are ready sooner after sign-in; the desktop may feel briefly busier."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.Logoff,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0)),
            Recommend = c => c.SystemOnSsd ? Recommendation.Opt(30, "Mit SSD sinnvoll.", "Sensible with an SSD.") : Recommendation.No("Mit HDD kann das die Anmeldung verlangsamen.", "With an HDD this can slow down sign-in."),
        };

        // Energie
        yield return new TweakDefinition
        {
            Id = "win.power.high", Category = TweakCategory.Windows, Group = power, ConflictsWith = new[] { "win.power.ultimate" },
            Name = ("Energieplan: Höchstleistung", "Power plan: High performance"),
            Description = ("Aktiviert den Windows-Energieplan 'Höchstleistung' (CPU taktet schneller hoch, weniger Energiespar-Zustände). Der vorherige Plan wird beim Zurücksetzen wieder aktiviert.",
                           "Activates the Windows 'High performance' plan (faster CPU ramp-up, fewer idle states). The previous plan is restored on revert."),
            Benefit = ("Schnellere Taktanpassung, teils stabilere Frametimes. Höherer Stromverbrauch im Leerlauf.", "Faster clock ramp-up, sometimes steadier frame times. Higher idle power draw."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(new PowerSchemeAction("high")),
            Compatibility = c => c.IsLaptop ? Compat.Limited("Laptop: höherer Verbrauch und mehr Abwärme.", "Laptop: higher power draw and more heat.") : Compat.Ok,
            Recommend = c => c.IsLaptop ? Recommendation.No("Auf Laptops besser 'Beste Leistung' im Netzbetrieb nutzen.", "On laptops prefer 'Best performance' on AC.")
                                        : Recommendation.Yes(55, "Desktop-PC: kein Akku, Leistung hat Vorrang.", "Desktop PC: no battery, performance first."),
        };
        yield return new TweakDefinition
        {
            Id = "win.power.ultimate", Category = TweakCategory.Windows, Group = power, ConflictsWith = new[] { "win.power.high" },
            Name = ("Energieplan: Ultimative Leistung", "Power plan: Ultimate Performance"),
            Description = ("Erstellt aus der Microsoft-Vorlage den Plan 'Ultimative Leistung' und aktiviert ihn. Beim Zurücksetzen wird der vorherige Plan aktiviert und der erstellte Plan entfernt.",
                           "Creates the 'Ultimate Performance' plan from Microsoft's template and activates it. Revert re-activates the previous plan and removes the created one."),
            Benefit = ("Minimale Energiespar-Latenzen. Gegenüber Höchstleistung meist nur geringer Unterschied.", "Minimal power-saving latencies. Usually only a small difference over High performance."),
            Risk = RiskLevel.Medium, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(new PowerSchemeAction("ultimate")),
            Compatibility = c => c.IsLaptop ? Compat.No("Nicht für Laptops gedacht.", "Not intended for laptops.") : Compat.Ok,
            Recommend = c => Recommendation.Opt(35, "Für High-End-Desktops; Alternative zu Höchstleistung.", "For high-end desktops; alternative to High performance."),
        };
        yield return new TweakDefinition
        {
            Id = "win.power.pcie", Category = TweakCategory.Windows, Group = power,
            Name = ("PCI-Express-Energiesparen aus (Netzbetrieb)", "Disable PCI Express power saving (AC)"),
            Description = ("Setzt 'Verbindungszustand-Energieverwaltung' (ASPM) im Netzbetrieb auf Aus.", "Sets 'Link State Power Management' (ASPM) to Off on AC power."),
            Benefit = ("Verhindert Aufwach-Latenzen von GPU/NVMe-Verbindungen.", "Prevents wake latencies of GPU/NVMe links."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new PowerSettingAction(PowerApi.SubPci, PowerApi.PciAspm, 0, null, "PCIe ASPM (Netz) = aus", "PCIe ASPM (AC) = off")),
            Recommend = c => c.IsDesktop ? Recommendation.Opt(35, "Desktop: geringer Mehrverbrauch.", "Desktop: slightly higher power draw.") : Recommendation.No("Laptop: kostet Akkulaufzeit.", "Laptop: costs battery life."),
        };
        if (ctx.Hw.Drives.Any(d => d.Media == DriveMedia.Hdd))
            yield return new TweakDefinition
            {
                Id = "win.power.diskidle", Category = TweakCategory.Windows, Group = power,
                Name = ("Festplatten nicht abschalten (Netzbetrieb)", "Never turn off hard disks (AC)"),
                Description = ("Mechanische Festplatten werden im Netzbetrieb nicht mehr in den Ruhezustand versetzt.", "Mechanical hard disks are no longer spun down on AC power."),
                Benefit = ("Keine Ladeverzögerung durch Anlaufen der HDD (z. B. beim Laden von Spielständen).", "No loading delay from HDD spin-up (e.g. loading saves)."),
                Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
                ActionsFactory = () => A(new PowerSettingAction(PowerApi.SubDisk, PowerApi.DiskIdle, 0, null, "Festplatte ausschalten nach (Netz) = nie", "Turn off hard disk after (AC) = never")),
                Recommend = _ => Recommendation.Opt(35, "HDD erkannt.", "HDD detected."),
            };

        // ---------------- 2.0: Prozessor-Energieverwaltung (nur Netzbetrieb; Akku bleibt unveraendert)
        yield return new TweakDefinition
        {
            Id = "win.power.cpumin", Category = TweakCategory.Windows, Group = power,
            Name = ("CPU-Mindestleistung 100 % (Netzbetrieb)", "Minimum processor state 100% (AC)"),
            Description = ("Setzt 'Minimaler Leistungszustand des Prozessors' im aktiven Energieplan (Netzbetrieb) auf 100 %. Der Prozessor taktet nicht mehr herunter; Stromsparzustände im Leerlauf (C-States) bleiben aktiv.",
                           "Sets 'Minimum processor state' in the active power plan (AC) to 100%. The CPU no longer clocks down; idle C-states stay active."),
            Benefit = ("Weniger Takt-Wechsel-Latenz: gleichmäßigere Frametimes, sichtbar im Frame-Pacing-Test. Etwas höherer Leerlaufverbrauch.", "Less clock-ramp latency: more even frame times, visible in the frame pacing test. Slightly higher idle power."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(new PowerSettingAction(PowerApi.SubProcessor, PowerApi.ProcThrottleMin, 100, null, "Min. Prozessorleistung (Netz) = 100 %", "Min. processor state (AC) = 100%")),
            Recommend = c => c.IsDesktop ? Recommendation.Opt(45, "Desktop: spürbar ruhigere Frametimes, ca. 5–15 W mehr im Leerlauf.", "Desktop: noticeably steadier frame times, approx. 5–15 W more at idle.")
                                         : Recommendation.No("Laptop: mehr Hitze und Lüfterlärm.", "Laptop: more heat and fan noise."),
        };
        yield return new TweakDefinition
        {
            Id = "win.power.coreparking", Category = TweakCategory.Windows, Group = power,
            Name = ("Core Parking aus (Netzbetrieb)", "Disable core parking (AC)"),
            Description = ("Alle Prozessorkerne bleiben im Netzbetrieb verfügbar ('Mindestanzahl Kerne' = 100 %). Windows legt keine Kerne mehr schlafen, wenn ein Spiel plötzlich Last erzeugt.",
                           "All CPU cores stay available on AC ('core parking min cores' = 100%). Windows no longer parks cores when a game suddenly creates load."),
            Benefit = ("Verhindert kurze Ruckler beim Aufwecken geparkter Kerne (vor allem bei Intel-CPUs).", "Prevents short stutters when parked cores wake up (mainly on Intel CPUs)."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(new PowerSettingAction(PowerApi.SubProcessor, PowerApi.CoreParkingMinCores, 100, null, "Core Parking min. Kerne (Netz) = 100 %", "Core parking min cores (AC) = 100%")),
            Recommend = c => c.IsDesktop ? Recommendation.Opt(c.Hw.CpuVendor == "Intel" ? 50 : 35, c.Hw.CpuVendor == "Intel" ? "Intel-CPU: Core Parking ist hier besonders aktiv." : "Desktop: kaum Mehrverbrauch.", c.Hw.CpuVendor == "Intel" ? "Intel CPU: core parking is especially active here." : "Desktop: hardly any extra power.")
                                         : Recommendation.No("Laptop: kostet Akkulaufzeit.", "Laptop: costs battery life."),
        };
        yield return new TweakDefinition
        {
            Id = "win.power.throttling", Category = TweakCategory.Windows, Group = power,
            Name = ("Power Throttling aus", "Disable power throttling"),
            Description = ("Windows drosselt Programme, die es für 'Hintergrund' hält, nicht mehr auf sparsame Kerne/Takte (PowerThrottlingOff). Betrifft z. B. Spiele im randlosen Fenster mit Overlays, Streaming- oder Voice-Tools.",
                           "Windows no longer throttles programs it considers 'background' onto efficient cores/clocks (PowerThrottlingOff). Affects e.g. borderless games with overlays, streaming or voice tools."),
            Benefit = ("Kein plötzlicher Leistungsabfall, wenn das Spiel kurz den Fokus verliert (z. B. Discord, zweiter Monitor).", "No sudden performance drop when the game briefly loses focus (e.g. Discord, second monitor)."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.Reboot,
            ActionsFactory = () => A(Dw("HKLM", @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1)),
            Recommend = c => c.IsLaptop ? Recommendation.Opt(40, "Laptop im Netzbetrieb: wirkt am stärksten, kostet aber Akku.", "Laptop on AC: biggest effect, but costs battery.")
                                        : Recommendation.Yes(45, "Desktop: kein Nachteil, verhindert Drosselung von Spiel & Tools.", "Desktop: no downside, prevents throttling of game & tools."),
        };

        // ---------------- 2.0: unnoetige Hintergrundprozesse
        yield return new TweakDefinition
        {
            Id = "win.widgets", Category = TweakCategory.Windows, Group = bg,
            Name = (ctx.IsWin11 ? "Widgets & News abschalten" : "Neuigkeiten und interessante Themen abschalten", ctx.IsWin11 ? "Disable Widgets & news" : "Disable News and interests"),
            Description = (ctx.IsWin11 ? "Deaktiviert das Widget-Board per Richtlinie (AllowNewsAndInterests = 0). Die zugehörigen WebView-Prozesse starten nicht mehr." : "Deaktiviert 'Neuigkeiten und interessante Themen' in der Taskleiste per Richtlinie (EnableFeeds = 0).",
                           ctx.IsWin11 ? "Disables the widget board via policy (AllowNewsAndInterests = 0). Its WebView processes no longer start." : "Disables 'News and interests' on the taskbar via policy (EnableFeeds = 0)."),
            Benefit = ("Typisch 100–300 MB weniger RAM und weniger Hintergrund-Netzwerkverkehr.", "Typically 100–300 MB less RAM and less background network traffic."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.Logoff,
            ActionsFactory = () => ctx.IsWin11 ? A(Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0))
                                               : A(Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0)),
            Recommend = _ => Recommendation.Yes(45, "Läuft sonst ständig im Hintergrund.", "Otherwise runs permanently in the background."),
        };
        if (File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe")))
            yield return new TweakDefinition
            {
                Id = "win.edge.background", Category = TweakCategory.Windows, Group = bg,
                Name = ("Microsoft Edge: Vorstart & Hintergrundmodus aus", "Microsoft Edge: disable startup boost & background mode"),
                Description = ("Edge-Richtlinien StartupBoostEnabled = 0 und BackgroundModeEnabled = 0: Edge wird beim Anmelden nicht mehr vorgeladen und läuft nach dem Schließen nicht weiter. Edge zeigt danach 'Von deiner Organisation verwaltet' an – das ist normal.",
                               "Edge policies StartupBoostEnabled = 0 and BackgroundModeEnabled = 0: Edge is no longer preloaded at sign-in and stops when closed. Edge then shows 'Managed by your organization' – that is normal."),
                Benefit = ("Mehrere Edge-Prozesse weniger im Hintergrund, schnellere Anmeldung.", "Several fewer Edge processes in the background, faster sign-in."),
                Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
                ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0), Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0)),
                Recommend = _ => Recommendation.Yes(40, "Edge lädt sich sonst bei jedem Start vor.", "Edge otherwise preloads at every start."),
            };
        yield return new TweakDefinition
        {
            Id = "win.search.web", Category = TweakCategory.Windows, Group = bg,
            Name = ("Websuche im Startmenü aus", "Disable web search in Start"),
            Description = ("Die Windows-Suche zeigt nur noch lokale Ergebnisse (Richtlinie DisableSearchBoxSuggestions). Keine Bing-Abfragen bei jedem Tastendruck.",
                           "Windows search only shows local results (policy DisableSearchBoxSuggestions). No Bing queries on every keystroke."),
            Benefit = ("Schnelleres, ruhigeres Startmenü und weniger Netzwerkverkehr.", "Faster, calmer Start menu and less network traffic."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.Logoff,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)),
            Recommend = _ => Recommendation.Opt(35, "Komfort & Datenschutz.", "Comfort & privacy."),
        };
        yield return new TweakDefinition
        {
            Id = "win.faststartup", Category = TweakCategory.Windows, Group = maint,
            Name = ("Schnellstart aus (echter Kaltstart)", "Disable Fast Startup (true cold boot)"),
            Description = ("Beim Herunterfahren wird der Kernel nicht mehr in den Ruhezustand geschrieben (HiberbootEnabled = 0). Treiber starten bei jedem Hochfahren frisch.",
                           "The kernel is no longer hibernated at shutdown (HiberbootEnabled = 0). Drivers start fresh on every boot."),
            Benefit = ("Behebt typische 'nach dem Hochfahren ruckelt es'-Probleme durch alte Treiberzustände. Hochfahren dauert ggf. 2–5 s länger.", "Fixes typical 'stutters after boot' issues caused by stale driver states. Booting may take 2–5 s longer."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.Reboot,
            ActionsFactory = () => A(Dw("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0)),
            Recommend = c => c.IsDesktop ? Recommendation.Opt(35, "Desktop: stabilere Treiberzustände.", "Desktop: more stable driver states.") : Recommendation.Opt(20, "Laptop: Hochfahren dauert etwas länger.", "Laptop: boot takes a bit longer."),
        };
        yield return new TweakDefinition
        {
            Id = "win.telemetry.min", Category = TweakCategory.Windows, Group = bg,
            Name = ("Diagnosedaten auf Minimum", "Diagnostic data to minimum"),
            Description = ("Richtlinie AllowTelemetry = 1 ('Erforderliche Diagnosedaten'). Windows sendet nur noch das Nötigste; Updates und Sicherheit bleiben unverändert.",
                           "Policy AllowTelemetry = 1 ('Required diagnostic data'). Windows only sends the essentials; updates and security stay unchanged."),
            Benefit = ("Weniger Hintergrund-Datenerfassung und Uploads.", "Less background data collection and uploads."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1)),
            Recommend = _ => Recommendation.Opt(30, "Datenschutz, kleiner Effekt auf Hintergrundlast.", "Privacy, small effect on background load."),
        };

        // Privatsphaere & Telemetrie (keine Leistungsversprechen: reine Datenschutz- und Ruhe-Einstellungen, alle rueckgaengig machbar)
        var priv = new LText("Privatsphäre & Telemetrie", "Privacy & telemetry");
        yield return new TweakDefinition
        {
            Id = "priv.adid", Category = TweakCategory.Windows, Group = priv,
            Name = ("Werbe-ID deaktivieren", "Disable advertising ID"),
            Description = ("Apps dürfen die geräteweite Werbe-ID nicht mehr für personalisierte Werbung nutzen (Einstellungen > Datenschutz > Allgemein).",
                           "Apps can no longer use the device-wide advertising ID for personalized ads (Settings > Privacy > General)."),
            Benefit = ("Weniger Tracking über App-Grenzen hinweg. Kein Einfluss auf FPS.", "Less tracking across apps. No effect on FPS."),
            Risk = RiskLevel.Low, Potential = Impact.None, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0)),
            Recommend = _ => Recommendation.Yes(35, "Datenschutz ohne Nachteile.", "Privacy without downsides."),
        };
        yield return new TweakDefinition
        {
            Id = "priv.tailored", Category = TweakCategory.Windows, Group = priv,
            Name = ("Maßgeschneiderte Erfahrungen aus", "Disable tailored experiences"),
            Description = ("Microsoft nutzt deine Diagnosedaten nicht mehr für personalisierte Tipps, Werbung und Empfehlungen.",
                           "Microsoft no longer uses your diagnostic data for personalized tips, ads and recommendations."),
            Benefit = ("Weniger Werbe-Hinweise in Windows. Kein Einfluss auf FPS.", "Fewer promotional hints in Windows. No effect on FPS."),
            Risk = RiskLevel.Low, Potential = Impact.None, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)),
            Recommend = _ => Recommendation.Yes(30, "Datenschutz ohne Nachteile.", "Privacy without downsides."),
        };
        yield return new TweakDefinition
        {
            Id = "priv.feedback", Category = TweakCategory.Windows, Group = priv,
            Name = ("Feedback-Anfragen von Windows aus", "Disable Windows feedback requests"),
            Description = ("Windows fragt nicht mehr per Popup nach deiner Meinung (Feedbackhäufigkeit = Nie).", "Windows no longer asks for your opinion via popups (feedback frequency = never)."),
            Benefit = ("Keine Feedback-Popups mitten im Spiel.", "No feedback popups in the middle of a game."),
            Risk = RiskLevel.Low, Potential = Impact.None, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0)),
            Recommend = _ => Recommendation.Yes(30, "Keine Unterbrechungen.", "No interruptions."),
        };
        yield return new TweakDefinition
        {
            Id = "priv.inking", Category = TweakCategory.Windows, Group = priv,
            Name = ("Eingabe-Personalisierung aus", "Disable input personalization"),
            Description = ("Windows sammelt keine Tipp- und Freihanddaten mehr, um ein persönliches Wörterbuch zu erstellen.",
                           "Windows no longer collects typing and inking data to build a personal dictionary."),
            Benefit = ("Datenschutz; etwas weniger Hintergrundaktivität beim Tippen.", "Privacy; slightly less background activity while typing."),
            Risk = RiskLevel.Low, Potential = Impact.None, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
                                     Dw("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
                                     Dw("HKCU", @"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0)),
            Recommend = _ => Recommendation.Opt(25, "Sinnvoll, wenn du keine Stifteingabe nutzt.", "Useful if you don't use pen input."),
        };
        yield return new TweakDefinition
        {
            Id = "priv.activity", Category = TweakCategory.Windows, Group = priv,
            Name = ("Aktivitätsverlauf aus", "Disable activity history"),
            Description = ("Richtlinie: Windows speichert und synchronisiert keinen Verlauf geöffneter Apps und Dateien mehr.",
                           "Policy: Windows no longer stores or syncs a history of opened apps and files."),
            Benefit = ("Datenschutz; kein Hochladen des Verlaufs.", "Privacy; no history uploads."),
            Risk = RiskLevel.Low, Potential = Impact.None, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),
                                     Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
                                     Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0)),
            Recommend = _ => Recommendation.Opt(30, "Datenschutz.", "Privacy."),
        };

        // Speicher: nur Fehlkonfigurationen korrigieren (TRIM ist bei Windows Standard - der Tweak greift nur, wenn er abgeschaltet wurde)
        if (ctx.Hw.Drives.Any(d => d.Media is DriveMedia.Ssd or DriveMedia.Nvme))
        {
            yield return new TweakDefinition
            {
                Id = "stor.trim", Category = TweakCategory.Windows, Group = maint,
                Name = ("TRIM für SSDs aktivieren", "Enable TRIM for SSDs"),
                Description = ("Windows meldet der SSD gelöschte Blöcke (Windows-Standard). Ist TRIM abgeschaltet, werden SSDs mit der Zeit langsamer.",
                               "Windows tells the SSD which blocks were deleted (Windows default). With TRIM disabled, SSDs slow down over time."),
                Benefit = ("Hält die Schreibleistung der SSD dauerhaft hoch.", "Keeps SSD write performance high over time."),
                Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
                ActionsFactory = () => A(Dw("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "DisableDeleteNotification", 0)),
                Recommend = _ => Recommendation.Yes(70, "SSD erkannt und TRIM ist abgeschaltet.", "SSD detected and TRIM is disabled."),
                // Nur anbieten, wenn TRIM tatsaechlich abgeschaltet ist - sonst ist nichts zu tun
                Compatibility = _ => TrimDisabled() ? Compat.Ok : Compat.No("TRIM ist bereits aktiv (Windows-Standard) – nichts zu tun.", "TRIM is already active (Windows default) – nothing to do."),
            };
        }

        // Dienste (nur Starttyp; Sicherheits- und Kerndienste sind gesperrt)
        TweakDefinition Svc(string id, string service, string start, LText name, LText desc, LText ben, RiskLevel risk, Func<SystemContext, Recommendation> rec, Func<SystemContext, Compat>? compat = null) => new()
        {
            Id = id, Category = TweakCategory.Windows, Group = svc, Name = name, Description = desc, Benefit = ben, Risk = risk,
            Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.None,
            ActionsFactory = () => A(new ServiceStartAction(service, start, true)), Recommend = rec, Compatibility = compat ?? (_ => Compat.Ok),
        };
        yield return Svc("win.svc.diagtrack", "DiagTrack", "disabled",
            ("Telemetrie-Dienst deaktivieren (DiagTrack)", "Disable telemetry service (DiagTrack)"),
            ("Der Dienst 'Benutzererfahrungen und Telemetrie im verbundenen Modus' wird gestoppt und deaktiviert.", "The 'Connected User Experiences and Telemetry' service is stopped and disabled."),
            ("Weniger Hintergrund-Netzwerkverkehr und Datentransfer an Microsoft.", "Less background network traffic and data sent to Microsoft."),
            RiskLevel.Low, _ => Recommendation.Opt(40, "Datenschutz + weniger Hintergrundaktivität.", "Privacy + less background activity."));
        yield return Svc("win.svc.mapsbroker", "MapsBroker", "demand",
            ("Offline-Karten-Dienst auf Manuell", "Downloaded Maps Manager to manual"),
            ("Der Dienst startet nur noch, wenn die Karten-App ihn braucht.", "The service only starts when the Maps app needs it."),
            ("Ein Hintergrunddienst weniger beim Systemstart.", "One less background service at startup."),
            RiskLevel.Low, _ => Recommendation.Opt(30, "Unbedenklich.", "Harmless."));
        yield return Svc("win.svc.fax", "Fax", "disabled",
            ("Fax-Dienst deaktivieren", "Disable Fax service"),
            ("Der Windows-Fax-Dienst wird deaktiviert.", "The Windows Fax service is disabled."),
            ("Unnötiger Dienst auf Gaming-PCs.", "Unneeded service on gaming PCs."),
            RiskLevel.Low, _ => Recommendation.Opt(20, "Nur ohne Fax-Nutzung.", "Only if you don't fax."));
        yield return Svc("win.svc.remoteregistry", "RemoteRegistry", "disabled",
            ("Remoteregistrierung deaktivieren", "Disable Remote Registry"),
            ("Verhindert Fernzugriff auf die Registry (Windows-Standard: deaktiviert).", "Prevents remote access to the registry (Windows default: disabled)."),
            ("Sicherheit: kleinere Angriffsfläche.", "Security: smaller attack surface."),
            RiskLevel.Low, _ => Recommendation.Yes(40, "Sicherheitsempfehlung.", "Security recommendation."));
        yield return Svc("win.svc.sysmain", "SysMain", "demand",
            ("SysMain (Superfetch) auf Manuell", "SysMain (Superfetch) to manual"),
            ("SysMain lädt häufig genutzte Programme vorab in den RAM. Auf reinen SSD-Systemen ist der Nutzen gering.", "SysMain preloads frequently used programs into RAM. On SSD-only systems the benefit is small."),
            ("Weniger Datenträger-/RAM-Aktivität im Hintergrund auf SSD-Systemen.", "Less background disk/RAM activity on SSD systems."),
            RiskLevel.Medium, c => c.SystemOnHdd ? Recommendation.No("Mit HDD beschleunigt SysMain Programmstarts - aktiv lassen.", "With an HDD SysMain speeds up launches - keep it.")
                                               : Recommendation.Opt(20, "Nur bei hoher Datenträgerlast im Leerlauf.", "Only for high idle disk activity."));
        yield return Svc("win.svc.wsearch", "WSearch", "demand",
            ("Windows-Suchindizierung auf Manuell", "Windows Search indexing to manual"),
            ("Der Indexdienst startet nicht mehr automatisch. Die Startmenü-Suche funktioniert weiter, findet Dateiinhalte aber langsamer.", "The indexer no longer starts automatically. Start menu search still works but finds file contents more slowly."),
            ("Weniger Datenträger- und CPU-Last im Hintergrund, vor allem mit HDD.", "Less background disk and CPU load, especially with an HDD."),
            RiskLevel.Medium, c => c.SystemOnHdd ? Recommendation.Yes(45, "HDD als Systemlaufwerk erkannt.", "HDD detected as system drive.")
                                               : Recommendation.Opt(15, "Mit SSD kaum spürbar.", "Barely noticeable with an SSD."));
        var printers = HasPhysicalPrinter();
        yield return Svc("win.svc.spooler", "Spooler", "demand",
            ("Druckwarteschlange auf Manuell", "Print Spooler to manual"),
            ("Die Druckwarteschlange startet nur noch bei Bedarf.", "The print spooler only starts when needed."),
            ("Ein Hintergrunddienst weniger (nur ohne Drucker sinnvoll).", "One less background service (only sensible without printers)."),
            RiskLevel.Medium, _ => printers ? Recommendation.No("Drucker gefunden - nicht empfohlen.", "Printer found - not recommended.") : Recommendation.Opt(25, "Kein physischer Drucker erkannt.", "No physical printer detected."),
            _ => printers ? Compat.Limited("Drucker installiert.", "Printer installed.") : Compat.Ok);

        // Wartung & Speicher
        yield return new TweakDefinition
        {
            Id = "win.maint.wake", Category = TweakCategory.Windows, Group = maint,
            Name = ("Automatische Wartung weckt PC nicht", "Automatic maintenance does not wake the PC"),
            Description = ("Die automatische Wartung darf den PC nicht mehr aus dem Standby wecken. Wartung läuft weiterhin, wenn der PC an ist.",
                           "Automatic maintenance may no longer wake the PC from standby. Maintenance still runs while the PC is on."),
            Benefit = ("Kein nächtliches Aufwachen, keine Wartungslast direkt nach dem Einschalten.", "No waking at night, no maintenance load right after power-on."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "WakeUp", 0)),
            Recommend = _ => Recommendation.Opt(30, "Optional.", "Optional."),
        };
        var sysDrive = ctx.Hw.SystemDrive;
        yield return new TweakDefinition
        {
            Id = "win.storagesense", Category = TweakCategory.Windows, Group = maint,
            Name = ("Speicheroptimierung aktivieren", "Enable Storage Sense"),
            Description = ("Windows entfernt automatisch temporäre Dateien und leert den Papierkorb nach den Windows-Standardregeln.",
                           "Windows automatically removes temporary files and empties the recycle bin per Windows default rules."),
            Benefit = ("Freier Speicher bleibt erhalten - wichtig für Auslagerungsdatei und Shader-Caches.", "Keeps free space available - important for page file and shader caches."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 1)),
            Recommend = c => sysDrive != null && sysDrive.UsedPct > 80
                ? Recommendation.Yes(50, $"Systemlaufwerk zu {sysDrive.UsedPct:0}% belegt.", $"System drive {sysDrive.UsedPct:0}% full.")
                : Recommendation.Opt(25, "Optional.", "Optional."),
        };
    }

    private static bool TrimDisabled()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem");
            return Convert.ToInt32(k?.GetValue("DisableDeleteNotification") ?? 0) == 1;
        }
        catch { return false; }
    }

    private static bool HasPhysicalPrinter()
    {
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Name FROM Win32_Printer");
            foreach (var o in s.Get())
            {
                var n = o["Name"]?.ToString() ?? "";
                if (!new[] { "PDF", "XPS", "OneNote", "Fax", "Send To", "An OneNote", "Microsoft Print" }.Any(v => n.Contains(v, StringComparison.OrdinalIgnoreCase))) return true;
            }
        }
        catch { }
        return false;
    }

    // =====================================================================================  AUTOSTART
    private static IEnumerable<TweakDefinition> StartupTweaks(SystemContext ctx)
    {
        var group = new LText("Autostart", "Startup apps");
        foreach (var e in StartupManager.Read())
        {
            if (e.Kind == StartupKind.Security) continue; // Sicherheitssoftware wird nie angeboten
            var entry = e;
            yield return new TweakDefinition
            {
                Id = "startup:" + entry.Id, Category = TweakCategory.Windows, Group = group,
                Name = ($"Autostart aus: {entry.Name}", $"Disable startup: {entry.Name}"),
                Description = ($"Quelle: {entry.Source}. {(string.IsNullOrEmpty(entry.Publisher) ? "" : "Herausgeber: " + entry.Publisher + ". ")}Der Eintrag wird wie im Task-Manager deaktiviert, nicht gelöscht.",
                               $"Source: {entry.Source}. {(string.IsNullOrEmpty(entry.Publisher) ? "" : "Publisher: " + entry.Publisher + ". ")}The entry is disabled like in Task Manager, not deleted."),
                Benefit = entry.Kind == StartupKind.Hardware
                    ? ("Schnellerer Start. Achtung: Hardware-Software (RGB, Makros, Audio) funktioniert danach evtl. erst nach manuellem Start.", "Faster startup. Note: hardware software (RGB, macros, audio) may only work after manual launch.")
                    : ("Schnellerer Windows-Start, weniger RAM-/CPU-Last im Hintergrund.", "Faster Windows startup, less background RAM/CPU usage."),
                Risk = entry.Kind == StartupKind.Hardware ? RiskLevel.Medium : RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
                ActionsFactory = () => A(new StartupApprovedAction(entry.Hive, entry.ApprovedKey, entry.ValueName, entry.Name)),
                Recommend = _ => entry.Kind switch
                {
                    StartupKind.Heavy => Recommendation.Yes(45, "Bekannte App, die nicht mit Windows starten muss.", "Known app that does not need to start with Windows."),
                    StartupKind.Hardware => Recommendation.Opt(10, "Hardware-/Treiber-Software - nur bei Bedarf deaktivieren.", "Hardware/driver software - disable only if needed."),
                    _ => Recommendation.Opt(25, "Prüfe, ob du die App beim Start brauchst.", "Check whether you need this app at startup."),
                },
            };
        }
    }

    // =====================================================================================  FPS
    private static IEnumerable<TweakDefinition> FpsTweaks(SystemContext ctx)
    {
        var win = new LText("Windows-Grafik", "Windows graphics");
        var sched = new LText("Planung & Priorität", "Scheduling & priority");
        var disp = new LText("Anzeige", "Display");

        yield return new TweakDefinition
        {
            Id = "fps.gamedvr", Category = TweakCategory.Fps, Group = win,
            Name = ("Hintergrundaufnahme (Game DVR) aus", "Disable background recording (Game DVR)"),
            Description = ("Deaktiviert die dauerhafte Hintergrundaufzeichnung der Xbox Game Bar ('Was gerade passiert ist aufzeichnen').", "Disables the Xbox Game Bar's continuous background recording ('Record what happened')."),
            Benefit = ("Spart GPU-Encoder-, VRAM- und Datenträgerlast - messbar mehr FPS, wenn die Aufnahme aktiv war.", "Saves GPU encoder, VRAM and disk load - measurably more FPS if recording was active."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(Dw("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0), Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)),
            Recommend = _ => Recommendation.Yes(75, "Empfohlen, wenn du keine Clips per Game Bar aufnimmst.", "Recommended if you don't record clips with Game Bar."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.hags", Category = TweakCategory.Fps, Group = sched,
            Name = ("Hardwarebeschleunigte GPU-Planung (HAGS) an", "Enable hardware-accelerated GPU scheduling (HAGS)"),
            Description = ("Die Grafikkarte verwaltet ihren Videospeicher-Zeitplan selbst. Voraussetzung für DLSS Frame Generation. Neustart erforderlich.",
                           "The GPU manages its own memory scheduling. Required for DLSS Frame Generation. Reboot required."),
            Benefit = ("Kann CPU-Last und Latenz senken; bei einzelnen Spielen auch neutral oder schlechter.", "Can reduce CPU load and latency; neutral or worse in some games."),
            Risk = RiskLevel.Medium, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.Reboot,
            ActionsFactory = () => A(Dw("HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2)),
            Compatibility = c =>
            {
                if (c.Build < 19041) return Compat.No("Benötigt Windows 10 2004 oder neuer.", "Requires Windows 10 2004 or newer.");
                var g = c.Gpu?.Name.ToUpperInvariant() ?? "";
                var ok = (c.Gpu?.Vendor == GpuVendor.Nvidia && (g.Contains("RTX") || g.Contains("GTX 10") || g.Contains("GTX 16")))
                         || (c.Gpu?.Vendor == GpuVendor.Amd && System.Text.RegularExpressions.Regex.IsMatch(g, @"RX\s?(5[5-9]|6\d|7\d|9\d)\d"))
                         || (c.Gpu?.Vendor == GpuVendor.Intel && g.Contains("ARC"));
                return ok ? Compat.Ok : Compat.No("Deine GPU/Treiber unterstützt HAGS nicht offiziell.", "Your GPU/driver does not officially support HAGS.");
            },
            Recommend = c => (c.Gpu?.Name.Contains("RTX 40") == true || c.Gpu?.Name.Contains("RTX 50") == true)
                ? Recommendation.Yes(60, "RTX 40/50: Voraussetzung für Frame Generation.", "RTX 40/50: required for Frame Generation.")
                : Recommendation.Opt(35, "Vorher/Nachher-Benchmark empfohlen.", "Before/after benchmark recommended."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.windowedopt", Category = TweakCategory.Fps, Group = win,
            Name = ("Optimierungen für Spiele im Fenstermodus", "Optimizations for windowed games"),
            Description = ("Windows-11-Funktion: DirectX-10/11-Spiele im Fenster-/Rahmenlos-Modus nutzen das moderne Flip-Modell (geringere Latenz, VRR/Auto-HDR möglich).",
                           "Windows 11 feature: DirectX 10/11 games in windowed/borderless mode use the modern flip model (lower latency, VRR/Auto HDR possible)."),
            Benefit = ("Geringere Eingabelatenz im rahmenlosen Fenstermodus.", "Lower input latency in borderless windowed mode."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Expected, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new SemicolonSettingAction("HKCU", DxKey, DxGlobal, "SwapEffectUpgradeEnable", "1")),
            Compatibility = c => c.Build >= 22621 ? Compat.Ok : Compat.No("Benötigt Windows 11 22H2 oder neuer.", "Requires Windows 11 22H2 or newer."),
            Recommend = _ => Recommendation.Yes(55, "Microsoft-Empfehlung für Fenster-Spiele.", "Microsoft recommendation for windowed games."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.vrropt", Category = TweakCategory.Fps, Group = win,
            Name = ("VRR-Optimierungen (G-Sync/FreeSync)", "Variable refresh rate optimizations"),
            Description = ("Erlaubt variable Bildwiederholrate auch für Spiele ohne native VRR-Unterstützung.", "Allows variable refresh rate for games without native VRR support."),
            Benefit = ("Weniger Tearing/Ruckeln auf VRR-Monitoren.", "Less tearing/stutter on VRR monitors."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new SemicolonSettingAction("HKCU", DxKey, DxGlobal, "VRROptimizeEnable", "1")),
            Compatibility = c => c.Build >= 18362 ? Compat.Ok : Compat.No("Benötigt Windows 10 1903+.", "Requires Windows 10 1903+."),
            Recommend = c => c.Hw.Displays.Any(d => d.MaxHz > 60) ? Recommendation.Opt(35, "Sinnvoll mit G-Sync/FreeSync-Monitor.", "Useful with a G-Sync/FreeSync monitor.") : Recommendation.Opt(10, "Nur mit VRR-Monitor wirksam.", "Only effective with a VRR monitor."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.mmcss", Category = TweakCategory.Fps, Group = sched,
            Name = ("MMCSS-Spielprofil priorisieren", "Prioritize the MMCSS game profile"),
            Description = ("Erhöht GPU-/CPU-Priorität der Windows-Multimedia-Aufgabe 'Games'. Wirkt nur für Spiele, die sich bei MMCSS registrieren.",
                           "Raises GPU/CPU priority of the Windows multimedia task 'Games'. Only affects games that register with MMCSS."),
            Benefit = ("Möglicherweise stabilere Frametimes - abhängig vom Spiel, nicht garantiert messbar.", "Possibly steadier frame times - game-dependent, not guaranteed measurable."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(
                Dw("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GPU Priority", 8),
                Dw("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority", 6),
                Sz("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Scheduling Category", "High"),
                Sz("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "SFIO Priority", "High")),
            Recommend = _ => Recommendation.Opt(30, "Unbedenklich, aber Effekt variiert.", "Harmless, but the effect varies."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.responsiveness", Category = TweakCategory.Fps, Group = sched,
            Name = ("CPU-Reserve für Hintergrund verringern", "Reduce CPU reserve for background tasks"),
            Description = ("SystemResponsiveness von 20 auf 10: Multimedia-Aufgaben (inkl. Spiele mit MMCSS) erhalten mehr CPU-Zeit.", "SystemResponsiveness from 20 to 10: multimedia tasks (incl. games with MMCSS) get more CPU time."),
            Benefit = ("Kleiner, situativer Effekt.", "Small, situational effect."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 10)),
            Recommend = _ => Recommendation.Opt(25, "Optional.", "Optional."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.prioritysep", Category = TweakCategory.Fps, Group = sched,
            Name = ("Vordergrund-Programm bevorzugen (Zeitscheiben)", "Favor the foreground program (time slices)"),
            Description = ("Win32PrioritySeparation = 0x26: kurze, variable Zeitscheiben mit maximalem Bonus für das aktive Fenster – also dein Spiel. Standard ist 0x2.",
                           "Win32PrioritySeparation = 0x26: short, variable quanta with maximum boost for the active window – your game. Default is 0x2."),
            Benefit = ("Hilft, wenn nebenbei Browser, Discord oder Streaming laufen. Ohne Hintergrundlast kaum Unterschied.", "Helps when a browser, Discord or streaming run alongside. Little difference without background load."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(Dw("HKLM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26)),
            Recommend = c => c.Hw.Threads <= 8 ? Recommendation.Opt(40, "Wenige CPU-Threads: Vordergrund-Bonus hilft eher.", "Few CPU threads: foreground boost helps more.") : Recommendation.Opt(25, "Optional.", "Optional."),
        };
        yield return new TweakDefinition
        {
            Id = "fps.fso.global", Category = TweakCategory.Fps, Group = win,
            Name = ("Vollbildoptimierungen global aus", "Disable fullscreen optimizations globally"),
            Description = ("Exklusives Vollbild wird nicht mehr in den optimierten Fenstermodus umgewandelt. Kann bei älteren DX9/DX11-Titeln helfen; bei modernen Spielen meist ohne Effekt. Pro Spiel besser unter SPIELE.",
                           "Exclusive fullscreen is no longer converted to optimized windowed mode. May help older DX9/DX11 titles; usually no effect on modern games. Per game is better (GAMES)."),
            Benefit = ("Nicht garantiert messbar; Alt-Tab und Overlays können langsamer werden.", "Not guaranteed measurable; Alt-Tab and overlays may get slower."),
            Risk = RiskLevel.Medium, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.Logoff,
            ActionsFactory = () => A(
                Dw("HKCU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2), Dw("HKCU", @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1),
                Dw("HKCU", @"System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", 1), Dw("HKCU", @"System\GameConfigStore", "GameDVR_FSEBehavior", 2)),
            Recommend = c => c.IsWin11 ? Recommendation.No("Unter Windows 11 meist kontraproduktiv - lieber 'Optimierungen für Fenster-Spiele'.", "On Windows 11 usually counterproductive - prefer windowed optimizations.")
                                       : Recommendation.Opt(15, "Nur bei Problemen mit älteren Spielen.", "Only for issues with older games."),
        };
        foreach (var d in ctx.Hw.Displays.Where(d => d.MaxHz > d.CurrentHz))
        {
            var dev = d.DeviceName; var max = d.MaxHz; var cur = d.CurrentHz;
            yield return new TweakDefinition
            {
                Id = "fps.refresh." + dev.Replace("\\", "").Replace(".", "").ToLowerInvariant(), Category = TweakCategory.Fps, Group = disp,
                Name = ($"Monitor auf {max} Hz stellen ({d.Width}x{d.Height})", $"Set monitor to {max} Hz ({d.Width}x{d.Height})"),
                Description = ($"Dein Monitor läuft mit {cur} Hz, unterstützt laut Treiber aber {max} Hz bei aktueller Auflösung. Der Modus wird vorher von Windows getestet.",
                               $"Your monitor runs at {cur} Hz but the driver reports {max} Hz at the current resolution. Windows tests the mode first."),
                Benefit = ($"Bis zu {max} sichtbare Bilder pro Sekunde statt {cur} - deutlich flüssigeres Bild und geringere Darstellungslatenz.", $"Up to {max} visible frames per second instead of {cur} - much smoother image and lower display latency."),
                Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable,
                ActionsFactory = () => A(new DisplayRefreshAction(dev, max)),
                Recommend = _ => Recommendation.Yes(90, $"Größter sichtbarer Gewinn: {cur} -> {max} Hz.", $"Biggest visible gain: {cur} -> {max} Hz."),
            };
        }
    }
}
