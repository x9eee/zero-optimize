using System.Globalization;
using ZeroOptimize.Analysis;
using ZeroOptimize.Games;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Tweaks.Catalog;

public static partial class TweakCatalog
{
    private static int MaxHz(SystemContext c) => Math.Max(60, c.Hw.Displays.Where(d => d.IsPrimary).Select(d => d.MaxHz).DefaultIfEmpty(c.Hw.Displays.Select(d => d.MaxHz).DefaultIfEmpty(60).Max()).First());

    /// <summary>Spielbezogene Systemtweaks: GPU-Praeferenz, Vollbildoptimierungen, CPU-Prioritaet (nur ohne Anti-Cheat).</summary>
    public static IEnumerable<TweakDefinition> PerGameTweaks(GameInfo g, TweakCategory cat)
    {
        if (string.IsNullOrEmpty(g.ExePath)) yield break;
        var exe = g.ExePath; var key = g.Key; var name = g.Name;
        var group = new LText($"Profil: {name}", $"Profile: {name}");
        // GPU-Praeferenz nur anbieten, wenn wirklich zwei GPUs vorhanden sind - sonst waere der Eintrag wirkungslos.
        if (SystemContext.Current?.HasHybridGpu ?? true)
        yield return new TweakDefinition
        {
            Id = $"game:{key}:gpupref", Category = cat, Group = group, GameKey = key,
            Name = ($"{name}: Hochleistungs-GPU erzwingen", $"{name}: force high-performance GPU"),
            Description = ($"Windows-Grafikeinstellung für {Path.GetFileName(exe)}: 'Hohe Leistung'. Wichtig bei Systemen mit integrierter UND dedizierter Grafik.",
                           $"Windows graphics setting for {Path.GetFileName(exe)}: 'High performance'. Important on systems with integrated AND dedicated graphics."),
            Benefit = ("Verhindert, dass das Spiel versehentlich auf der schwächeren integrierten GPU läuft.", "Prevents the game from accidentally running on the weaker integrated GPU."),
            Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new SemicolonSettingAction("HKCU", DxKey, exe, "GpuPreference", "2")),
            Compatibility = c => c.HasHybridGpu ? Compat.Ok : Compat.Limited("Nur eine GPU erkannt - Einstellung hat keinen Effekt.", "Only one GPU detected - setting has no effect."),
            Recommend = c => c.HasHybridGpu ? Recommendation.Yes(80, "Integrierte + dedizierte GPU erkannt.", "Integrated + dedicated GPU detected.") : Recommendation.No("Nicht nötig mit nur einer GPU.", "Not needed with a single GPU."),
        };
        yield return new TweakDefinition
        {
            Id = $"game:{key}:fso", Category = cat, Group = group, GameKey = key,
            Name = ($"{name}: Vollbildoptimierungen aus", $"{name}: disable fullscreen optimizations"),
            Description = ($"Kompatibilitätsoption für {Path.GetFileName(exe)} (wie Rechtsklick > Eigenschaften > Kompatibilität). Wirkt nur im exklusiven Vollbild.",
                           $"Compatibility option for {Path.GetFileName(exe)} (like right-click > Properties > Compatibility). Only affects exclusive fullscreen."),
            Benefit = ("Bei manchen Titeln geringere Latenz/bessere Frametimes; oft neutral. Mit Benchmark prüfen.", "Lower latency/better frame times in some titles; often neutral. Verify with a benchmark."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.NotMeasurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new TokenListAction("HKCU", @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", exe, "DISABLEDXMAXIMIZEDWINDOWEDMODE")),
            Recommend = c => c.IsWin11 ? Recommendation.Opt(15, "Unter Windows 11 meist ohne Vorteil.", "Usually no benefit on Windows 11.") : Recommendation.Opt(25, "Optional, Effekt variiert.", "Optional, effect varies."),
        };
        if (!g.HasAntiCheat)
            yield return new TweakDefinition
            {
                Id = $"game:{key}:priority", Category = cat, Group = group, GameKey = key,
                Name = ($"{name}: CPU-Priorität 'Hoch'", $"{name}: CPU priority 'High'"),
                Description = ($"Windows startet {Path.GetFileName(exe)} immer mit hoher CPU-Priorität (Image File Execution Options/PerfOptions). Nur für Spiele ohne Anti-Cheat angeboten.",
                               $"Windows always starts {Path.GetFileName(exe)} with high CPU priority (Image File Execution Options/PerfOptions). Offered only for games without anti-cheat."),
                Benefit = ("Hilft bei Hintergrundlast (Streaming, Browser). Kann Hintergrund-Apps ausbremsen.", "Helps under background load (streaming, browser). May slow down background apps."),
                Risk = RiskLevel.Medium, Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                ActionsFactory = () => A(Dw("HKLM", $@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{Path.GetFileName(exe)}\PerfOptions", "CpuPriorityClass", 3)),
                Recommend = c => c.Hw.Threads <= 8 ? Recommendation.Opt(35, "Wenige CPU-Threads: Priorität kann helfen.", "Few CPU threads: priority can help.") : Recommendation.Opt(20, "Viele Kerne: meist kein Effekt.", "Many cores: usually no effect."),
            };
    }

    private static IEnumerable<TweakDefinition> GameTweaks(SystemContext ctx)
    {
        var hz = MaxHz(ctx);
        var vramGb = (ctx.Gpu?.VramBytes ?? 0) / 1024.0 / 1024 / 1024;
        var tier = ctx.Gpu?.Tier ?? 1;

        // ---------------- MINECRAFT (Java) ----------------
        // Es werden nur Schluessel angeboten, die in DEINER options.txt existieren und den erwarteten Typ haben (versionssicher).
        var mc = ctx.Games.FirstOrDefault(g => g.Known?.Id == "minecraft");
        var mcFile = GameConfigs.MinecraftOptions;
        if (File.Exists(mcFile))
        {
            var mcLines = File.ReadAllLines(mcFile);
            string? McGet(string k) => KeyValueLineAction.Get(mcLines, k, ":");
            var mcGroup = new LText("Minecraft-Konfiguration (Java)", "Minecraft configuration (Java)");
            LText? McRunning() => GameConfigs.IsRunning("javaw.exe") ? new LText("Minecraft (Java) läuft – bitte zuerst beenden, sonst überschreibt das Spiel die Datei.", "Minecraft (Java) is running – close it first, otherwise the game overwrites the file.") : null;
            var mcKey = mc?.Key ?? "minecraft";
            bool IsBool(string? v) => v is "true" or "false";
            if (IsBool(McGet("enableVsync")))
                yield return new TweakDefinition
                {
                    Id = "minecraft.vsync", Category = TweakCategory.OtherGame, Group = mcGroup, GameKey = mcKey,
                    Name = ("Minecraft: VSync aus", "Minecraft: VSync off"),
                    Description = ("options.txt: enableVsync:false. Die Bildrate wird nicht mehr an die Monitorfrequenz gebunden.", "options.txt: enableVsync:false. The frame rate is no longer tied to the monitor refresh rate."),
                    Benefit = ("Geringere Eingabeverzögerung; mit FPS-Limit kombinieren.", "Lower input lag; combine with an FPS limit."),
                    Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new KeyValueLineAction(mcFile, "enableVsync", "false")), Precondition = McRunning,
                    Recommend = _ => Recommendation.Yes(55, "Weniger Input-Lag.", "Less input lag."),
                };
            if (int.TryParse(McGet("maxFps"), out _))
            {
                var mcFps = Math.Min(hz <= 60 ? 120 : hz, 250).ToString(CultureInfo.InvariantCulture);
                yield return new TweakDefinition
                {
                    Id = "minecraft.maxfps", Category = TweakCategory.OtherGame, Group = mcGroup, GameKey = mcKey,
                    Name = ($"Minecraft: FPS-Limit {mcFps}", $"Minecraft: frame limit {mcFps}"),
                    Description = ($"options.txt: maxFps:{mcFps} (passend zu deinem {hz}-Hz-Monitor).", $"options.txt: maxFps:{mcFps} (matching your {hz} Hz monitor)."),
                    Benefit = ("Volle Monitorfrequenz statt Standard-Limit, ohne die GPU unnötig auszulasten.", "Full monitor refresh rate instead of the default cap, without overloading the GPU."),
                    Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new KeyValueLineAction(mcFile, "maxFps", mcFps)), Precondition = McRunning,
                    Recommend = _ => Recommendation.Yes(50, "Nutzt deinen Monitor voll aus.", "Uses your monitor fully."),
                };
            }
            if (IsBool(McGet("entityShadows")))
                yield return new TweakDefinition
                {
                    Id = "minecraft.shadows", Category = TweakCategory.OtherGame, Group = mcGroup, GameKey = mcKey,
                    Name = ("Minecraft: Objektschatten aus", "Minecraft: entity shadows off"),
                    Description = ("options.txt: entityShadows:false.", "options.txt: entityShadows:false."),
                    Benefit = ("Mehr FPS bei vielen Mobs/Spielern, kaum sichtbarer Unterschied.", "More FPS with many mobs/players, barely visible difference."),
                    Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new KeyValueLineAction(mcFile, "entityShadows", "false")), Precondition = McRunning,
                    Recommend = c => (c.Gpu?.Tier ?? 1) <= 1 ? Recommendation.Yes(45, "Schwächere GPU erkannt.", "Weaker GPU detected.") : Recommendation.Opt(25, "Optional.", "Optional."),
                };
            if (int.TryParse(McGet("biomeBlendRadius"), out var bb) && bb > 0)
                yield return new TweakDefinition
                {
                    Id = "minecraft.biomeblend", Category = TweakCategory.OtherGame, Group = mcGroup, GameKey = mcKey,
                    Name = ("Minecraft: Biom-Übergänge aus", "Minecraft: biome blend off"),
                    Description = ("options.txt: biomeBlendRadius:0. Farbübergänge zwischen Biomen werden nicht mehr weichgezeichnet.", "options.txt: biomeBlendRadius:0. Color transitions between biomes are no longer smoothed."),
                    Benefit = ("Schnelleres Laden neuer Chunks, weniger Ruckler beim Fliegen/Reisen.", "Faster loading of new chunks, fewer stutters while flying/travelling."),
                    Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new KeyValueLineAction(mcFile, "biomeBlendRadius", "0")), Precondition = McRunning,
                    Recommend = _ => Recommendation.Opt(35, "Spürbar beim Erkunden.", "Noticeable while exploring."),
                };
            if (int.TryParse(McGet("renderDistance"), out var rd) && rd > 12)
                yield return new TweakDefinition
                {
                    Id = "minecraft.renderdistance", Category = TweakCategory.OtherGame, Group = mcGroup, GameKey = mcKey,
                    Name = ($"Minecraft: Sichtweite {rd} → 12 Chunks", $"Minecraft: render distance {rd} → 12 chunks"),
                    Description = ("options.txt: renderDistance:12. Halbiert grob die Zahl der zu zeichnenden Chunks gegenüber 16+.", "options.txt: renderDistance:12. Roughly halves the chunks to render compared to 16+."),
                    Benefit = ("Der größte FPS-Hebel in Minecraft, aber sichtbar geringere Weitsicht.", "The biggest FPS lever in Minecraft, but visibly shorter view distance."),
                    Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new KeyValueLineAction(mcFile, "renderDistance", "12")), Precondition = McRunning,
                    Recommend = c => (c.Gpu?.Tier ?? 1) <= 1 ? Recommendation.Yes(50, "Schwächere GPU: deutlich mehr FPS.", "Weaker GPU: much more FPS.") : Recommendation.Opt(25, "Nur wenn dir FPS wichtiger als Weitsicht sind.", "Only if FPS matter more than view distance."),
                };
        }

        // ---------------- COUNTER-STRIKE 2 ----------------
        var cs = ctx.Games.FirstOrDefault(g => g.Known?.Id == "cs2");
        if (cs != null && GameConfigs.Cs2VideoConfig() is { } csFile)
        {
            var csLines = File.ReadAllLines(csFile);
            var csGroup = new LText("Counter-Strike 2 – Videoeinstellungen", "Counter-Strike 2 – video settings");
            LText? CsRunning() => GameConfigs.IsRunning("cs2.exe") ? new LText("CS2 läuft – bitte zuerst beenden (das Spiel überschreibt sonst cs2_video.txt).", "CS2 is running – close it first (it would overwrite cs2_video.txt).") : null;
            if (QuotedKvAction.Get(csLines, "setting.mat_vsync") is { } vs && vs != "0")
                yield return new TweakDefinition
                {
                    Id = "cs2.vsync", Category = TweakCategory.OtherGame, Group = csGroup, GameKey = cs.Key,
                    Name = ("CS2: VSync aus", "CS2: VSync off"),
                    Description = ("cs2_video.txt: \"setting.mat_vsync\" = \"0\". Valve-Konfiguration, kein Eingriff ins Spiel – VAC-unbedenklich.", "cs2_video.txt: \"setting.mat_vsync\" = \"0\". Valve config file, no game modification – VAC-safe."),
                    Benefit = ("Deutlich weniger Eingabeverzögerung – Standard bei kompetitiven Spielern.", "Much lower input lag – standard among competitive players."),
                    Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new QuotedKvAction(csFile, "setting.mat_vsync", "0")), Precondition = CsRunning,
                    Recommend = _ => Recommendation.Yes(65, "Kompetitiv: VSync kostet Reaktionszeit.", "Competitive: VSync costs reaction time."),
                };
            if (ctx.Gpu?.Vendor == Monitoring.GpuVendor.Nvidia && QuotedKvAction.Get(csLines, "setting.r_low_latency") is { } ll && ll == "0")
                yield return new TweakDefinition
                {
                    Id = "cs2.reflex", Category = TweakCategory.OtherGame, Group = csGroup, GameKey = cs.Key,
                    Name = ("CS2: NVIDIA Reflex an", "CS2: NVIDIA Reflex on"),
                    Description = ("cs2_video.txt: \"setting.r_low_latency\" = \"1\" (NVIDIA Reflex Low Latency).", "cs2_video.txt: \"setting.r_low_latency\" = \"1\" (NVIDIA Reflex Low Latency)."),
                    Benefit = ("Kürzere System-Latenz, besonders wenn die GPU voll ausgelastet ist.", "Shorter system latency, especially when the GPU is fully loaded."),
                    Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new QuotedKvAction(csFile, "setting.r_low_latency", "1")), Precondition = CsRunning,
                    Recommend = _ => Recommendation.Yes(55, "NVIDIA-GPU erkannt.", "NVIDIA GPU detected."),
                };
        }

        // ---------------- FORTNITE ----------------
        var fn = ctx.Games.FirstOrDefault(g => g.Known?.Id == "fortnite");
        var fnIni = GameConfigs.FortniteIni;
        var fnGroup = new LText("Fortnite-Konfiguration", "Fortnite configuration");
        Compat FnCompat(SystemContext _) => File.Exists(fnIni) ? Compat.Ok : Compat.No("Fortnite-Konfiguration nicht gefunden - Spiel einmal starten.", "Fortnite config not found - launch the game once.");
        LText? FnRunning() => GameConfigs.IsRunning("FortniteClient-Win64-Shipping.exe") ? new LText("Fortnite läuft - bitte zuerst beenden (das Spiel überschreibt sonst die Datei).", "Fortnite is running - close it first (it would overwrite the file).") : null;
        const string S = GameConfigs.FortniteSection;
        var fps = hz.ToString("0.000000", CultureInfo.InvariantCulture);

        yield return new TweakDefinition
        {
            Id = "fortnite.fpslimit", Category = TweakCategory.Fortnite, Group = fnGroup, GameKey = fn?.Key,
            Name = ($"FPS-Limit = {hz} (Monitor-Maximum)", $"Frame limit = {hz} (monitor maximum)"),
            Description = ($"Setzt FrameRateLimit in der GameUserSettings.ini auf die maximale Bildwiederholrate deines Monitors ({hz} Hz).", $"Sets FrameRateLimit in GameUserSettings.ini to your monitor's maximum refresh rate ({hz} Hz)."),
            Benefit = ("Gleichmäßigere Frametimes, weniger Hitze. Wer maximale FPS will, lässt das Limit offen.", "More even frame times, less heat. For maximum FPS, leave the limit open."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new IniValueAction(fnIni, S, "FrameRateLimit", fps)),
            Compatibility = FnCompat, Precondition = FnRunning,
            Recommend = _ =>
            {
                var cur = File.Exists(fnIni) ? IniFile.Get(File.ReadAllLines(fnIni), S, "FrameRateLimit") : null;
                return double.TryParse(cur, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 && v < hz
                    ? Recommendation.Yes(85, $"Aktuell auf {v:0} FPS begrenzt - unter deinem {hz}-Hz-Monitor.", $"Currently capped at {v:0} FPS - below your {hz} Hz monitor.")
                    : Recommendation.Opt(40, "Optional.", "Optional.");
            },
        };
        yield return new TweakDefinition
        {
            Id = "fortnite.vsync", Category = TweakCategory.Fortnite, Group = fnGroup, GameKey = fn?.Key,
            Name = ("VSync aus", "VSync off"), Description = ("bUseVSync=False in der GameUserSettings.ini.", "bUseVSync=False in GameUserSettings.ini."),
            Benefit = ("Deutlich geringere Eingabelatenz.", "Significantly lower input latency."),
            Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new IniValueAction(fnIni, S, "bUseVSync", "False")),
            Compatibility = FnCompat, Precondition = FnRunning,
            Recommend = _ => Recommendation.Yes(60, "Für kompetitives Spielen.", "For competitive play."),
        };
        yield return new TweakDefinition
        {
            Id = "fortnite.motionblur", Category = TweakCategory.Fortnite, Group = fnGroup, GameKey = fn?.Key,
            Name = ("Bewegungsunschärfe aus", "Motion blur off"), Description = ("bMotionBlur=False.", "bMotionBlur=False."),
            Benefit = ("Klareres Bild bei schnellen Bewegungen, minimal mehr FPS.", "Clearer image in fast motion, slightly more FPS."),
            Risk = RiskLevel.Low, Potential = Impact.Low, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new IniValueAction(fnIni, S, "bMotionBlur", "False")),
            Compatibility = FnCompat, Precondition = FnRunning,
            Recommend = _ => Recommendation.Yes(40, "Empfohlen.", "Recommended."),
        };
        var tex = vramGb >= 8 ? "2" : vramGb >= 4 ? "1" : "0";
        yield return new TweakDefinition
        {
            Id = "fortnite.competitive", Category = TweakCategory.Fortnite, Group = fnGroup, GameKey = fn?.Key,
            Name = ("Kompetitives Grafikprofil", "Competitive graphics profile"),
            Description = ($"Schatten, globale Beleuchtung, Reflexionen, Nachbearbeitung und Vegetation auf Niedrig; Sichtweite Hoch; Texturen passend zu {vramGb:0} GB VRAM; 3D-Auflösung 100 %.",
                           $"Shadows, global illumination, reflections, post-processing and foliage low; view distance high; textures matched to {vramGb:0} GB VRAM; 3D resolution 100 %."),
            Benefit = ("Typisch deutlich höhere und stabilere FPS, bessere Sichtbarkeit von Gegnern.", "Typically much higher and steadier FPS, better enemy visibility."),
            Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.ResolutionQuality", "100.000000"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.ViewDistanceQuality", "2"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.ShadowQuality", "0"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.GlobalIlluminationQuality", "0"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.ReflectionQuality", "0"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.PostProcessQuality", "0"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.FoliageQuality", "0"),
                new IniValueAction(fnIni, "ScalabilityGroups", "sg.TextureQuality", tex)),
            Compatibility = FnCompat, Precondition = FnRunning,
            Recommend = _ => tier <= 2 ? Recommendation.Yes(70, "Deine GPU profitiert stark davon.", "Your GPU benefits strongly.") : Recommendation.Opt(40, "Für kompetitives Spielen.", "For competitive play."),
        };
        yield return new TweakDefinition
        {
            Id = "fortnite.perfmode", Category = TweakCategory.Fortnite, Group = fnGroup, GameKey = fn?.Key,
            Name = ("Performance-Modus (Rendering)", "Performance mode (rendering)"),
            Description = ("Schaltet auf den von Epic angebotenen 'Performance'-Renderer (DX11, reduzierte Grafik) für schwache Hardware.", "Switches to Epic's 'Performance' renderer (DX11, reduced visuals) for weak hardware."),
            Benefit = ("Auf integrierten/schwachen GPUs oft ein Vielfaches an FPS; sichtbar einfachere Grafik.", "On integrated/weak GPUs often multiple times the FPS; visibly simpler graphics."),
            Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
            ActionsFactory = () => A(new IniValueAction(fnIni, "D3DRHIPreference", "PreferredRHI", "dx11"), new IniValueAction(fnIni, "D3DRHIPreference", "PreferredFeatureLevel", "es31")),
            Compatibility = FnCompat, Precondition = FnRunning,
            Recommend = c => c.OnlyIntegratedGpu || tier == 1 ? Recommendation.Yes(75, "Schwache/integrierte GPU erkannt.", "Weak/integrated GPU detected.") : Recommendation.No("Deine GPU schafft DX12 mit voller Grafik.", "Your GPU handles DX12 with full visuals."),
        };
        if (fn != null) foreach (var t in PerGameTweaks(fn, TweakCategory.Fortnite)) yield return t;

        // ---------------- VALORANT (nur Systemseite - keine Spielmanipulation) ----------------
        var val = ctx.Games.FirstOrDefault(g => g.Known?.Id == "valorant");
        if (val != null) foreach (var t in PerGameTweaks(val, TweakCategory.Valorant)) yield return t;

        // ---------------- GTA V ----------------
        var gta = ctx.Games.FirstOrDefault(g => g.Known?.Id == "gta5");
        foreach (var (edition, file) in GameConfigs.GtaSettingsFiles())
        {
            var f = file; var ed = edition;
            var grp = new LText($"GTA V {ed}: settings.xml", $"GTA V {ed}: settings.xml");
            LText? GtaRunning() => GameConfigs.IsRunning("GTA5.exe", "GTA5_Enhanced.exe") ? new LText("GTA V läuft - bitte zuerst beenden.", "GTA V is running - close it first.") : null;
            bool Has(string p) => GameConfigs.GtaValue(f, p) != null;
            var suffix = ed.ToLowerInvariant();
            if (Has("video/RefreshRate"))
                yield return new TweakDefinition
                {
                    Id = $"gta.{suffix}.refresh", Category = TweakCategory.Gta, Group = grp, GameKey = gta?.Key,
                    Name = ($"Bildwiederholrate = {hz} Hz", $"Refresh rate = {hz} Hz"),
                    Description = ("GTA V startet häufig mit 60 Hz, auch auf schnelleren Monitoren. Setzt RefreshRate auf das Monitor-Maximum.", "GTA V often starts at 60 Hz even on faster monitors. Sets RefreshRate to the monitor maximum."),
                    Benefit = ("Mehr sichtbare FPS und flüssigeres Bild.", "More visible FPS and a smoother image."),
                    Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new XmlValueAction(f, "video/RefreshRate", hz.ToString())),
                    Precondition = GtaRunning,
                    Recommend = _ => int.TryParse(GameConfigs.GtaValue(f, "video/RefreshRate"), out var r) && r < hz
                        ? Recommendation.Yes(85, $"Aktuell {r} Hz statt {hz} Hz.", $"Currently {r} Hz instead of {hz} Hz.") : Recommendation.Opt(20, "Bereits passend.", "Already fine."),
                };
            if (Has("video/VSync"))
                yield return new TweakDefinition
                {
                    Id = $"gta.{suffix}.vsync", Category = TweakCategory.Gta, Group = grp, GameKey = gta?.Key,
                    Name = ("VSync aus", "VSync off"), Description = ("VSync in settings.xml deaktivieren.", "Disable VSync in settings.xml."),
                    Benefit = ("Geringere Eingabelatenz, keine FPS-Halbierung bei Einbrüchen.", "Lower input latency, no FPS halving on drops."),
                    Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new XmlValueAction(f, "video/VSync", "0")), Precondition = GtaRunning,
                    Recommend = _ => Recommendation.Opt(45, "Mit VRR-Monitor oder FPS-Limit empfohlen.", "Recommended with a VRR monitor or FPS cap."),
                };
            if (Has("graphics/MSAA"))
                yield return new TweakDefinition
                {
                    Id = $"gta.{suffix}.msaa", Category = TweakCategory.Gta, Group = grp, GameKey = gta?.Key,
                    Name = ("MSAA aus", "MSAA off"), Description = ("MSAA ist in GTA V extrem teuer (VRAM und FPS). FXAA bleibt als günstige Kantenglättung möglich.", "MSAA is extremely expensive in GTA V (VRAM and FPS). FXAA remains as cheap anti-aliasing."),
                    Benefit = ("Oft 20-40 % mehr FPS und deutlich weniger VRAM-Bedarf.", "Often 20-40 % more FPS and much less VRAM usage."),
                    Risk = RiskLevel.Low, Potential = Impact.High, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new XmlValueAction(f, "graphics/MSAA", "0")), Precondition = GtaRunning,
                    Recommend = _ => tier <= 3 ? Recommendation.Yes(60, "Großer FPS-Gewinn auf deiner GPU.", "Large FPS gain on your GPU.") : Recommendation.Opt(30, "High-End-GPU: optional.", "High-end GPU: optional."),
                };
            if (Has("graphics/GrassQuality"))
                yield return new TweakDefinition
                {
                    Id = $"gta.{suffix}.grass", Category = TweakCategory.Gta, Group = grp, GameKey = gta?.Key,
                    Name = ("Gras-Qualität: Hoch", "Grass quality: high"), Description = ("Gras auf 'Hoch' statt 'Sehr hoch/Ultra' - die teuerste Einzeloption in ländlichen Gebieten.", "Grass to 'High' instead of 'Very high/Ultra' - the most expensive single option in rural areas."),
                    Benefit = ("Deutlich stabilere FPS außerhalb der Stadt.", "Much steadier FPS outside the city."),
                    Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new XmlValueAction(f, "graphics/GrassQuality", "1")), Precondition = GtaRunning,
                    Recommend = _ => GameConfigs.GtaValue(f, "graphics/GrassQuality") is "2" or "3" ? Recommendation.Yes(55, "Aktuell Sehr hoch/Ultra.", "Currently very high/ultra.") : Recommendation.Opt(15, "Bereits niedrig.", "Already low."),
                };
            if (Has("graphics/MaxLodScale"))
                yield return new TweakDefinition
                {
                    Id = $"gta.{suffix}.streaming", Category = TweakCategory.Gta, Group = grp, GameKey = gta?.Key,
                    Name = ("Streaming-Profil (erweiterte Sichtweite aus)", "Streaming profile (extended distance scaling off)"),
                    Description = ("'Erweiterte Distanzskalierung' aus - weniger gleichzeitig gestreamte Details. Wichtig für HDD-Installationen und GPUs mit wenig VRAM.", "'Extended distance scaling' off - less detail streamed at once. Important for HDD installs and low-VRAM GPUs."),
                    Benefit = ("Weniger Nachlade-Ruckler beim schnellen Fahren/Fliegen.", "Fewer streaming stutters when driving/flying fast."),
                    Risk = RiskLevel.Low, Potential = Impact.Medium, Evidence = Evidence.Measurable, Restart = RestartKind.GameRestart,
                    ActionsFactory = () => A(new XmlValueAction(f, "graphics/MaxLodScale", "0.000000")), Precondition = GtaRunning,
                    Recommend = c =>
                    {
                        var onHdd = gta != null && c.Hw.Drives.FirstOrDefault(d => gta.InstallDir.StartsWith(d.Letter, StringComparison.OrdinalIgnoreCase))?.Media == Monitoring.DriveMedia.Hdd;
                        return onHdd || vramGb is > 0 and < 6 ? Recommendation.Yes(55, onHdd ? "GTA V liegt auf einer HDD." : "Wenig VRAM.", onHdd ? "GTA V is on an HDD." : "Low VRAM.") : Recommendation.Opt(20, "Optional.", "Optional.");
                    },
                };
        }
        if (gta != null) foreach (var t in PerGameTweaks(gta, TweakCategory.Gta)) yield return t;

        // ---------------- Andere Spiele ----------------
        foreach (var g in ctx.Games.Where(g => g.Known?.Id is not ("fortnite" or "valorant" or "gta5")))
            foreach (var t in PerGameTweaks(g, TweakCategory.OtherGame)) yield return t;
    }
}
