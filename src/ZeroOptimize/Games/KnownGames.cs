using ZeroOptimize.Tweaks;

namespace ZeroOptimize.Games;

/// <summary>Integrierte Spieldatenbank (Richtwerte nach Herstellerangaben, gerundet). Keine Online-Abfrage.</summary>
public sealed record KnownGame(
    string Id, string Name, string[] Exes, string[] Match, string? AntiCheat, TweakCategory Category,
    int MinRamGb, int RecRamGb, int MinVramGb, int RecVramGb, int[]? SteamIds = null, string? TipDe = null, string? TipEn = null);

public static class KnownGames
{
    public static readonly KnownGame[] All =
    {
        new("fortnite", "Fortnite", new[] { "FortniteClient-Win64-Shipping.exe" }, new[] { "fortnite" }, "Easy Anti-Cheat / BattlEye", TweakCategory.Fortnite, 8, 16, 2, 4,
            TipDe: "Performance-Modus für schwache GPUs, sonst DirectX 12 mit NVIDIA Reflex.", TipEn: "Performance mode for weak GPUs, otherwise DirectX 12 with NVIDIA Reflex."),
        new("valorant", "VALORANT", new[] { "VALORANT-Win64-Shipping.exe" }, new[] { "valorant" }, "Riot Vanguard", TweakCategory.Valorant, 4, 8, 1, 2,
            TipDe: "Vollbild, Multithreaded Rendering an, Reflex: An + Boost.", TipEn: "Fullscreen, multithreaded rendering on, Reflex: On + Boost."),
        new("gta5", "Grand Theft Auto V", new[] { "GTA5.exe", "GTA5_Enhanced.exe", "PlayGTAV.exe" }, new[] { "grand theft auto v", "gta v", "gtav", "gta 5" }, "BattlEye (GTA Online)", TweakCategory.Gta, 8, 16, 2, 4, new[] { 271590, 3240220 },
            "MSAA und Gras-Qualität kosten am meisten FPS.", "MSAA and grass quality cost the most FPS."),
        new("cs2", "Counter-Strike 2", new[] { "cs2.exe" }, new[] { "counter-strike 2", "counter-strike global offensive" }, "VAC", TweakCategory.OtherGame, 8, 16, 1, 4, new[] { 730 },
            "Boost Player Contrast an, NVIDIA Reflex an.", "Boost player contrast on, NVIDIA Reflex on."),
        new("apex", "Apex Legends", new[] { "r5apex.exe", "r5apex_dx12.exe" }, new[] { "apex legends" }, "Easy Anti-Cheat", TweakCategory.OtherGame, 6, 8, 1, 4, new[] { 1172470 }),
        new("minecraft", "Minecraft", new[] { "javaw.exe", "Minecraft.Windows.exe" }, new[] { "minecraft" }, null, TweakCategory.OtherGame, 4, 8, 1, 2, null,
            "Java: Sodium/Embeddium-Mods und angepasste RAM-Zuweisung (4-6 GB) helfen am meisten.", "Java: Sodium/Embeddium and a sensible RAM allocation (4-6 GB) help most."),
        new("roblox", "Roblox", new[] { "RobloxPlayerBeta.exe" }, new[] { "roblox" }, "Hyperion", TweakCategory.OtherGame, 2, 4, 1, 2),
        new("lol", "League of Legends", new[] { "League of Legends.exe" }, new[] { "league of legends" }, "Riot Vanguard", TweakCategory.OtherGame, 4, 8, 1, 2),
        new("rocketleague", "Rocket League", new[] { "RocketLeague.exe" }, new[] { "rocket league" }, "Easy Anti-Cheat", TweakCategory.OtherGame, 4, 8, 1, 2, new[] { 252950 }),
        new("overwatch", "Overwatch 2", new[] { "Overwatch.exe" }, new[] { "overwatch" }, "Warden", TweakCategory.OtherGame, 6, 8, 2, 4, new[] { 2357570 }),
        new("r6", "Rainbow Six Siege", new[] { "RainbowSix.exe", "RainbowSix_Vulkan.exe" }, new[] { "rainbow six siege", "rainbow six" }, "BattlEye", TweakCategory.OtherGame, 8, 16, 2, 4, new[] { 359550 }),
        new("pubg", "PUBG: BATTLEGROUNDS", new[] { "TslGame.exe" }, new[] { "pubg", "battlegrounds" }, "BattlEye", TweakCategory.OtherGame, 8, 16, 2, 6, new[] { 578080 }),
        new("dota2", "Dota 2", new[] { "dota2.exe" }, new[] { "dota 2" }, "VAC", TweakCategory.OtherGame, 4, 8, 1, 2, new[] { 570 }),
        new("cod", "Call of Duty", new[] { "cod.exe", "cod24.exe", "cod25.exe" }, new[] { "call of duty" }, "Ricochet", TweakCategory.OtherGame, 8, 16, 3, 6, new[] { 1938090 }),
        new("rust", "Rust", new[] { "RustClient.exe" }, new[] { "rust" }, "Easy Anti-Cheat", TweakCategory.OtherGame, 10, 16, 3, 6, new[] { 252490 }),
        new("tarkov", "Escape from Tarkov", new[] { "EscapeFromTarkov.exe" }, new[] { "escape from tarkov" }, "BattlEye", TweakCategory.OtherGame, 8, 16, 1, 4),
        new("destiny2", "Destiny 2", new[] { "destiny2.exe" }, new[] { "destiny 2" }, "BattlEye", TweakCategory.OtherGame, 6, 8, 2, 4, new[] { 1085660 }),
        new("eldenring", "ELDEN RING", new[] { "eldenring.exe" }, new[] { "elden ring" }, "Easy Anti-Cheat", TweakCategory.OtherGame, 12, 16, 3, 8, new[] { 1245620 }),
        new("cyberpunk", "Cyberpunk 2077", new[] { "Cyberpunk2077.exe" }, new[] { "cyberpunk 2077" }, null, TweakCategory.OtherGame, 12, 16, 6, 8, new[] { 1091500 }),
        new("rivals", "Marvel Rivals", new[] { "Marvel-Win64-Shipping.exe" }, new[] { "marvel rivals" }, "NetEase Anti-Cheat", TweakCategory.OtherGame, 16, 16, 4, 8, new[] { 2767030 }),
        new("thefinals", "THE FINALS", new[] { "Discovery.exe" }, new[] { "the finals" }, "Easy Anti-Cheat", TweakCategory.OtherGame, 12, 16, 4, 8, new[] { 2073850 }),
        new("eafc", "EA SPORTS FC", new[] { "FC25.exe", "FC26.exe", "FC24.exe" }, new[] { "ea sports fc", "fc 25", "fc 26" }, "EA Javelin", TweakCategory.OtherGame, 8, 12, 4, 6),
        new("deadlock", "Deadlock", new[] { "deadlock.exe" }, new[] { "deadlock" }, "VAC", TweakCategory.OtherGame, 16, 16, 4, 8, new[] { 1422450 }),
    };

    public static KnownGame? Match(string name, string? exePath, int? steamId = null)
    {
        var exe = exePath == null ? null : Path.GetFileName(exePath);
        if (steamId.HasValue) { var bySteam = All.FirstOrDefault(k => k.SteamIds?.Contains(steamId.Value) == true); if (bySteam != null) return bySteam; }
        if (exe != null) { var byExe = All.FirstOrDefault(k => k.Exes.Any(e => e.Equals(exe, StringComparison.OrdinalIgnoreCase))); if (byExe != null) return byExe; }
        var n = name.ToLowerInvariant();
        return All.FirstOrDefault(k => k.Match.Any(m => n == m || n.StartsWith(m + " ") || n.StartsWith(m + ":") || n.Contains(m) && m.Length > 6));
    }
}
