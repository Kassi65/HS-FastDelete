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
AppCopyright=Copyright © 2026 HubeSoft – MIT License
AppComments={cm:AppComment}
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

; Sprachauswahl beim Start, vorausgewählt ist die Windows-Sprache; die erste (Englisch) gilt als Rückfall
ShowLanguageDialog=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[CustomMessages]
en.AppComment=Delete files and folders in a flash – permanently or to the Recycle Bin
de.AppComment=Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb
es.AppComment=Elimine archivos y carpetas a toda velocidad, de forma definitiva o a la papelera
fr.AppComment=Supprimer fichiers et dossiers en un éclair – définitivement ou vers la Corbeille
; Menütext im Explorer – muss zu „Menue_Kontext“ in den Texten des Programms passen
en.MenuText=Delete with HS-FastDelete
de.MenuText=Mit HS-FastDelete löschen
es.MenuText=Eliminar con HS-FastDelete
fr.MenuText=Supprimer avec HS-FastDelete
en.TaskExplorer=Add “Delete with HS-FastDelete” to the Explorer context menu (right-click)
de.TaskExplorer=„Mit HS-FastDelete löschen“ im Kontextmenü des Explorers (Rechtsklick) eintragen
es.TaskExplorer=Añadir «Eliminar con HS-FastDelete» al menú contextual del Explorador (clic derecho)
fr.TaskExplorer=Ajouter « Supprimer avec HS-FastDelete » au menu contextuel de l’Explorateur (clic droit)
en.PresetType=HS-FastDelete preset
de.PresetType=HS-FastDelete-Vorgabe
es.PresetType=Lista guardada de HS-FastDelete
fr.PresetType=Préréglage HS-FastDelete

[Tasks]
Name: "explorermenu"; Description: "{cm:TaskExplorer}"; GroupDescription: "Explorer:"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "{cm:AppComment}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "{cm:AppComment}"; Tasks: desktopicon

; Kontextmenü (klassisch; Windows 11: „Weitere Optionen anzeigen“). HKA = HKCU bei Installation für den
; aktuellen Benutzer, HKLM bei Installation für alle Benutzer. Mehrfachauswahl sammelt das Programm selbst.
[Registry]
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:MenuText}"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExe}"",0"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\*\shell\HS-FastDelete\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" /explorer ""%1"""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:MenuText}"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExe}"",0"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\HS-FastDelete\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" /explorer ""%1"""; Tasks: explorermenu

; Vorgaben (*.fdel): Doppelklick öffnet sie in HS-FastDelete (gelöscht wird erst nach Klick auf „Löschen“)
Root: HKA; Subkey: "Software\Classes\.fdel"; ValueType: string; ValueName: ""; ValueData: "HubeSoft.FastDelete.Vorgabe"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\HubeSoft.FastDelete.Vorgabe"; ValueType: string; ValueName: ""; ValueData: "{cm:PresetType}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\HubeSoft.FastDelete.Vorgabe\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\HubeSoft.FastDelete.Vorgabe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""

[UninstallRun]
; auch einen im Programm (Menü Extras) gesetzten Eintrag des Benutzers entfernen
Filename: "{app}\{#CliExe}"; Parameters: "/contextmenu:off"; Flags: runhidden; RunOnceId: "KontextmenueAus"

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
