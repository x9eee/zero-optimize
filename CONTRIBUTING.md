# Mitwirken an ZERO OPTIMIZE

Danke für dein Interesse! ZERO OPTIMIZE lebt davon, dass jede Optimierung nachvollziehbar, sicher und umkehrbar ist.
Bitte halte dich an die folgenden Regeln.

## Grundregeln für Tweaks

1. **Symmetrisch.** Jeder Tweak besteht aus `TweakAction`s, die *lesen*, *Zielwert bestimmen*, *schreiben*, *vergleichen* und *formatieren* können. Der Originalzustand wird vor dem Schreiben im Journal gespeichert. Ein Tweak ohne sauberes Zurücksetzen wird nicht aufgenommen.
2. **Begründet.** Beschreibung, erwarteter Nutzen, Risiko (`Low/Medium/High`), Potenzial und **Evidenz** (`Measurable`, `Expected`, `NotMeasurable`) müssen ehrlich gesetzt werden. Keine Versprechen wie „+30 % FPS“ oder „weniger Ping“.
3. **Systemabhängig.** Implementiere `Compatibility` (Windows-Build, Hardware, Treiber, Laptop/Desktop) und `Recommend` (Score + Begründung) auf Basis des `SystemContext`.
4. **Keine Sicherheitseingriffe.** Verboten sind u. a.: Defender, Firewall, SmartScreen, UAC, Windows Update, BITS, Kryptodienste, VBS/HVCI, Spectre/Meltdown-Mitigations, Anti-Cheat (Vanguard, EAC, BattlEye, FACEIT …), Treiberlöschung, BIOS/Firmware. Der `SafetyGuard` blockiert viele dieser Ziele – erweitere die Deny-Listen, nicht die Ausnahmen.
5. **Keine Mythen.** Tweaks ohne belegte Wirkung (siehe [docs/TWEAKS.md](docs/TWEAKS.md#bewusst-ausgeschlossen)) werden abgelehnt.
6. **Zweisprachig.** Alle Texte als `LText` bzw. Schlüssel in `Localization/Strings.cs` (Deutsch + Englisch).

## Ablauf

1. Issue eröffnen (Bug oder Tweak-Vorschlag mit Quelle/Begründung).
2. Fork → Branch → Änderung → `build.cmd dev` muss fehlerfrei bauen.
3. Debug-Selbsttest ausführen: `build\dev\ZeroOptimize.exe --selftest build\selftest` und `report.txt` prüfen.
4. Den Tweak auf einem echten System anwenden **und** zurücksetzen; im Pull Request beschreiben, auf welchem Windows-Build getestet wurde.
5. `CHANGELOG.md` ergänzen.

## Code-Stil

- C# mit `Nullable` aktiviert, keine `ImplicitUsings` (siehe `GlobalUsings.cs`), 4 Leerzeichen.
- Keine blockierenden Aufrufe im UI-Thread – WMI/Registry/Prozessaufrufe über `Task.Run`.
- Fehler protokollieren (`Log.Error`), nie verschlucken, ohne den Nutzer zu informieren.
- Keine neuen Online-Abhängigkeiten ohne vorherige Diskussion.

## Sicherheitslücken

Bitte **nicht** öffentlich melden – siehe [SECURITY.md](SECURITY.md).
