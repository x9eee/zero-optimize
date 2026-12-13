using Microsoft.Win32;
using ZeroOptimize.Analysis;
using ZeroOptimize.Network;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Tweaks.Catalog;

/// <summary>
/// Der Tweak-Katalog. Jeder Eintrag beschreibt ehrlich Nutzen, Risiko und Messbarkeit.
/// Pauschale "Wunder-Tweaks" (TCPNoDelay-Hacks, DisablePagingExecutive, Timer-Hacks usw.) sind bewusst NICHT enthalten - siehe docs/TWEAKS.md.
/// </summary>
public static partial class TweakCatalog
{
    internal static IReadOnlyList<TweakAction> A(params TweakAction[] a) => a;
    internal static RegistryValueAction Dw(string hive, string key, string name, int v) => new(hive, key, name, RegistryValueKind.DWord, v);
    internal static RegistryValueAction Sz(string hive, string key, string name, string v) => new(hive, key, name, RegistryValueKind.String, v);

    public static List<TweakDefinition> Build(SystemContext ctx)
    {
        var list = new List<TweakDefinition>();
        void Add(Func<SystemContext, IEnumerable<TweakDefinition>> f, string name)
        {
            try { list.AddRange(f(ctx)); } catch (Exception ex) { Log.Error($"Katalog-Teil {name} fehlgeschlagen", ex); }
        }
        Add(Wasd, "WASD");
        Add(NetworkTweaks, "NETWORK");
        Add(WindowsTweaks, "WINDOWS");
        Add(StartupTweaks, "AUTOSTART");
        Add(FpsTweaks, "FPS");
        Add(GameTweaks, "GAMES");
        return list;
    }

