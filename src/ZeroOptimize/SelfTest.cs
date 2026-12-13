#if DEBUG
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ZeroOptimize.Analysis;
using ZeroOptimize.Auth;
using ZeroOptimize.Tweaks;
using ZeroOptimize.Tweaks.Actions;
using ZeroOptimize.Views;
using ZeroOptimize.Views.Pages;

namespace ZeroOptimize;

/// <summary>
/// Entwickler-Selbsttest (nur Debug-Build): prueft Kernlogik, oeffnet alle Seiten und speichert Bildschirmfotos
/// der Oberflaeche als PNG. Aufruf: ZeroOptimize.exe --selftest "Ausgabeordner"
/// </summary>
internal static class SelfTest
{
    private static readonly List<string> Report = new();
    private static int _fail;

    private static void Ok(string s) { Report.Add("[OK]   " + s); Log.Info("SELFTEST OK: " + s); }
    private static void Fail(string s, Exception? ex = null) { _fail++; Report.Add("[FAIL] " + s + (ex != null ? $" -> {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}" : "")); Log.Error("SELFTEST FAIL: " + s, ex); }

    public static async Task RunAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        Application.Current.DispatcherUnhandledException += (_, e) => { Fail("UI-Ausnahme", e.Exception); e.Handled = true; };
        try
        {
            await Core();
        }
        catch (Exception ex) { Fail("Selbsttest abgebrochen", ex); }
        Report.Insert(0, $"ZERO OPTIMIZE Selbsttest {DateTime.Now:yyyy-MM-dd HH:mm:ss} - Fehler: {_fail}");
        File.WriteAllLines(Path.Combine(outDir, "report.txt"), Report);
        try { File.Copy(Log.CurrentFile, Path.Combine(outDir, "zero.log"), true); } catch { }
        Application.Current.Shutdown(_fail == 0 ? 0 : 1);

