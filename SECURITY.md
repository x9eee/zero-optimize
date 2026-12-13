# Sicherheit

## Admin-Zugang

Der Admin-Key wird **nie** im Klartext gespeichert oder in den Quellcode geschrieben.

- Gespeichert wird eine `AdminConfig` (JSON) mit
  - `hash`: PBKDF2-HMAC-SHA256 (600.000 Iterationen, 16-Byte-Salt) des Keys,
  - `cipher`/`nonce`/`tag`: der private ECDSA-P-256-Signaturschlüssel für Lizenzen, verschlüsselt mit AES-256-GCM; der AES-Schlüssel wird mit einem zweiten Salt per PBKDF2 aus dem Admin-Key abgeleitet,
  - `publicKey`: der öffentliche Schlüssel zur Lizenzprüfung.
- Quelle (Priorität): `%LOCALAPPDATA%\ZeroOptimize\state\admin.json` (nach Key-Änderung) → eingebettete Ressource `Config/admin-seed.json` (nur im eigenen Build) → Erstkonfiguration beim ersten Start.
- `src/ZeroOptimize/Config/admin-seed.json` ist per `.gitignore` ausgeschlossen. Öffentliche Builds aus dem Repository enthalten daher **keinen** Admin-Zugang; wer die App baut, legt beim ersten Start seinen eigenen Key fest.
- Nach 5 Fehlversuchen wird der Login mit exponentiell wachsender Wartezeit gesperrt.
- Sicherheitsrelevante Admin-Aktionen (Key ändern, Lizenzen ausstellen, Hochrisiko-Freigabe) verlangen eine erneute Eingabe des Admin-Keys.
- **Empfehlung:** Den initialen Entwicklungs-Key nach dem ersten Login unter *SETTINGS → Admin-Einstellungen → Admin-Key ändern* ersetzen. Bereits ausgestellte Lizenzen bleiben gültig, weil der Signaturschlüssel erhalten bleibt.

## Lizenzschlüssel

- Inhalt: Version, Edition, Ausstellungsdatum, optionales Ablaufdatum, Seriennummer, Name des Lizenznehmers.
- Signatur: ECDSA P-256 / SHA-256 (IEEE P1363), Kodierung Crockford-Base32 mit Präfix `ZERO-`.
- Prüfung vollständig offline mit dem öffentlichen Schlüssel; Manipulation einzelner Zeichen macht die Signatur ungültig.
- „Angemeldet bleiben“ speichert den Schlüssel mit Windows DPAPI (nur für den aktuellen Windows-Benutzer lesbar).
- Hinweis: Wie bei jeder Offline-Lizenzierung in Open-Source-Software kann ein Angreifer mit Zugriff auf den Quellcode die Prüfung entfernen. Die Lizenz schützt den Vertrieb deiner Builds, nicht den Quellcode.

## Rechteerhöhung

ZERO startet ohne Administratorrechte (`asInvoker`). Erst wenn ein Tweak sie braucht, wird per UAC neu gestartet; die Sitzung wird über eine DPAPI-geschützte, 60 Sekunden gültige Übergabedatei übernommen.

## Schutz des Systems

`SafetyGuard` verweigert Änderungen an Sicherheits-, Kern- und Anti-Cheat-Diensten sowie an geschützten Registry-Pfaden (Defender, Firewall, Update, SmartScreen, Kernisolierung …). Prozesse von Windows, Sicherheitssoftware, Treibern und Anti-Cheat werden im Game Mode und in der Prozessliste nie beendet.

## Lücken melden

Bitte Sicherheitsprobleme nicht als öffentliches Issue melden, sondern über die private „Report a vulnerability“-Funktion von GitHub (Security Advisories) des Repositorys. Wir antworten so schnell wie möglich.
