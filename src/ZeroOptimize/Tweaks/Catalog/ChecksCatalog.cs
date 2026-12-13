using ZeroOptimize.Analysis;
using ZeroOptimize.Games;
using ZeroOptimize.Monitoring;
using ZeroOptimize.Network;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Tweaks.Catalog;

public static partial class TweakCatalog
{
    private static DiagnosticCheck C(string id, TweakCategory cat, LText name, Func<SystemContext, Task<CheckResult>> run) => new() { Id = id, Category = cat, Name = name, Run = run };
    private static Task<CheckResult> R(CheckResult r) => Task.FromResult(r);

    public static List<DiagnosticCheck> BuildChecks(SystemContext ctx)
    {
        var l = new List<DiagnosticCheck>();

        // ---------- WASD ----------
        l.Add(C("chk.wasd.accel", TweakCategory.Wasd, ("Mausbeschleunigung", "Mouse acceleration"), _ =>
        {
            var s = new MouseAccelAction().Read();
            return R(s.Get("speed") == "0" ? CheckResult.Good("Aus - Rohbewegung wird 1:1 genutzt.", "Off - raw movement used 1:1.")
                                            : CheckResult.Warn("An - Zeigerbeschleunigung verändert dein Zielen je nach Geschwindigkeit.", "On - pointer acceleration alters aiming depending on speed."));
        }));
        l.Add(C("chk.wasd.polling", TweakCategory.Wasd, ("Maus-Pollingrate", "Mouse polling rate"), _ =>
            R(CheckResult.Info("Unter EXTRAS > CONTROLLER kannst du die echte Abfragerate deiner Maus und deines Controllers messen.", "Measure the real report rate of your mouse and controller under EXTRAS > CONTROLLER."))));

        // ---------- NETWORK ----------
        l.Add(C("chk.net.adapter", TweakCategory.Network, ("Aktive Verbindung", "Active connection"), c =>
        {
            var a = c.PrimaryAdapter;
            if (a == null) return R(CheckResult.Bad("Keine aktive Netzwerkverbindung mit Gateway gefunden.", "No active network connection with a gateway found."));
            var speed = a.SpeedMbps >= 1000 ? $"{a.SpeedMbps / 1000.0:0.#} Gbit/s" : $"{a.SpeedMbps} Mbit/s";
            if (!a.IsWifi && a.SpeedMbps > 0 && a.SpeedMbps < 1000)
                return R(CheckResult.Warn($"Ethernet nur mit {speed} verbunden - Kabel (mind. Cat5e) und Port prüfen.", $"Ethernet linked at only {speed} - check cable (Cat5e+) and port."));
            return R(CheckResult.Good($"{a.TypeName} '{a.Name}' ({a.Description}) - {speed}, IPv4 {a.Ipv4}.", $"{a.TypeName} '{a.Name}' ({a.Description}) - {speed}, IPv4 {a.Ipv4}."));
        }));
        if (ctx.UsesWifi)
            l.Add(C("chk.net.wifi", TweakCategory.Network, ("WLAN-Signal", "Wi-Fi signal"), _ => Task.Run(() =>
            {
                var s = NetworkAnalyzer.WifiSignal();
                if (s == null) return CheckResult.Info("Signalstärke nicht lesbar.", "Signal strength not readable.");
                return s >= 70 ? CheckResult.Good($"Signal {s} % - gut. Für niedrigsten Ping ist ein LAN-Kabel trotzdem besser.", $"Signal {s} % - good. A LAN cable is still better for lowest ping.")
                     : CheckResult.Warn($"Signal {s} % - schwach. Router näher stellen, 5-GHz-Band oder LAN-Kabel nutzen.", $"Signal {s} % - weak. Move closer to the router, use 5 GHz or a LAN cable.");
            })));
        l.Add(C("chk.net.latency", TweakCategory.Network, ("Latenz, Jitter, Paketverlust", "Latency, jitter, packet loss"), async c =>
        {
            var gw = c.PrimaryAdapter?.Gateway;
            var inet = await NetworkAnalyzer.PingAsync("1.1.1.1", 12);
            PingResult? local = string.IsNullOrEmpty(gw) ? null : await NetworkAnalyzer.PingAsync(gw, 8);
            var text = (local != null ? $"Router {local.AvgMs:0} ms (Jitter {local.JitterMs:0.0}) · " : "") + (inet.Ok ? $"Internet {inet.AvgMs:0} ms (Jitter {inet.JitterMs:0.0}), Verlust {inet.LossPct:0} %" : "Internet nicht erreichbar");
            var textEn = (local != null ? $"Router {local.AvgMs:0} ms (jitter {local.JitterMs:0.0}) · " : "") + (inet.Ok ? $"Internet {inet.AvgMs:0} ms (jitter {inet.JitterMs:0.0}), loss {inet.LossPct:0} %" : "Internet unreachable");
            if (!inet.Ok || inet.LossPct >= 5) return CheckResult.Bad(text, textEn);
            if ((local?.AvgMs ?? 0) > 5 && !c.UsesWifi) return CheckResult.Warn(text + " - ungewöhnlich hohe Router-Latenz per Kabel.", textEn + " - unusually high router latency over cable.");
            if (inet.JitterMs > 8) return CheckResult.Warn(text + " - hoher Jitter.", textEn + " - high jitter.");
            return CheckResult.Good(text, textEn);
        }));
        l.Add(C("chk.net.dns", TweakCategory.Network, ("DNS-Antwortzeiten (gemessen)", "DNS response times (measured)"), async c =>
        {
            var cur = c.PrimaryAdapter?.Dns ?? new List<string>();
            var b = await NetworkAnalyzer.BenchmarkDnsAsync(cur);
            c.DnsBench = b;
            SystemContext.NotifyUpdated();
            string Parts(bool de) => string.Join(" · ", b.Servers.Select(s => $"{(s.IsCurrent ? "★ " + (de ? "Aktuell" : "Current") : s.Name)} {s.Server}: {(double.IsNaN(s.MedianMs) ? "—" : s.MedianMs.ToString("0") + " ms")}"));
            var best = b.Best; var curR = b.Current;
            if (best != null && curR != null && !best.IsCurrent && best.MedianMs < curR.MedianMs * 0.8 && curR.MedianMs - best.MedianMs > 5)
                return CheckResult.Info(Parts(true) + $" → {best.Name} ist messbar schneller.", Parts(false) + $" → {best.Name} is measurably faster.");
            return CheckResult.Good(Parts(true) + " → dein aktueller DNS ist passend.", Parts(false) + " → your current DNS is fine.");
        }));
        l.Add(C("chk.net.mtu", TweakCategory.Network, ("MTU-Konfiguration", "MTU configuration"), async c =>
        {
            var a = c.PrimaryAdapter;
            var ifMtu = a == null ? null : NetworkAnalyzer.InterfaceMtu(a.Id);
            var path = await NetworkAnalyzer.PathMtuAsync();
            if (path == null) return CheckResult.Info($"Pfad-MTU nicht messbar (ICMP blockiert). Adapter-MTU: {ifMtu?.ToString() ?? "—"}.", $"Path MTU not measurable (ICMP blocked). Adapter MTU: {ifMtu?.ToString() ?? "—"}.");
            if (ifMtu.HasValue && ifMtu > path)
                return CheckResult.Warn($"Adapter-MTU {ifMtu} > Pfad-MTU {path} (z. B. PPPoE/DSL). Windows erkennt das meist automatisch; bei Verbindungsproblemen MTU im Router prüfen.",
                                        $"Adapter MTU {ifMtu} > path MTU {path} (e.g. PPPoE/DSL). Windows usually detects this; check router MTU if you see connection issues.");
            return CheckResult.Good($"Adapter-MTU {ifMtu?.ToString() ?? "—"}, Pfad-MTU {path} - passend, keine Änderung nötig.", $"Adapter MTU {ifMtu?.ToString() ?? "—"}, path MTU {path} - fine, no change needed.");
        }));
        l.Add(C("chk.net.services", TweakCategory.Network, ("Netzwerkdienste", "Network services"), _ => Task.Run(() =>
        {
            var s = NetworkAnalyzer.OptionalNetworkServicesRunning();
            return s.Count == 0 ? CheckResult.Good("Keine unnötigen Netzwerkdienste aktiv.", "No unnecessary network services running.")
                                : CheckResult.Info("Aktiv (meist harmlos, nur bei Bedarf deaktivieren): " + string.Join(", ", s), "Running (usually harmless, disable only if needed): " + string.Join(", ", s));
        })));

        // ---------- WINDOWS ----------
        l.Add(C("chk.win.version", TweakCategory.Windows, ("Windows-Version", "Windows version"), c =>
            R(CheckResult.Info($"{c.Hw.OsName} {c.Hw.OsVersion} (Build {c.Hw.OsBuild}.{c.Hw.OsUbr}), {c.Hw.OsEdition}", $"{c.Hw.OsName} {c.Hw.OsVersion} (build {c.Hw.OsBuild}.{c.Hw.OsUbr}), {c.Hw.OsEdition}"))));
        l.Add(C("chk.win.disk", TweakCategory.Windows, ("Speicherplatz", "Storage space"), c =>
        {
            var d = c.Hw.SystemDrive;
            if (d == null) return R(CheckResult.Info("Systemlaufwerk nicht ermittelbar.", "System drive not detected."));
            var t = $"{d.Letter} ({d.MediaName}): {Fmt.Bytes(d.Free)} frei von {Fmt.Bytes(d.Total)}";
            var te = $"{d.Letter} ({d.MediaName}): {Fmt.Bytes(d.Free)} free of {Fmt.Bytes(d.Total)}";
            return R(d.UsedPct > 90 ? CheckResult.Bad(t + " - kritisch voll. Temp-Bereinigung unten nutzen.", te + " - critically full. Use the temp cleanup below.")
                   : d.UsedPct > 80 ? CheckResult.Warn(t + " - wenig Platz.", te + " - low space.") : CheckResult.Good(t, te));
        }));
        l.Add(C("chk.win.pagefile", TweakCategory.Windows, ("Auslagerungsdatei", "Page file"), _ => Task.Run(() =>
        {
            try
            {
                using var s = new System.Management.ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem");
                foreach (var o in s.Get())
                    if (o["AutomaticManagedPagefile"] is bool b && b) return CheckResult.Good("Von Windows verwaltet - optimal.", "Managed by Windows - optimal.");
                using var p = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_PageFileUsage");
                return p.Get().Count == 0 ? CheckResult.Bad("Keine Auslagerungsdatei! Viele Spiele stürzen dann bei vollem RAM ab - 'Automatisch verwalten' wieder aktivieren.", "No page file! Many games crash when RAM is full - re-enable 'Automatically manage'.")
                                          : CheckResult.Info("Manuell konfiguriert. 'Automatisch verwalten' ist für die meisten Systeme die beste Wahl.", "Manually configured. 'Automatically manage' is best for most systems.");
            }
            catch { return CheckResult.Info("Nicht ermittelbar.", "Not available."); }
        })));
        l.Add(C("chk.win.drivers", TweakCategory.Windows, ("Treiberstatus (Geräte-Manager)", "Driver status (Device Manager)"), c =>
            R(c.Hw.DevicesWithErrors == 0 ? CheckResult.Good("Alle Geräte ohne Treiberfehler.", "All devices without driver errors.")
              : CheckResult.Warn($"{c.Hw.DevicesWithErrors} Gerät(e) mit Problemen: {string.Join(", ", c.Hw.DeviceErrorNames.Take(4))}", $"{c.Hw.DevicesWithErrors} device(s) with problems: {string.Join(", ", c.Hw.DeviceErrorNames.Take(4))}")
                  .With("Geräte-Manager öffnen", "Open Device Manager", () => Shell.OpenUrl("devmgmt.msc")))));
        l.Add(C("chk.win.power", TweakCategory.Windows, ("Aktiver Energieplan", "Active power plan"), c =>
        {
            var name = PowerApi.Name(PowerApi.Active());
            return R(CheckResult.Info($"{name}{(c.OnBattery ? " (Akkubetrieb!)" : "")}", $"{name}{(c.OnBattery ? " (on battery!)" : "")}"));
        }));

        // ---------- FPS ----------
        l.Add(C("chk.fps.gpu", TweakCategory.Fps, ("Grafikkarte & Treiber", "Graphics card & driver"), c =>
        {
            var g = c.Gpu;
            if (g == null) return R(CheckResult.Bad("Keine Grafikkarte erkannt.", "No graphics card detected."));
            var age = g.DriverAgeDays;
            var t = $"{g.Name} · {Fmt.Bytes(g.VramBytes)} VRAM · Treiber {g.DriverVersion}{(g.DriverDate.HasValue ? $" vom {g.DriverDate:dd.MM.yyyy}" : "")}";
            var te = $"{g.Name} · {Fmt.Bytes(g.VramBytes)} VRAM · driver {g.DriverVersion}{(g.DriverDate.HasValue ? $" from {g.DriverDate:yyyy-MM-dd}" : "")}";
            var url = g.Vendor switch { GpuVendor.Nvidia => "https://www.nvidia.com/Download/index.aspx", GpuVendor.Amd => "https://www.amd.com/en/support/download/drivers.html", _ => "https://www.intel.com/content/www/us/en/support/detect.html" };
            if (age > 180) return R(CheckResult.Warn(t + $" - Treiber ist {age} Tage alt. Neue Treiber bringen oft Spiel-Optimierungen.", te + $" - driver is {age} days old. New drivers often include game optimizations.")
                                    .With("Treiberseite öffnen", "Open driver page", () => Shell.OpenUrl(url)));
            return R(CheckResult.Good(t, te));
        }));
        if (ctx.HasDedicatedGpu)
            l.Add(C("chk.fps.monitorport", TweakCategory.Fps, ("Monitor-Anschluss", "Monitor connection"), c =>
            {
                var prim = c.Hw.Displays.FirstOrDefault(d => d.IsPrimary);
                var igpu = c.Hw.Gpus.FirstOrDefault(g => g.IsIntegrated);
                if (prim != null && igpu != null && prim.Adapter.Equals(igpu.Name, StringComparison.OrdinalIgnoreCase))
                    return R(CheckResult.Bad($"Dein Hauptmonitor hängt an der Mainboard-Grafik ({igpu.Name})! Schließe ihn an die Grafikkarte ({c.Gpu?.Name}) an - sonst verlierst du massiv Leistung.",
                                             $"Your main monitor is connected to the motherboard graphics ({igpu.Name})! Plug it into the graphics card ({c.Gpu?.Name}) - otherwise you lose a lot of performance."));
                return R(CheckResult.Good($"Hauptmonitor an {prim?.Adapter ?? "—"}.", $"Main monitor on {prim?.Adapter ?? "—"}."));
            }));
        l.Add(C("chk.fps.refresh", TweakCategory.Fps, ("Bildwiederholrate", "Refresh rate"), c =>
        {
            var parts = c.Hw.Displays.Select(d => $"{d.Width}x{d.Height} @ {d.CurrentHz} Hz (max {d.MaxHz} Hz)").ToList();
            var low = c.Hw.Displays.Where(d => d.MaxHz > d.CurrentHz).ToList();
            return R(low.Count > 0 ? CheckResult.Warn(string.Join(" · ", parts) + " - nicht auf Maximum! Tweak unten anwenden.", string.Join(" · ", parts) + " - not at maximum! Apply the tweak below.")
                                   : CheckResult.Good(string.Join(" · ", parts), string.Join(" · ", parts)));
        }));
        l.Add(C("chk.fps.ram", TweakCategory.Fps, ("Arbeitsspeicher-Takt", "Memory speed"), c =>
        {
            var sp = c.Hw.RamSpeed; var type = c.Hw.RamType;
            if (sp <= 0) return R(CheckResult.Info("RAM-Takt nicht auslesbar.", "RAM speed not readable."));
            var t = $"{Fmt.Bytes(c.Hw.RamTotal)} {type} @ {sp} MT/s, {c.Hw.RamModules.Count} Modul(e)";
            var te = $"{Fmt.Bytes(c.Hw.RamTotal)} {type} @ {sp} MT/s, {c.Hw.RamModules.Count} module(s)";
            var jedec = (type == "DDR4" && sp <= 2400) || (type == "DDR5" && sp <= 4800);
            if (jedec) return R(CheckResult.Warn(t + " - vermutlich Standardtakt. Prüfe XMP/EXPO im BIOS (ZERO ändert keine BIOS-Einstellungen).", te + " - likely default speed. Check XMP/EXPO in BIOS (ZERO never changes BIOS settings)."));
            if (c.Hw.RamModules.Count == 1) return R(CheckResult.Warn(t + " - Single-Channel: ein zweites Modul verdoppelt die Speicherbandbreite.", te + " - single channel: a second module doubles memory bandwidth."));
            return R(CheckResult.Good(t, te));
        }));
        if (ctx.HasNvidia)
            l.Add(C("chk.fps.nvidia", TweakCategory.Fps, ("NVIDIA-Konfiguration", "NVIDIA configuration"), _ =>
                R(CheckResult.Info("Empfehlung: im Spiel NVIDIA Reflex 'An + Boost'; in der NVIDIA App/Systemsteuerung pro Spiel 'Energieverwaltung: Maximale Leistung bevorzugen'. Treiberprofile werden von ZERO nicht verändert.",
                                   "Recommendation: in game use NVIDIA Reflex 'On + Boost'; in NVIDIA App/Control Panel set 'Power management: Prefer maximum performance' per game. ZERO does not modify driver profiles.")
                  .With("NVIDIA-Systemsteuerung", "NVIDIA Control Panel", () => Shell.OpenUrl("shell:AppsFolder\\NVIDIACorp.NVIDIAControlPanel_56jybvy8sckqj!NVIDIACorp.NVIDIAControlPanel")))));
        if (ctx.HasAmdGpu)
            l.Add(C("chk.fps.amd", TweakCategory.Fps, ("AMD-Konfiguration", "AMD configuration"), _ =>
                R(CheckResult.Info("Empfehlung: in AMD Software 'Radeon Anti-Lag' für Shooter aktivieren, 'Radeon Chill' für maximale FPS deaktivieren. Treiberprofile werden von ZERO nicht verändert.",
                                   "Recommendation: in AMD Software enable 'Radeon Anti-Lag' for shooters, disable 'Radeon Chill' for maximum FPS. ZERO does not modify driver profiles.")
                  .With("AMD Software öffnen", "Open AMD Software", () => Shell.OpenUrl(@"C:\Program Files\AMD\CNext\CNext\RadeonSoftware.exe")))));

        // ---------- Spiele ----------
        var hz = MaxHz(ctx);
        l.Add(C("chk.fn.config", TweakCategory.Fortnite, ("Fortnite-Konfiguration", "Fortnite configuration"), _ => Task.Run(() =>
        {
            var v = GameConfigs.ReadFortnite(hz);
            if (v.Count == 0) return CheckResult.Info("Keine GameUserSettings.ini gefunden. Starte Fortnite einmal.", "No GameUserSettings.ini found. Launch Fortnite once.");
            var t = string.Join(" · ", v.Select(x => $"{x.Label}: {x.Value}"));
            return v.Any(x => !x.Ok) ? CheckResult.Warn(t, t) : CheckResult.Good(t, t);
        })));
        l.Add(C("chk.val.config", TweakCategory.Valorant, ("VALORANT-Konfiguration (nur lesen)", "VALORANT configuration (read-only)"), _ => Task.Run(() =>
        {
            var v = GameConfigs.ReadValorant(hz);
            if (v.Count == 0) return CheckResult.Info("Keine lokale VALORANT-Konfiguration gefunden.", "No local VALORANT configuration found.");
            var t = string.Join(" · ", v.Select(x => $"{x.Label}: {x.Value}"));
            return CheckResult.Info(t + " — Einstellungen bitte im Spiel ändern (Cloud-Sync, Vanguard).", t + " — change settings in game (cloud sync, Vanguard).");
        })));
        l.Add(C("chk.val.tips", TweakCategory.Valorant, ("Empfohlene Spieleinstellungen", "Recommended in-game settings"), c =>
        {
            var tier = c.Gpu?.Tier ?? 1;
            return R(CheckResult.Info(
                $"Anzeigemodus Vollbild · Multithreaded Rendering An · NVIDIA Reflex An+Boost · FPS-Limit aus oder > {hz} · Materialien/Texturen {(tier <= 2 ? "Niedrig" : "Mittel")} · Details/UI Niedrig · Vignette, VSync, Kantenglättung aus · Klarheit verbessern An.",
                $"Display mode fullscreen · Multithreaded rendering on · NVIDIA Reflex On+Boost · FPS cap off or > {hz} · Materials/Textures {(tier <= 2 ? "Low" : "Medium")} · Detail/UI low · Vignette, VSync, AA off · Improve clarity on."));
        }));
        l.Add(C("chk.val.vanguard", TweakCategory.Valorant, ("Anti-Cheat", "Anti-cheat"), _ => Task.Run(() =>
        {
            var has = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\vgc") != null;
            return has ? CheckResult.Good("Riot Vanguard installiert. ZERO greift weder in VALORANT noch in Vanguard ein.", "Riot Vanguard installed. ZERO never touches VALORANT or Vanguard.")
                       : CheckResult.Info("Riot Vanguard nicht gefunden (wird für VALORANT benötigt).", "Riot Vanguard not found (required for VALORANT).");
        })));
        l.Add(C("chk.val.network", TweakCategory.Valorant, ("Netzwerkdiagnose", "Network diagnosis"), async c =>
        {
            var p = await NetworkAnalyzer.PingAsync("1.1.1.1", 15);
            var t = p.Ok ? $"Internet-Latenz {p.AvgMs:0} ms, Jitter {p.JitterMs:0.0} ms, Verlust {p.LossPct:0} %. Der Ping zum Riot-Server ist nur im Spiel messbar (Netzwerk-Statistiken einblenden)." : "Internet nicht erreichbar.";
            var te = p.Ok ? $"Internet latency {p.AvgMs:0} ms, jitter {p.JitterMs:0.0} ms, loss {p.LossPct:0} %. Ping to Riot servers is only measurable in game (enable network stats)." : "Internet unreachable.";
            return p.Ok && p.LossPct < 2 && p.JitterMs < 8 ? CheckResult.Good(t, te) : CheckResult.Warn(t, te);
        }));
        l.Add(C("chk.val.background", TweakCategory.Valorant, ("Hintergrundprozesse", "Background processes"), _ => Task.Run(() =>
        {
            var heavy = ProcessMonitor.Sample().Where(p => !p.Protected && p.Status != ProcStatus.System && p.RamBytes > 300L * 1024 * 1024)
                .GroupBy(p => p.Name).Select(g => (g.Key, ram: g.Sum(x => x.RamBytes))).OrderByDescending(x => x.ram).Take(5).ToList();
            if (heavy.Count == 0) return CheckResult.Good("Keine großen Hintergrund-Apps aktiv.", "No large background apps running.");
            var t = string.Join(", ", heavy.Select(h => $"{h.Key} ({Fmt.Bytes(h.ram)})"));
            return CheckResult.Info("Speicherintensive Apps: " + t + ". Der ZERO GAME MODE kann freigegebene Apps beim Spielstart schließen.", "Memory-heavy apps: " + t + ". ZERO GAME MODE can close approved apps when the game starts.");
        })));
        l.Add(C("chk.gta.config", TweakCategory.Gta, ("GTA-V-Einstellungen", "GTA V settings"), c => Task.Run(() =>
        {
            var files = GameConfigs.GtaSettingsFiles().ToList();
            if (files.Count == 0) return CheckResult.Info("Keine settings.xml gefunden (Dokumente\\Rockstar Games). Spiel einmal starten.", "No settings.xml found (Documents\\Rockstar Games). Launch the game once.");
            var gta = c.Games.FirstOrDefault(g => g.Known?.Id == "gta5");
            var onHdd = gta != null && c.Hw.Drives.FirstOrDefault(d => gta.InstallDir.StartsWith(d.Letter, StringComparison.OrdinalIgnoreCase))?.Media == DriveMedia.Hdd;
            var parts = new List<string>();
            var bad = false;
            foreach (var (ed, f) in files)
            {
                var v = GameConfigs.ReadGta(f, hz, (c.Gpu?.VramBytes ?? 0) / 1073741824.0, onHdd);
                bad |= v.Any(x => !x.Ok);
                parts.Add($"[{ed}] " + string.Join(" · ", v.Select(x => $"{x.Label}: {x.Value}")));
            }
            var drive = gta == null ? "" : onHdd ? " · Installiert auf HDD (Streaming-Ruckler möglich)" : " · Installiert auf SSD";
            var t = string.Join("  ", parts) + drive;
            return bad ? CheckResult.Warn(t, t) : CheckResult.Good(t, t);
        })));
        return l;
    }
}
