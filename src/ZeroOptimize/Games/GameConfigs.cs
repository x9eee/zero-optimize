using System.Diagnostics;
using System.Xml.Linq;
using ZeroOptimize.Tweaks.Actions;

namespace ZeroOptimize.Games;

public sealed record ConfigValue(string Key, string Label, string Value, string? Recommendation, bool Ok);

/// <summary>Lesen (und fuer Fortnite/GTA gezielt aendern) von Spiel-Konfigurationsdateien. Keine Spieldateien, keine Injektion.</summary>
public static class GameConfigs
{
    public static bool IsRunning(params string[] exeNames) =>
        exeNames.Any(e => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(e)).Length > 0);

    // ---------------- Minecraft (Java Edition) ----------------
    public static string MinecraftOptions => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @".minecraft\options.txt");

    // ---------------- Counter-Strike 2 ----------------
    /// <summary>cs2_video.txt des zuletzt genutzten Steam-Kontos (userdata\<id>\730\local\cfg).</summary>
    public static string? Cs2VideoConfig()
    {
        try
        {
            var steam = (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)?.Replace('/', '\\');
            if (steam == null) return null;
            var ud = Path.Combine(steam, "userdata");
            if (!Directory.Exists(ud)) return null;
            return Directory.EnumerateDirectories(ud)
                .Select(d => Path.Combine(d, @"730\local\cfg\cs2_video.txt"))
                .Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }
        catch { return null; }
    }

    // ---------------- Fortnite ----------------
    public static string FortniteIni => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini");
    public const string FortniteSection = "/Script/FortniteGame.FortGameUserSettings";

    public static List<ConfigValue> ReadFortnite(int monitorHz)
    {
        var list = new List<ConfigValue>();
        if (!File.Exists(FortniteIni)) return list;
        var lines = File.ReadAllLines(FortniteIni);
        string? G(string sec, string k) => IniFile.Get(lines, sec, k);
        var fps = G(FortniteSection, "FrameRateLimit") ?? "?";
        double.TryParse(fps, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f);
        list.Add(new("FrameRateLimit", Loc.L("FPS-Limit", "Frame rate limit"), f <= 0 ? Loc.L("Unbegrenzt", "Unlimited") : $"{f:0}",
            f > 0 && f < monitorHz ? Loc.F("Game.Rec.FpsBelowHz", monitorHz) : null, !(f > 0 && f < monitorHz)));
        var vs = G(FortniteSection, "bUseVSync") ?? "?";
        list.Add(new("bUseVSync", "VSync", vs, vs.Equals("True", StringComparison.OrdinalIgnoreCase) ? Loc.T("Game.Rec.VsyncOff") : null, !vs.Equals("True", StringComparison.OrdinalIgnoreCase)));
        var mb = G(FortniteSection, "bMotionBlur") ?? "?";
        list.Add(new("bMotionBlur", Loc.L("Bewegungsunschärfe", "Motion blur"), mb, mb.Equals("True", StringComparison.OrdinalIgnoreCase) ? Loc.T("Game.Rec.Off") : null, !mb.Equals("True", StringComparison.OrdinalIgnoreCase)));
        var rhi = G("D3DRHIPreference", "PreferredRHI") ?? "dx11";
        var fl = G("D3DRHIPreference", "PreferredFeatureLevel") ?? "";
        list.Add(new("PreferredRHI", Loc.L("Rendering-Modus", "Rendering mode"), fl.Equals("es31", StringComparison.OrdinalIgnoreCase) ? Loc.L("Performance-Modus", "Performance mode") : rhi.ToUpperInvariant(), null, true));
        foreach (var (k, de, en) in new[] { ("sg.ResolutionQuality", "3D-Auflösung %", "3D resolution %"), ("sg.ViewDistanceQuality", "Sichtweite", "View distance"),
                     ("sg.ShadowQuality", "Schatten", "Shadows"), ("sg.GlobalIlluminationQuality", "Globale Beleuchtung", "Global illumination"),
                     ("sg.ReflectionQuality", "Reflexionen", "Reflections"), ("sg.PostProcessQuality", "Nachbearbeitung", "Post processing"),
                     ("sg.TextureQuality", "Texturen", "Textures"), ("sg.EffectsQuality", "Effekte", "Effects"), ("sg.FoliageQuality", "Vegetation", "Foliage") })
        {
            var v = G("ScalabilityGroups", k);
            if (v == null) continue;
            var heavy = k is "sg.ShadowQuality" or "sg.GlobalIlluminationQuality" or "sg.ReflectionQuality" && int.TryParse(v, out var q) && q >= 2;
            list.Add(new(k, Loc.L(de, en), QualityName(v, k == "sg.ResolutionQuality"), heavy ? Loc.T("Game.Rec.Lower") : null, !heavy));
        }
        return list;
    }

    private static string QualityName(string v, bool pct)
    {
        if (pct) return double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? $"{d:0} %" : v;
        return v switch { "0" => Loc.L("Niedrig", "Low"), "1" => Loc.L("Mittel", "Medium"), "2" => Loc.L("Hoch", "High"), "3" => "Episch/Epic", "4" => Loc.L("Kino", "Cinematic"), _ => v };
    }

    // ---------------- VALORANT (nur lesen) ----------------
    public static string? ValorantIni()
    {
        try
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"VALORANT\Saved\Config");
            if (!Directory.Exists(root)) return null;
            return Directory.GetDirectories(root)
                .Select(d => Path.Combine(d, "Windows", "GameUserSettings.ini"))
                .Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
        }
        catch { return null; }
    }

    public static List<ConfigValue> ReadValorant(int monitorHz)
    {
        var list = new List<ConfigValue>();
        var ini = ValorantIni();
        if (ini == null) return list;
        var lines = File.ReadAllLines(ini);
        const string sec = "/Script/ShooterGame.ShooterGameUserSettings";
        var mode = IniFile.Get(lines, sec, "FullscreenMode") ?? IniFile.Get(lines, sec, "LastConfirmedFullscreenMode");
        list.Add(new("FullscreenMode", Loc.L("Anzeigemodus", "Display mode"), mode switch { "0" => Loc.L("Vollbild", "Fullscreen"), "1" => Loc.L("Rahmenlos", "Borderless"), "2" => Loc.L("Fenster", "Windowed"), _ => mode ?? "?" },
            mode is "1" or "2" ? Loc.T("Game.Rec.Fullscreen") : null, mode is not ("1" or "2")));
        var x = IniFile.Get(lines, sec, "ResolutionSizeX"); var y = IniFile.Get(lines, sec, "ResolutionSizeY");
        if (x != null) list.Add(new("Resolution", Loc.L("Auflösung", "Resolution"), $"{x} x {y}", null, true));
        var vs = IniFile.Get(lines, sec, "bUseVSync");
        if (vs != null) list.Add(new("bUseVSync", "VSync", vs, vs.Equals("True", StringComparison.OrdinalIgnoreCase) ? Loc.T("Game.Rec.VsyncOff") : null, !vs.Equals("True", StringComparison.OrdinalIgnoreCase)));
        var fr = IniFile.Get(lines, sec, "FrameRateLimit");
        if (fr != null) list.Add(new("FrameRateLimit", Loc.L("FPS-Limit", "Frame rate limit"), fr, null, true));
        foreach (var (k, de, en) in new[] { ("sg.ShadowQuality", "Schatten", "Shadows"), ("sg.TextureQuality", "Texturen", "Textures"), ("sg.EffectsQuality", "Effekte", "Effects"), ("sg.PostProcessQuality", "Nachbearbeitung", "Post processing") })
        {
            var v = IniFile.Get(lines, "ScalabilityGroups", k);
            if (v != null) list.Add(new(k, Loc.L(de, en), QualityName(v, false), null, true));
        }
        return list;
    }

    // ---------------- GTA V ----------------
    public static IEnumerable<(string edition, string path)> GtaSettingsFiles()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        foreach (var (ed, rel) in new[] { ("Legacy", @"Rockstar Games\GTA V\settings.xml"), ("Enhanced", @"Rockstar Games\GTAV Enhanced\settings.xml"), ("Enhanced", @"Rockstar Games\GTA V Enhanced\settings.xml") })
        {
            var p = Path.Combine(docs, rel);
            if (File.Exists(p)) yield return (ed, p);
        }
    }

    public static string? GtaValue(string file, string path)
    {
        try
        {
            XElement? cur = XDocument.Load(file).Root;
            foreach (var part in path.Split('/'))
                cur = cur?.Elements().FirstOrDefault(e => e.Name.LocalName.Equals(part, StringComparison.OrdinalIgnoreCase));
            return cur?.Attribute("value")?.Value;
        }
        catch { return null; }
    }

    public static List<ConfigValue> ReadGta(string file, int monitorHz, double vramGb, bool onHdd)
    {
        var list = new List<ConfigValue>();
        string? V(string p) => GtaValue(file, p);
        var rr = V("video/RefreshRate");
        if (rr != null) list.Add(new("RefreshRate", Loc.L("Bildwiederholrate", "Refresh rate"), rr + " Hz",
            int.TryParse(rr, out var r) && r < monitorHz ? Loc.F("Game.Rec.FpsBelowHz", monitorHz) : null, !(int.TryParse(rr, out var r2) && r2 < monitorHz)));
        var vs = V("video/VSync");
        if (vs != null) list.Add(new("VSync", "VSync", vs == "0" ? Loc.L("Aus", "Off") : Loc.L("An", "On"), vs != "0" ? Loc.T("Game.Rec.VsyncOff") : null, vs == "0"));
        var msaa = V("graphics/MSAA");
        if (msaa != null) list.Add(new("MSAA", "MSAA", msaa == "0" ? Loc.L("Aus", "Off") : msaa + "x", msaa != "0" ? Loc.T("Game.Rec.Msaa") : null, msaa == "0"));
        var grass = V("graphics/GrassQuality");
        if (grass != null) list.Add(new("GrassQuality", Loc.L("Gras-Qualität", "Grass quality"), grass switch { "0" => "Normal", "1" => Loc.L("Hoch", "High"), "2" => Loc.L("Sehr hoch", "Very high"), "3" => "Ultra", _ => grass },
            grass is "2" or "3" ? Loc.T("Game.Rec.Grass") : null, grass is not ("2" or "3")));
        var tex = V("graphics/TextureQuality");
        if (tex != null) list.Add(new("TextureQuality", Loc.L("Texturen", "Textures"), tex switch { "0" => "Normal", "1" => Loc.L("Hoch", "High"), "2" => Loc.L("Sehr hoch", "Very high"), _ => tex },
            tex == "2" && vramGb > 0 && vramGb < 4 ? Loc.T("Game.Rec.TexVram") : null, !(tex == "2" && vramGb > 0 && vramGb < 4)));
        var lod = V("graphics/MaxLodScale");
        if (lod != null) list.Add(new("MaxLodScale", Loc.L("Erw. Sichtweite (Streaming)", "Extended distance scaling"), lod,
            onHdd && lod != "0.000000" ? Loc.T("Game.Rec.Streaming") : null, !(onHdd && lod != "0.000000")));
        var dx = V("graphics/DX_Version");
        if (dx != null) list.Add(new("DX_Version", "DirectX", dx switch { "0" => "DX10", "1" => "DX10.1", "2" => "DX11", _ => dx }, null, true));
        return list;
    }
}