    // =====================================================================================  WASD
    private static IEnumerable<TweakDefinition> Wasd(SystemContext ctx)
    {
        var mouse = new LText("Maus", "Mouse");
        var kb = new LText("Tastatur", "Keyboard");
        var sys = new LText("Eingabe-System", "Input system");

        yield return new TweakDefinition
        {
            Id = "wasd.mouse.accel", Category = TweakCategory.Wasd, Group = mouse,
            Name = ("Mausbeschleunigung deaktivieren", "Disable mouse acceleration"),
            Description = ("Schaltet 'Zeigerbeschleunigung verbessern' aus. Die Zeigerbewegung hängt dann nur noch von der Strecke ab, nicht von der Geschwindigkeit.",
                           "Turns off 'Enhance pointer precision'. Pointer travel then depends only on distance, not on speed."),
            Benefit = ("Konsistentes Muskelgedächtnis beim Zielen. Kein FPS-Effekt.", "Consistent muscle memory when aiming. No FPS effect."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new MouseAccelAction()),
            Recommend = _ => Recommendation.Yes(80, "Empfohlen für Shooter und präzises Zielen.", "Recommended for shooters and precise aiming."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.mouse.speed", Category = TweakCategory.Wasd, Group = mouse,
            Name = ("Zeigergeschwindigkeit 1:1 (6/11)", "Pointer speed 1:1 (6/11)"),
            Description = ("Setzt die Windows-Zeigergeschwindigkeit auf die neutrale Stufe 10/20, bei der Windows Mausbewegungen nicht skaliert.",
                           "Sets the Windows pointer speed to the neutral step 10/20, where Windows does not scale mouse movement."),
            Benefit = ("Sensitivity wird nur noch per Maus-DPI und im Spiel gesteuert.", "Sensitivity is controlled only via mouse DPI and in game."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new SpiIntAction("mouseSpeed", 10)),
            Recommend = _ => Recommendation.Opt(40, "Optional - ändert das Desktop-Gefühl, passe ggf. die DPI an.", "Optional - changes desktop feel, adjust DPI if needed."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.kb.delay", Category = TweakCategory.Wasd, Group = kb,
            Name = ("Kürzeste Tastatur-Wiederholverzögerung", "Shortest keyboard repeat delay"),
            Description = ("Verkürzt die Wartezeit, bis eine gehaltene Taste wiederholt wird (Windows-Einstellung, sofort wirksam).",
                           "Shortens the wait before a held key starts repeating (Windows setting, applies instantly)."),
            Benefit = ("Schnellere Reaktion bei gehaltenen Tasten in Menüs und Chats.", "Faster response for held keys in menus and chat."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new SpiIntAction("kbDelay", 0)),
            Recommend = _ => Recommendation.Opt(35, "Optional.", "Optional."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.kb.rate", Category = TweakCategory.Wasd, Group = kb,
            Name = ("Maximale Tastatur-Wiederholrate", "Maximum keyboard repeat rate"),
            Description = ("Setzt die Zeichenwiederholrate auf den Höchstwert (31).", "Sets the character repeat rate to the maximum (31)."),
            Benefit = ("Gehaltene Tasten wiederholen schneller.", "Held keys repeat faster."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new SpiIntAction("kbSpeed", 31)),
            Recommend = _ => Recommendation.Opt(30, "Optional.", "Optional."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.access.sticky", Category = TweakCategory.Wasd, Group = sys,
            Name = ("Einrastfunktion-Kürzel (5x Shift) aus", "Disable Sticky Keys shortcut (5x Shift)"),
            Description = ("Verhindert, dass mehrfaches Drücken von Shift mitten im Spiel den Einrastfunktion-Dialog öffnet. Die Funktion selbst bleibt in den Einstellungen verfügbar.",
                           "Prevents repeated Shift presses from opening the Sticky Keys dialog mid-game. The feature itself stays available in Settings."),
            Benefit = ("Keine Unterbrechungen/Alt-Tab durch versehentliche Dialoge.", "No interruptions or alt-tabs from accidental dialogs."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new AccessKeysAction("sticky")),
            Recommend = _ => Recommendation.Yes(70, "Empfohlen für alle Spieler.", "Recommended for all gamers."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.access.filter", Category = TweakCategory.Wasd, Group = sys,
            Name = ("Anschlagverzögerung-Kürzel aus", "Disable Filter Keys shortcut"),
            Description = ("Deaktiviert das Tastenkürzel (rechte Shift-Taste 8 Sekunden), das die Anschlagverzögerung einschaltet.",
                           "Disables the shortcut (hold right Shift for 8 seconds) that turns on Filter Keys."),
            Benefit = ("Verhindert ungewollt verzögerte Tastenanschläge.", "Prevents unintentionally delayed keystrokes."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new AccessKeysAction("filter")),
            Recommend = _ => Recommendation.Yes(60, "Empfohlen.", "Recommended."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.access.toggle", Category = TweakCategory.Wasd, Group = sys,
            Name = ("Statusanzeige-Kürzel aus", "Disable Toggle Keys shortcut"),
            Description = ("Deaktiviert das NumLock-Kürzel (5 Sekunden halten) für die Statusanzeige-Töne.", "Disables the NumLock shortcut (hold 5 seconds) for Toggle Keys tones."),
            Benefit = ("Kein Dialog durch langes Halten von NumLock.", "No dialog from holding NumLock."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new AccessKeysAction("toggle")),
            Recommend = _ => Recommendation.Opt(40, "Optional.", "Optional."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.usb.suspend", Category = TweakCategory.Wasd, Group = sys,
            Name = ("USB-Energiesparmodus aus (Netzbetrieb)", "Disable USB selective suspend (AC power)"),
            Description = ("Windows darf USB-Anschlüsse im Netzbetrieb nicht mehr in den Energiesparmodus versetzen (Energieplan-Option, Akkubetrieb unverändert).",
                           "Windows may no longer suspend USB ports on AC power (power plan option; battery behavior unchanged)."),
            Benefit = ("Verhindert Aufwach-Verzögerungen und Aussetzer bei Maus, Tastatur, Headset und Controller.", "Prevents wake-up delays and dropouts on mouse, keyboard, headset and controller."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(new PowerSettingAction(PowerApi.SubUsb, PowerApi.UsbSelectiveSuspend, 0, null, "USB-Energiesparmodus (Netz) = aus", "USB selective suspend (AC) = off")),
            Recommend = c => c.IsDesktop ? Recommendation.Yes(55, "Empfohlen für Desktop-PCs.", "Recommended for desktop PCs.")
                                         : Recommendation.Opt(25, "Auf Laptops nur im Netzbetrieb wirksam.", "On laptops effective on AC power only."),
        };
        yield return new TweakDefinition
        {
            Id = "wasd.gamebar.nexus", Category = TweakCategory.Wasd, Group = sys,
            Name = ("Xbox-Taste öffnet keine Game Bar", "Xbox button does not open Game Bar"),
            Description = ("Die Guide-/Xbox-Taste am Controller öffnet nicht mehr die Xbox Game Bar über dem Spiel.", "The controller's Guide/Xbox button no longer opens the Xbox Game Bar over the game."),
            Benefit = ("Keine versehentlichen Overlays mit Controller.", "No accidental overlays with a controller."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKCU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0)),
            Recommend = _ => Recommendation.Opt(30, "Sinnvoll für Controller-Spieler.", "Useful for controller players."),
        };
    }

    // =====================================================================================  NETWORK
    private static IEnumerable<TweakDefinition> NetworkTweaks(SystemContext ctx)
    {
        var tcp = new LText("TCP/IP", "TCP/IP");
        var svc = new LText("Dienste & Bandbreite", "Services & bandwidth");
        var dnsG = new LText("DNS", "DNS");

        yield return new TweakDefinition
        {
            Id = "net.tcp.autotuning", Category = TweakCategory.Network, Group = tcp,
            Name = ("TCP-Autotuning auf Windows-Standard", "TCP auto-tuning to Windows default"),
            Description = ("Stellt das Empfangsfenster-Autotuning auf 'normal' (Windows-Standard). Wird nur benötigt, wenn ein früheres Tool es eingeschränkt hat - ein häufiger Grund für langsame Downloads.",
                           "Sets receive window auto-tuning to 'normal' (Windows default). Only needed if an earlier tool restricted it - a common cause of slow downloads."),
            Benefit = ("Volle Download-Geschwindigkeit bei hohen Bandbreiten. Kein Ping-Versprechen.", "Full download speed on high bandwidth links. No ping promises."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
            ActionsFactory = () => A(new TcpAutoTuningAction()),
            Recommend = _ => Recommendation.Yes(70, "Reparatur: ein Tool hat das Autotuning verändert.", "Repair: a tool modified auto-tuning."),
        };
        yield return new TweakDefinition
        {
            Id = "net.deliveryopt", Category = TweakCategory.Network, Group = svc,
            Name = ("Update-Übermittlung an andere PCs aus", "Disable update delivery to other PCs"),
            Description = ("Windows lädt Updates weiterhin herunter, teilt sie aber nicht mehr per Peer-to-Peer mit anderen PCs (Übermittlungsoptimierung = nur HTTP).",
                           "Windows still downloads updates but no longer shares them peer-to-peer with other PCs (Delivery Optimization = HTTP only)."),
            Benefit = ("Kein Upload von Update-Daten im Hintergrund, der Upload-Bandbreite und Ping belasten kann.", "No background upload of update data that can consume upload bandwidth and raise ping."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Expected,
            ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0)),
            Recommend = _ => Recommendation.Yes(50, "Empfohlen - Updates bleiben aktiv.", "Recommended - updates stay active."),
        };
        yield return new TweakDefinition
        {
            Id = "net.throttling", Category = TweakCategory.Network, Group = tcp,
            Name = ("Netzwerkdrosselung bei Multimedia aus", "Disable multimedia network throttling"),
            Description = ("Hebt die Begrenzung der Netzwerk-Paketverarbeitung auf, die Windows während Multimedia-Wiedergabe (MMCSS) aktiviert.",
                           "Removes the limit on network packet processing that Windows applies during multimedia playback (MMCSS)."),
            Benefit = ("Wirkt nur bei gleichzeitiger Medienwiedergabe (z. B. Musik/Stream beim Spielen). Nicht messbar garantiert.", "Only relevant with simultaneous media playback (e.g. music/stream while gaming). Not guaranteed measurable."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable,
            ActionsFactory = () => A(Dw("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF))),
            Recommend = _ => Recommendation.Opt(30, "Optional - geringer, situativer Effekt.", "Optional - small, situational effect."),
        };

        if (ctx.Hw.Adapters.Any(a => a.IsWifi && !a.IsVirtual))
            yield return new TweakDefinition
            {
                Id = "net.wifi.power", Category = TweakCategory.Network, Group = tcp,
                Name = ("WLAN-Energiesparen: Höchstleistung (Netzbetrieb)", "Wi-Fi power saving: maximum performance (AC)"),
                Description = ("Setzt die Energieplan-Option 'Drahtlosadapter-Einstellungen' im Netzbetrieb auf Höchstleistung.", "Sets the power plan option 'Wireless Adapter Settings' to maximum performance on AC power."),
                Benefit = ("Weniger Latenzspitzen durch WLAN-Schlafzyklen.", "Fewer latency spikes from Wi-Fi sleep cycles."),
                Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable,
                ActionsFactory = () => A(new PowerSettingAction(PowerApi.SubWireless, PowerApi.WirelessPowerSave, 0, null, "WLAN-Energiesparmodus (Netz) = Höchstleistung", "Wi-Fi power saving (AC) = maximum performance")),
                Recommend = c => c.UsesWifi ? Recommendation.Yes(60, "Du spielst über WLAN.", "You are gaming over Wi-Fi.") : Recommendation.Opt(20, "WLAN wird aktuell nicht genutzt.", "Wi-Fi is not currently in use."),
            };

        // DNS: nur empfehlen, wenn messbar schneller
        var primary = ctx.PrimaryAdapter;
        if (primary != null)
        {
            foreach (var (name, p1, p2) in NetworkAnalyzer.DnsProviders)
            {
                var prov = name;
                yield return new TweakDefinition
                {
                    Id = $"net.dns.{prov.ToLowerInvariant()}", Category = TweakCategory.Network, Group = dnsG,
                    Name = ($"DNS: {prov} für {primary.Name}", $"DNS: {prov} for {primary.Name}"),
                    Description = ($"Setzt {p1} / {p2} als DNS-Server des Adapters '{primary.Name}'. Rückgängig stellt die vorherige Konfiguration (auch DHCP) wieder her.",
                                   $"Sets {p1} / {p2} as DNS servers of adapter '{primary.Name}'. Revert restores the previous configuration (including DHCP)."),
                    Benefit = ("Schnellere Namensauflösung (Verbindungsaufbau, Downloads). Beeinflusst NICHT den Ping zum Spielserver.", "Faster name resolution (connection setup, downloads). Does NOT affect ping to game servers."),
                    Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable,
                    ActionsFactory = () => A(new DnsAction(primary.Id, primary.Name, $"{p1},{p2}", prov)),
                    Recommend = c =>
                    {
                        var b = c.DnsBench;
                        var mine = b?.Servers.FirstOrDefault(s => s.Server == p1);
                        var cur = b?.Current;
                        if (b == null || mine == null) return Recommendation.Opt(10, "Erst DNS-Messung ausführen (Netzwerk-Analyse).", "Run the DNS measurement first (network analysis).");
                        if (cur != null && mine.Failures < 2 && !double.IsNaN(cur.MedianMs) && mine.MedianMs < cur.MedianMs * 0.8 && cur.MedianMs - mine.MedianMs > 5 && b.Best?.Server == p1)
                            return Recommendation.Yes(45, $"Gemessen: {mine.MedianMs:0} ms statt {cur.MedianMs:0} ms.", $"Measured: {mine.MedianMs:0} ms instead of {cur.MedianMs:0} ms.");
                        return Recommendation.No($"Kein messbarer Vorteil ({mine.MedianMs:0} ms).", $"No measurable benefit ({mine.MedianMs:0} ms).");
                    },
                };
            }
        }

        // Adapter-spezifische Energiesparfunktionen - nur, was der Treiber wirklich anbietet
        foreach (var ad in ctx.ActiveAdapters)
        {
            var reg = NetworkAnalyzer.ReadAdapterRegistry(ad.Id);
            if (reg == null) continue;
            var key = reg.ClassKey;
            var adName = ad.Name;
            var group = new LText($"Adapter: {ad.Name}", $"Adapter: {ad.Name}");
            yield return new TweakDefinition
            {
                Id = $"net.adapter.{ad.Id}.pnp", Category = TweakCategory.Network, Group = group,
                Name = ($"Energieverwaltung aus: {adName}", $"Disable power management: {adName}"),
                Description = ("Windows darf den Netzwerkadapter nicht mehr zum Energiesparen abschalten (Geräte-Manager > Energieverwaltung). Wirksam nach Adapter-Neustart.",
                               "Windows may no longer turn off the network adapter to save power (Device Manager > Power Management). Effective after adapter restart."),
                Benefit = ("Verhindert Verbindungsabbrüche nach Leerlauf/Standby.", "Prevents connection drops after idle/standby."),
                Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.AdapterRestart,
                ActionsFactory = () => A(Dw("HKLM", key, "PnPCapabilities", 24)),
                Recommend = c => c.IsDesktop ? Recommendation.Yes(45, "Empfohlen für Desktop-PCs.", "Recommended for desktop PCs.") : Recommendation.Opt(20, "Auf Laptops Akkulaufzeit beachten.", "Mind battery life on laptops."),
            };
            foreach (var prop in reg.Properties.Where(p => NetworkAnalyzer.PowerSavingKeywords.Contains(p.Keyword, StringComparer.OrdinalIgnoreCase) && p.Options.ContainsKey("0")))
            {
                var kw = prop.Keyword; var disp = prop.DisplayName;
                yield return new TweakDefinition
                {
                    Id = $"net.adapter.{ad.Id}.{kw.TrimStart('*').ToLowerInvariant()}", Category = TweakCategory.Network, Group = group,
                    Name = ($"{disp}: {prop.Options["0"]}", $"{disp}: {prop.Options["0"]}"),
                    Description = ($"Treiberoption '{disp}' des Adapters '{adName}' auf '{prop.Options["0"]}'. Wird nur angeboten, weil dein Treiber diese Option bereitstellt. Wirksam nach Adapter-Neustart.",
                                   $"Driver option '{disp}' of adapter '{adName}' set to '{prop.Options["0"]}'. Offered only because your driver provides it. Effective after adapter restart."),
                    Benefit = ("Kein Energiespar-Umschalten der Verbindung (z. B. Energy Efficient Ethernet), stabilere Latenz.", "No power-saving link transitions (e.g. Energy Efficient Ethernet), steadier latency."),
                    Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.AdapterRestart,
                    ActionsFactory = () => A(Sz("HKLM", key, kw, "0")),
                    Recommend = c => !ad.IsWifi && c.IsDesktop ? Recommendation.Yes(40, "Desktop mit Kabelverbindung.", "Wired desktop connection.") : Recommendation.Opt(20, "Optional.", "Optional."),
                };
            }
            var im = reg.Properties.FirstOrDefault(p => p.Keyword.Equals("*InterruptModeration", StringComparison.OrdinalIgnoreCase) && p.Options.ContainsKey("0"));
            if (im != null && !ad.IsWifi)
                yield return new TweakDefinition
                {
                    Id = $"net.adapter.{ad.Id}.intmod", Category = TweakCategory.Network, Group = group,
                    Name = ($"Interrupt-Moderation aus: {adName}", $"Disable interrupt moderation: {adName}"),
                    Description = ("Der Adapter meldet jedes Paket sofort statt gebündelt. Etwas geringere Latenz, aber höhere CPU-Last bei viel Traffic.",
                                   "The adapter signals each packet immediately instead of batching. Slightly lower latency, but higher CPU load under heavy traffic."),
                    Benefit = ("Theoretisch geringere Paketlatenz im Mikrosekundenbereich.", "Theoretically lower packet latency in the microsecond range."),
                    Risk = RiskLevel.Medium, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.AdapterRestart,
                    ActionsFactory = () => A(Sz("HKLM", key, "*InterruptModeration", "0")),
                    Recommend = _ => Recommendation.Opt(15, "Nur für Enthusiasten, Effekt kaum spürbar.", "Enthusiasts only, effect barely noticeable."),
                };
        }
    }
}
