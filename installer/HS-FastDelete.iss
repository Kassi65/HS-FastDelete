; Inno-Setup-Skript für HS-FastDelete (Inno Setup 6).
; Wird von build.ps1 aufgerufen, das Version und Quellordner übergibt:
;   ISCC.exe /DAppVersion=1.0.0 /DSourceDir=<Paketordner> /DOutputDir=<dist> HS-FastDelete.iss

#ifndef AppVersion
  #error AppVersion fehlt – bitte über build.ps1 bauen.
#endif
#ifndef SourceDir
  #error SourceDir fehlt – bitte über build.ps1 bauen.
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

#define AppName "HS-FastDelete"
#define AppExe  "HS-FastDelete.exe"
#define CliExe  "HS-fDel.exe"
#define MenuText "Mit HS-FastDelete löschen"

[Setup]
; Die AppId darf sich nach der ersten Veröffentlichung nie mehr ändern – sie verbindet Updates und
; Deinstallation mit früheren Versionen. Neues-Programm.ps1 setzt für jedes Programm eine eigene.
AppId={{8BD5A1A3-165D-40C8-A6A5-3DF6C5929C59}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=HubeSoft
AppPublisherURL=https://hubesoft.de
AppSupportURL=https://hubesoft.de/projekte/hs-fastdelete/
AppCopyright=Copyright © 2026 HubeSoft – MIT-Lizenz
AppComments=Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb
VersionInfoVersion={#AppVersion}
VersionInfoCompany=HubeSoft
VersionInfoDescription={#AppName} Setup
VersionInfoProductName={#AppName}

; Ohne Administratorrechte für den aktuellen Benutzer installieren;
; im Dialog kann man stattdessen „für alle Benutzer“ wählen (dann mit Adminrechten).
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\HubeSoft\{#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}

; 64-Bit-Programm
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

LicenseFile=..\LICENSE.txt
SetupIconFile=..\src\HSFastDelete\app.ico
WizardStyle=modern
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}_Setup
Compression=lzma2/max
SolidCompression=yes
; Läuft die App beim Update noch, wird sie zum Schließen aufgefordert
CloseApplications=yes
; Dateizuordnung .fdel (Vorgaben) – Explorer-Symbole neu laden
ChangesAssociations=yes

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "explorermenu"; Description: "„{#MenuText}“ im Kontextmenü des Explorers (Rechtsklick) eintragen"; GroupDescription: "Explorer:"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb"; Tasks: desktopicon

; Kontextmenü (klassisch; Windows 11: „Weitere Optionen anzeigen“). HKA = HKCU bei Installation für den
; aktuellen Benutzer, HKLM bei Installation für alle Benutzer. Mehrfachauswahl sammelt das Programm selbst.
[Registry]
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{#MenuText}"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExe}"",0"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" /explorer ""%1"""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{#MenuText}"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExe}"",0"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" /explorer ""%1"""; Tasks: explorermenu

; Vorgaben (*.fdel): Doppelklick öffnet sie in HS-FastDelete (gelöscht wird erst nach Klick auf „Löschen“)
Root: HKA; Subkey: "Software\Classes\.fdel"; ValueType: string; ValueName: ""; ValueData: "HubeSoft.FastDelete.Vorgabe"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\HubeSoft.FastDelete.Vorgabe"; ValueType: string; ValueName: ""; ValueData: "HS-FastDelete-Vorgabe"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\HubeSoft.FastDelete.Vorgabe\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\HubeSoft.FastDelete.Vorgabe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""

[UninstallRun]
; auch einen im Programm (Menü Extras) gesetzten Eintrag des Benutzers entfernen
Filename: "{app}\{#CliExe}"; Parameters: "/kontextmenue:aus"; Flags: runhidden; RunOnceId: "KontextmenueAus"

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