        async Task Core()
        {
            AuthService.SelfTestMode = true;
            TweakEngine.Instance.Load();
            // 1) Lizenzsystem
            try
            {
                using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var key = LicenseCodec.Create(ec, "Selbsttest", DateTime.UtcNow.AddDays(30));
                if (LicenseCodec.TryVerify(key, ec, out var info, out _) && info!.Licensee == "Selbsttest") Ok($"Lizenz-Roundtrip ({key.Length} Zeichen)"); else Fail("Lizenz-Roundtrip");
                var tampered = key[..^3] + (key[^3] == 'A' ? "B" : "A") + key[^2..];
                if (!LicenseCodec.TryVerify(tampered, ec, out _, out _)) Ok("Manipulierte Lizenz wird abgelehnt"); else Fail("Manipulierte Lizenz akzeptiert!");
                Ok("Admin-Konfiguration vorhanden: " + AuthService.AdminConfigured);
                var testLic = Path.GetFullPath(Path.Combine(AppPaths.ExeDir, "..", "..", "LIZENZ-TEST.txt"));
                var licLine = File.Exists(testLic) ? File.ReadAllLines(testLic).FirstOrDefault(l => l.Trim().StartsWith("ZERO-")) : null;
                if (licLine != null)
                {
                    var r = AuthService.LoginLicense(licLine.Trim(), false);
                    if (r.ok) Ok("Test-Lizenz mit eingebettetem Public Key gueltig: " + AuthService.Current?.DisplayName); else Fail("Test-Lizenz ungueltig: " + r.error);
                    AuthService.Logout();
                }
            }
            catch (Exception ex) { Fail("Lizenzsystem", ex); }

            // 2) Systemkontext + Katalog
            SystemContext ctx;
            try
            {
                ctx = await SystemContext.BuildAsync(true);
                Ok($"Hardware: {ctx.Hw.CpuName} | GPUs: {string.Join(", ", ctx.Hw.Gpus.Select(g => $"{g.Name} {g.VramBytes / 1073741824.0:0.0}GB int={g.IsIntegrated}"))} | RAM {ctx.RamGb:0.0} GB {ctx.Hw.RamType} {ctx.Hw.RamSpeed} | {ctx.Hw.OsName} {ctx.Hw.OsBuild} | Laptop={ctx.IsLaptop}");
                Ok($"Anzeigen: {string.Join("; ", ctx.Hw.Displays.Select(d => $"{d.Adapter} {d.Width}x{d.Height}@{d.CurrentHz}/{d.MaxHz} primary={d.IsPrimary}"))}");
                Ok($"Laufwerke: {string.Join("; ", ctx.Hw.Drives.Select(d => $"{d.Letter} {d.MediaName} {d.UsedPct:0}%"))}");
                Ok($"Adapter: {string.Join("; ", ctx.Hw.Adapters.Select(a => $"{a.Name}/{a.Description} up={a.IsUp} virt={a.IsVirtual} gw={a.Gateway}"))}");
                Ok($"Spiele ({ctx.Games.Count}): {string.Join("; ", ctx.Games.Select(g => $"{g.Name} [{g.Launcher}] exe={(g.ExePath != null ? Path.GetFileName(g.ExePath) : "-")} cover={(g.CoverPath != null)} known={g.Known?.Id}"))}");
                TweakEngine.Instance.Rebuild(ctx);
                Ok($"Katalog: {TweakEngine.Instance.Definitions.Count} Tweaks, {TweakEngine.Instance.Checks.Count} Pruefungen");
                foreach (var g in TweakEngine.Instance.Definitions.GroupBy(d => d.Category)) Ok($"  {g.Key}: {g.Count()} Tweaks");
                var dupes = TweakEngine.Instance.Definitions.GroupBy(d => d.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                if (dupes.Count == 0) Ok("Keine doppelten Tweak-IDs"); else Fail("Doppelte IDs: " + string.Join(", ", dupes));
            }
            catch (Exception ex) { Fail("Systemkontext/Katalog", ex); return; }

            // 3) Status aller Tweaks (nur lesen)
            var statusCounts = new Dictionary<TweakStatus, int>();
            foreach (var d in TweakEngine.Instance.Definitions)
            {
                try
                {
                    var st = await Task.Run(() => TweakEngine.Instance.ComputeStatus(d, ctx));
                    statusCounts[st.Status] = statusCounts.GetValueOrDefault(st.Status) + 1;
                    if (st.Status == TweakStatus.Unknown) Fail($"Status unbekannt: {d.Id}");
                    Report.Add($"       {d.Id,-55} {st.Status,-15} {st.Compat.Level,-12} {st.Rec.Level,-15} {st.Current}");
                }
                catch (Exception ex) { Fail("Status " + d.Id, ex); }
            }
            Ok("Status-Verteilung: " + string.Join(", ", statusCounts.Select(kv => $"{kv.Key}={kv.Value}")));

            // 4) Pruefungen
            foreach (var c in TweakEngine.Instance.Checks)
            {
                try
                {
                    var t = c.Run(ctx);
                    if (await Task.WhenAny(t, Task.Delay(30000)) != t) { Fail("Pruefung Timeout: " + c.Id); continue; }
                    var r = await t;
                    Report.Add($"       CHECK {c.Id,-22} {r.Severity,-8} {r.Text.De}");
                }
                catch (Exception ex) { Fail("Pruefung " + c.Id, ex); }
            }
            Ok("Pruefungen ausgefuehrt");

            // 5) Engine: Anwenden + Zuruecksetzen an eigenem Testschluessel
            AuthService.SelfTestLogin();
            try
            {
                const string key = @"Software\ZeroOptimize\SelfTest";
                Registry.CurrentUser.DeleteSubKeyTree(key, false);
                var def = new TweakDefinition
                {
                    Id = "selftest.reg", Category = TweakCategory.Windows, Name = ("Selbsttest", "Self test"), Description = ("x", "x"), Benefit = ("x", "x"),
                    ActionsFactory = () => new TweakAction[]
                    {
                        new RegistryValueAction("HKCU", key, "Value", RegistryValueKind.DWord, 42),
                        new SemicolonSettingAction("HKCU", key, "Semi", "GpuPreference", "2"),
                        new TokenListAction("HKCU", key, "Layers", "DISABLEDXMAXIMIZEDWINDOWEDMODE"),
                        new IniValueAction(Path.Combine(AppPaths.State, "selftest.ini"), "Sec", "K", "1"),
                    },
                };
                File.WriteAllLines(Path.Combine(AppPaths.State, "selftest.ini"), new[] { "[Sec]", "K=0", "Other=5" });
                var res = await TweakEngine.Instance.ApplyAsync(def, ctx);
                if (!res.Ok) Fail("Selbsttest-Tweak anwenden: " + res.Error);
                else
                {
                    var v = Registry.GetValue(@"HKEY_CURRENT_USER\" + key, "Value", null);
                    if (v is int i && i == 42) Ok("Tweak angewendet (Registry=42)"); else Fail("Registry-Wert falsch: " + v);
                    if (Registry.GetValue(@"HKEY_CURRENT_USER\" + key, "Semi", null) as string == "GpuPreference=2;") Ok("Semikolon-Einstellung korrekt"); else Fail("Semikolon-Einstellung falsch");
                    if (IniFile.Get(File.ReadAllLines(Path.Combine(AppPaths.State, "selftest.ini")), "Sec", "K") == "1") Ok("INI-Wert korrekt"); else Fail("INI-Wert falsch");
                    var rec = TweakEngine.Instance.RecordFor("selftest.reg")!;
                    Registry.SetValue(@"HKEY_CURRENT_USER\" + key, "Value", 7, RegistryValueKind.DWord);
                    var drift = await TweakEngine.Instance.RevertAsync(rec.RecordId, false);
                    if (!drift.Ok && drift.Error == "Tweak.Err.Drift") Ok("Drift-Erkennung funktioniert"); else Fail("Drift nicht erkannt");
                    var rv = await TweakEngine.Instance.RevertAsync(rec.RecordId, true);
                    if (rv.Ok) Ok("Zuruecksetzen (erzwungen) erfolgreich"); else Fail("Zuruecksetzen: " + rv.Error);
                    using var k = Registry.CurrentUser.OpenSubKey(key);
                    if (k == null || k.ValueCount == 0) Ok("Originalzustand wiederhergestellt (Schluessel entfernt)"); else Fail($"Reste vorhanden: {string.Join(",", k.GetValueNames())}");
                    if (IniFile.Get(File.ReadAllLines(Path.Combine(AppPaths.State, "selftest.ini")), "Sec", "K") == "0") Ok("INI-Original wiederhergestellt"); else Fail("INI nicht wiederhergestellt");
                }
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\ZeroOptimize", false);
            }
            catch (Exception ex) { Fail("Engine-Test", ex); }

            // 5b) 2.0: neue Dateiaktionen (Minecraft-/CS2-Format) an Testdateien + Frame-Pacing-Messung
            try
            {
                var mcf = Path.Combine(AppPaths.State, "selftest-options.txt");
                File.WriteAllLines(mcf, new[] { "version:3955", "enableVsync:true", "maxFps:120" });
                var kv = new KeyValueLineAction(mcf, "enableVsync", "false");
                var before = kv.Read(); kv.Write(kv.Desired(before));
                var okSet = KeyValueLineAction.Get(File.ReadAllLines(mcf), "enableVsync", ":") == "false";
                kv.Write(before);
                var okRev = KeyValueLineAction.Get(File.ReadAllLines(mcf), "enableVsync", ":") == "true" && File.ReadAllLines(mcf).Length == 3;
                if (okSet && okRev) Ok("KeyValueLineAction: setzen + zuruecksetzen"); else Fail("KeyValueLineAction fehlerhaft");
                File.Delete(mcf);

                var csf = Path.Combine(AppPaths.State, "selftest-cs2_video.txt");
                File.WriteAllLines(csf, new[] { "\"video.cfg\"", "{", "\t\"setting.mat_vsync\"\t\t\"1\"", "\t\"setting.r_low_latency\"\t\t\"0\"", "}" });
                var q = new QuotedKvAction(csf, "setting.mat_vsync", "0");
                var qb = q.Read(); q.Write(q.Desired(qb));
                var qSet = QuotedKvAction.Get(File.ReadAllLines(csf), "setting.mat_vsync") == "0" && File.ReadAllLines(csf)[2].StartsWith("\t\"setting.mat_vsync\"\t\t\"");
                q.Write(qb);
                var qRev = QuotedKvAction.Get(File.ReadAllLines(csf), "setting.mat_vsync") == "1";
                if (qSet && qRev) Ok("QuotedKvAction: setzen + zuruecksetzen (Format bleibt erhalten)"); else Fail("QuotedKvAction fehlerhaft");
                File.Delete(csf);

                var fp = Benchmark.BenchmarkRunner.FramePacingForTest(1.5);
                if (fp.p50 >= 0 && fp.p99 >= fp.p50) Ok($"Frame-Pacing 240 Hz: Median {fp.p50:0} µs, p99 {fp.p99:0} µs"); else Fail("Frame-Pacing-Messung ungueltig");
            }
            catch (Exception ex) { Fail("2.0-Aktionen", ex); }

            // 5c) Hintergrund-Optimierer, Gaming-Modus-Erkennung, Profile, Cover
            try
            {
                Monitoring.ProcGroup G(string name, int session, bool window = false, string path = "") => new() { Name = name, MinSession = session, HasWindow = window, Path = path, AnyProtected = Monitoring.ProcessMonitor.ProtectedNames.Contains(name) };
                var cases = new (Monitoring.ProcGroup g, bool canEnd, string expect)[]
                {
                    (G("csrss", 1), false, "Required"), (G("explorer", 1, true), false, ""), (G("MsMpEng", 0), false, "Required"), (G("vgc", 0), false, "Required"),
                    (G("nvcontainer", 1), false, "Required"), (G("svchost", 0), false, "Required"), (G("audiodg", 1), false, "Required"),
                    (G("GoogleUpdate", 1, false, @"C:\Program Files (x86)\Google\Update\GoogleUpdate.exe"), true, "Unneeded"),
                    (G("chrome", 1, false, @"C:\Program Files\Google\Chrome\Application\chrome.exe"), true, "Unneeded"),
                    (G("Discord", 1, false, @"C:\Users\x\AppData\Local\Discord\app\Discord.exe"), true, "Optional"),
                    (G("Discord", 1, true, @"C:\Users\x\AppData\Local\Discord\app\Discord.exe"), true, "InUse"),
                    (G("FortniteClient-Win64-Shipping", 1, true, "x"), false, "InUse"), (G("ZeroOptimize", 1, true), false, "Required"),
                    (G("msedgewebview2", 1), false, "Required"),
                };
                var bad = new List<string>();
                foreach (var (g, canEnd, expect) in cases)
                {
                    Monitoring.BackgroundOptimizer.Judge(g);
                    if (g.CanEnd != canEnd || (expect != "" && g.Verdict.ToString() != expect)) bad.Add($"{g.Name}: {g.Category}/{g.Verdict}/CanEnd={g.CanEnd}");
                }
                if (bad.Count == 0) Ok($"Prozess-Einstufung: {cases.Length} Faelle korrekt (System/Sicherheit/Anti-Cheat/Treiber geschuetzt)"); else Fail("Prozess-Einstufung: " + string.Join("; ", bad));
                var withGame = Monitoring.BackgroundOptimizer.Group(new[]
                {
                    new Monitoring.ProcInfo { Pid = 100001, Name = "VALORANT-Win64-Shipping", SessionId = 1, Status = Monitoring.ProcStatus.App, WindowTitle = "VALORANT" },
                    new Monitoring.ProcInfo { Pid = 100002, Name = "RiotClientServices", SessionId = 1, Status = Monitoring.ProcStatus.Background },
                    new Monitoring.ProcInfo { Pid = 100003, Name = "steamwebhelper", SessionId = 1, Status = Monitoring.ProcStatus.Background },
                });
                if (withGame.Where(g => g.Category == Monitoring.ProcCategory.Launcher).All(g => !g.CanEnd)) Ok("Launcher sind geschuetzt, solange ein Spiel laeuft");
                else Fail("Launcher waehrend eines Spiels beendbar");

                var (groups, snap) = await Monitoring.BackgroundOptimizer.SampleAsync();
                var unsafeEnd = groups.Where(g => g.CanEnd && (g.MinSession == 0 || g.AnyProtected)).Select(g => g.Name).ToList();
                if (unsafeEnd.Count == 0) Ok($"Live-Prozesse: {snap.Processes} Prozesse, {groups.Count} Apps, CPU {snap.CpuPct:0} %, RAM {snap.RamPct:0} %, Hintergrund-CPU {snap.BackgroundCpu:0.0} % – keine geschuetzten als beendbar");
                else Fail("Geschuetzte Prozesse als beendbar markiert: " + string.Join(", ", unsafeEnd));
                foreach (var g in groups.OrderByDescending(g => g.Ram).Take(25)) Report.Add($"       PROC {g.Name,-34} {g.Category,-13} {g.Verdict,-9} end={(g.CanEnd ? 1 : 0)} cpu={g.Cpu,5:0.0} ram={Fmt.Bytes(g.Ram),9} disk={Fmt.Bytes(g.Disk)}/s");
                var ops = await Monitoring.BackgroundOptimizer.AnalyzeAsync(groups);
                Ok($"Hintergrund-Analyse: {ops.Count} Moeglichkeiten, {ops.Count(o => o.Preselected)} vorausgewaehlt (nichts ausgefuehrt)");
                foreach (var o in ops) Report.Add($"       OPP  {o.Kind,-9} pre={(o.Preselected ? 1 : 0)} {o.Title} | {o.Impact}");
                var game = Games.GameAutoWatcher.FindRunningGame();
                Ok("Spielerkennung: " + (game.game == null ? "kein Spiel laeuft" : $"{game.game.Name} (PID {game.pid})"));

                // Profil: Export -> Datei -> Import -> Vorschau (wendet nichts an)
                var pf = Path.Combine(AppPaths.State, "selftest-profile.zoprofile.json");
                var prof = TweakProfile.Export();
                prof.Tweaks.Add(new ProfileEntry { Id = "win.widgets", NameDe = "Widgets", NameEn = "Widgets" });
                prof.Tweaks.Add(new ProfileEntry { Id = "does.not.exist", NameDe = "X", NameEn = "X" });
                TweakProfile.Save(pf, prof);
                var loaded = TweakProfile.Load(pf);
                var preview = await TweakProfile.PreviewAsync(loaded);
                File.Delete(pf);
                var missing = preview.FirstOrDefault(i => i.Entry.Id == "does.not.exist");
                if (missing?.State == ImportState.NotAvailable && preview.Count == loaded.Tweaks.Count)
                    Ok($"Profil-Roundtrip: {loaded.Tweaks.Count} Eintraege, Vorschau " + string.Join(", ", preview.GroupBy(i => i.State).Select(g => $"{g.Key}={g.Count()}")));
                else Fail("Profil-Roundtrip fehlerhaft");
                try { File.WriteAllText(pf, "{\"Format\":\"x\"}"); TweakProfile.Load(pf); Fail("Ungueltiges Profil wurde akzeptiert"); }
                catch (InvalidDataException) { Ok("Ungueltiges Profil wird abgelehnt"); }
                finally { File.Delete(pf); }

                // Speicher-Analyse (nur lesen)
                var drives = Monitoring.StorageAnalyzer.Drives();
                Ok("Laufwerke: " + string.Join(", ", drives.Select(d => $"{d.Name} {d.Pct:0}% ({Fmt.Bytes(d.Free)} frei)")));
                var known = await Monitoring.StorageAnalyzer.ScanKnownAsync(CancellationToken.None);
                Ok($"Platzfresser: {known.Count} Bereiche, " + string.Join(", ", known.Take(6).Select(k => $"{k.Name}={Fmt.Bytes(k.Bytes)}")));
                var sp = new Monitoring.ScanProgress();
                var (troot, tfiles) = await Monitoring.StorageAnalyzer.ScanFolderAsync(Path.GetTempPath(), sp, CancellationToken.None);
                var childSum = troot.Children.Sum(c => c.Bytes);
                if (troot.Files == sp.Files && (troot.Children.Count == 0 || childSum == troot.Bytes)) Ok($"Ordner-Analyse TEMP: {Fmt.Bytes(troot.Bytes)} in {troot.Files} Dateien, groesste: {tfiles.FirstOrDefault()?.Bytes ?? 0} B");
                else Fail($"Ordner-Analyse inkonsistent: {troot.Bytes} vs Kinder {childSum}");

                var covers = new[] { "fortnite", "valorant", "gta" }.Select(k => $"{k}={UI.TileImages.Covers(k).Count}").ToList();
                if (new[] { "fortnite", "valorant", "gta" }.All(k => UI.TileImages.Covers(k).Count > 0)) Ok("Eingebettete Cover: " + string.Join(", ", covers));
                else Fail("Cover fehlen: " + string.Join(", ", covers));
            }
            catch (Exception ex) { Fail("Hintergrund/Profile", ex); }

            // 6) Oberflaeche: alle Seiten im Standard-Design rendern (Nutzereinstellungen werden danach wiederhergestellt)
            var origTheme = AppSettings.Current.Theme; var origLogo = AppSettings.Current.LogoColor;
            AppSettings.Current.Theme = "DefaultDark"; AppSettings.Current.LogoColor = "Theme";
            UI.Themes.ThemeManager.Apply("DefaultDark");
            try
            {
                var login = new LoginWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = 0, ShowActivated = false };
                login.Show();
                await Task.Delay(1200);
                Shot(login, outDir, "00-login");
                login.Hide();

                var main = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = 0, ShowActivated = false };
                Application.Current.MainWindow = main;
                main.Show();
                await Task.Delay(6500);
                Shot(main, outDir, "01-info-overview");
                var shots = new (string page, object? arg, string file, int wait)[]
                {
                    ("info", "processes", "02-info-processes", 3500), ("info", "benchmark", "03-info-benchmark", 800), ("info", "analysis", "04-info-analysis", 800),
                    ("tweak", null, "05-tweak-tiles", 2000),
                    ("tweak", "Wasd", "06-tweak-wasd", 3500), ("tweak", "Network", "07-tweak-network", 9000), ("tweak", "Windows", "08-tweak-windows", 4500),
                    ("tweak", "Fps", "09-tweak-fps", 4000), ("tweak", "Fortnite", "10-tweak-fortnite", 3000), ("tweak", "Valorant", "11-tweak-valorant", 5000),
                    ("tweak", "Gta", "12-tweak-gta", 3000), ("tweak", "Other", "13-tweak-other", 3000),
                    ("tweak", "search:maus", "13b-tweak-search", 3000), ("tweak", "tiles", "13c-tweak-tiles-badges", 1500),
                    ("storage", null, "13g-storage", 9000), ("background", "processes", "13d-background", 5000), ("background", "analysis", "13e-background-analysis", 800),
                    ("remove", null, "14-remove", 1500), ("extras", "overlay", "15-extras-overlay", 2500), ("extras", "controller", "16-extras-controller", 2500),
                    ("extras", "gamemode", "17-extras-gamemode", 3000), ("games", null, "18-games", 5000), ("settings", null, "19-settings", 1500),
                };
                foreach (var (page, arg, file, wait) in shots)
                {
                    try
                    {
                        main.Navigate(page, arg);
                        await Task.Delay(wait);
                        Shot(main, outDir, file);
                    }
                    catch (Exception ex) { Fail("Seite " + file, ex); }
                }
                // Analyse ausfuehren und Ergebnis rendern
                try
                {
                    var rep = await AnalysisEngine.RunAsync(null, includeNetwork: true);
                    Ok($"Analyse: Score {rep.HealthScore}, {rep.Recommendations.Count} Empfehlungen, {rep.Findings.Count} Befunde");
                    foreach (var f in rep.Findings) Report.Add($"       FINDING {f.Area,-8} {f.Severity,-8} {f.Text.De}");
                    foreach (var r in rep.Recommendations) Report.Add($"       REC {r.Def.Id,-50} score={r.Score} pot={r.Potential} {r.Status.Rec.Reason.De}");
                    main.Navigate("info", "analysis");
                    await Task.Delay(1500);
                    Shot(main, outDir, "20-info-analysis-report");
                }
                catch (Exception ex) { Fail("Analyse", ex); }
                try
                {
                    main.Navigate("background", null);
                    await Task.Delay(300);
                    if (main.CurrentPage is Views.Pages.BackgroundPage bp) { await bp.AnalyzeForTestAsync(); await Task.Delay(800); Shot(main, outDir, "13f-background-review"); }
                }
                catch (Exception ex) { Fail("Hintergrund-Auswahl", ex); }
                // Theme-Wechsel
                foreach (var th in UI.Themes.ThemeManager.ThemeIds.Where(x => x is not ("DefaultDark" or "Custom")))
                {
                    UI.Themes.ThemeManager.Apply(th);
                    main.Navigate("tweak", "tiles");
                    await Task.Delay(1100);
                    Shot(main, outDir, "21-theme-" + th.ToLowerInvariant());
                    if (th is "Halloween" or "Winter" or "Christmas")
                    {
                        main.Navigate("settings", null);
                        await Task.Delay(1100);
                        Shot(main, outDir, "21-theme-" + th.ToLowerInvariant() + "-settings");
                    }
                }
                main.ForceClose();
            }
            catch (Exception ex) { Fail("UI", ex); }
            finally
            {
                AppSettings.Current.Theme = origTheme; AppSettings.Current.LogoColor = origLogo;
                AppSettings.Save(); // Auswahl des Nutzers sicher erhalten, falls waehrend des Tests gespeichert wurde
                UI.Themes.ThemeManager.Apply(origTheme);
            }
        }
    }

    private static void Shot(Window w, string dir, string name)
    {
        try
        {
            w.UpdateLayout();
            var root = (FrameworkElement)w.Content;
            var width = (int)Math.Max(1, root.ActualWidth); var height = (int)Math.Max(1, root.ActualHeight);
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle((Brush)Application.Current.Resources["Brush.Bg"], null, new Rect(0, 0, width, height));
                dc.DrawRectangle(new VisualBrush(root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height), Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, width, height));
            }
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(dir, name + ".png"));
            enc.Save(fs);
            Ok("Screenshot " + name);
        }
        catch (Exception ex) { Fail("Screenshot " + name, ex); }
    }
}
#endif
