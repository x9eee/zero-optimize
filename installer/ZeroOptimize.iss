; ============================================================
;  ZERO OPTIMIZE - Setup (Inno Setup 6)
;  Wird von tools\build.ps1 (Release) automatisch kompiliert:
;    release\ZeroOptimize-Setup-<Version>.exe
;  - Installationspfad waehlbar, Desktop-Verknuepfung optional
;  - Standard: Installation fuer den aktuellen Benutzer (keine Adminrechte noetig),
;    auf Wunsch fuer alle Benutzer
;  - Updates: neue Setup-Version einfach drueberinstallieren (gleiche AppId)
;  - Saubere Deinstallation; persoenliche Daten und Tweak-Sicherungen bleiben
;    standardmaessig erhalten (damit Tweaks spaeter noch rueckgaengig gemacht werden koennen)
; ============================================================

#define AppName "ZERO OPTIMIZE"
#define AppExe "ZeroOptimize.exe"
#define AppSource AddBackslash(SourcePath) + "..\release\ZeroOptimize.exe"
#define AppVersion GetVersionNumbersString(AppSource)
#define AppVersionShort Copy(AppVersion, 1, RPos(".", AppVersion) - 1)

[Setup]
AppId={{D352ABE5-0288-4670-8371-76B9AC87B1DB}
AppName={#AppName}
AppVersion={#AppVersionShort}
AppVerName={#AppName} {#AppVersionShort}
AppPublisher=ZERO OPTIMIZE
AppCopyright=ZERO OPTIMIZE · MIT
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\ZERO OPTIMIZE
DefaultGroupName=ZERO OPTIMIZE
DisableProgramGroupPage=yes
UsePreviousAppDir=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
#if Ver >= EncodeVer(6, 3, 0)
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#else
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
#endif
MinVersion=10.0.17763
OutputDir=..\release
OutputBaseFilename=ZeroOptimize-Setup-{#AppVersionShort}
SetupIconFile=..\src\ZeroOptimize\Assets\zero.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
WizardImageFile=wizard.bmp,wizard-2x.bmp
WizardSmallImageFile=wizard-small.bmp,wizard-small-2x.bmp
WizardImageStretch=no
Compression=lzma2/max
SolidCompression=yes
AppMutex=ZeroOptimize.SingleInstance.v1
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
LicenseFile=..\LICENSE
ShowLanguageDialog=auto

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
de.TweaksStayActive=Hinweis: Angewendete Tweaks bleiben nach der Deinstallation aktiv.%n%nWenn du den Originalzustand von Windows möchtest, nimm sie vorher in ZERO OPTIMIZE unter „Entfernen“ (Tweak Remover) zurück.%n%nTrotzdem jetzt deinstallieren?
en.TweaksStayActive=Note: Applied tweaks stay active after uninstalling.%n%nIf you want Windows' original state, revert them first in ZERO OPTIMIZE under "Remove" (Tweak Remover).%n%nUninstall now anyway?
de.DeleteData=Sollen auch deine persönlichen Daten gelöscht werden (Einstellungen, gespeicherte Anmeldung, Protokolle und Tweak-Sicherungen)?%n%nEmpfehlung: Nein – mit den Sicherungen kannst du angewendete Tweaks nach einer Neuinstallation weiterhin rückgängig machen.
en.DeleteData=Also delete your personal data (settings, saved sign-in, logs and tweak backups)?%n%nRecommended: No – with the backups you can still revert applied tweaks after reinstalling.
de.Upgrade=ZERO OPTIMIZE ist bereits installiert (Version %1) und wird aktualisiert. Deine Einstellungen bleiben erhalten.
en.Upgrade=ZERO OPTIMIZE is already installed (version %1) and will be updated. Your settings are kept.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#AppSource}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
; Update aus ZERO heraus (/relaunch=1): nach dem stillen Update automatisch neu starten
Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Flags: nowait; Check: IsRelaunch

[UninstallDelete]
; Nur Dateien, die das Programm selbst im Installationsordner anlegen koennte (z. B. portabler Modus)
Type: files; Name: "{app}\zero.portable"

[Code]
function IsRelaunch(): Boolean;
begin
  Result := ExpandConstant('{param:relaunch|0}') = '1';
end;

function PrevVersion(): String;
var
  Key: String;
begin
  Result := '';
  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{D352ABE5-0288-4670-8371-76B9AC87B1DB}_is1';
  if not RegQueryStringValue(HKCU, Key, 'DisplayVersion', Result) then
    RegQueryStringValue(HKLM, Key, 'DisplayVersion', Result);
end;

function InitializeSetup(): Boolean;
var
  Prev: String;
begin
  Result := True;
  Prev := PrevVersion();
  if (Prev <> '') and not WizardSilent and not IsRelaunch() then
    MsgBox(FmtMessage(CustomMessage('Upgrade'), [Prev]), mbInformation, MB_OK);
end;

function InitializeUninstall(): Boolean;
begin
  Result := True;
  if not UninstallSilent then
    Result := MsgBox(CustomMessage('TweaksStayActive'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    // "Mit Windows starten" entfernen, damit kein verwaister Autostart-Eintrag bleibt
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ZeroOptimize');
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\ZeroOptimize');
    if DirExists(DataDir) and not UninstallSilent then
      if MsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
  end;
end;
