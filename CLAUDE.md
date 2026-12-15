# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Überblick

HS-FastDelete, kurz HS-fDel (Hersteller: HubeSoft, https://hubesoft.de; MIT-Lizenz), löscht Dateien und Ordnerbäume deutlich schneller als der Windows-Explorer – endgültig oder in den Papierkorb (Netzlaufwerke und Wechseldatenträger nur endgültig). Bedienung per Oberfläche, Befehlszeile und Explorer-Kontextmenü. Aufbau, Design und Auslieferung folgen dem HubeSoft-Design aus `D:\Claude\HS-CoopDesign` (Richtlinien: `DESIGN.md` dort) und der Struktur von HS-Backup (`D:\Claude\HS-Backup`: Core/Oberfläche/Befehlszeile/Tests). Öffentliches GitHub-Repository `Kassi65/HS-FastDelete`; Commits mit der GitHub-noreply-Adresse, nicht der privaten E-Mail. Das Design-Repository HS-CoopDesign ist privat und wird nirgends öffentlich verlinkt.

- C# für **.NET Framework 4.8**, `PlatformTarget x64`, SDK-Projektformat, `LangVersion latest`. Version, Hersteller, Copyright und Lizenz stehen nur in `src\Directory.Build.props`.
- `src\HSFastDelete.Core\` – `HSFastDelete.Core.dll` ohne UI (Typen `public`, `InternalsVisibleTo` für die Tests, `AllowUnsafeBlocks`):
  - `DeleteEngine.cs` – endgültiges Löschen (siehe „Löschmotor“).
  - `RecycleBin.cs` – Papierkorb (siehe unten); `TreeSize.cs` – parallele Größenermittlung für die `$I`-Datei.
  - `NativeMethods.cs` – `Nt` (ntdll: `NtOpenFile`, `NtQueryDirectoryFile`, `NtSetInformationFile`, NT-Pfade `\??\…`) und `Kernel32`.
  - `PathRules.cs` – Normalisieren, Laufwerksart (`CanRecycle` nur bei `DRIVE_FIXED`), Schutzliste (`ProtectedReason`: Laufwerks-/Freigabewurzeln, Windows-Ordner samt Inhalt, Programme, Benutzerprofil und dessen Hauptordner, `$RECYCLE.BIN`, `System Volume Information`), Platzhalter, `AutoParallel`.
  - `CliOptions.cs` – Parser und Hilfetext von `HS-fDel.exe` (testbar); `PreparePaths` fasst doppelte/verschachtelte Pfade zusammen.
  - `ExplorerIntegration.cs` – Kontextmenü „Mit HS-FastDelete löschen“ in `HKCU\Software\Classes\{*,Directory}\shell\HS-FastDelete` (klassisches Menü; Win11 unter „Weitere Optionen anzeigen“), `command = "<exe>" /explorer "%1"`, `MultiSelectModel=Player`.
  - `DeleteJob.cs` – Vorgabe `*.fdel` (UTF-8 mit BOM; Kopfzeilen `#Loeschart`, `#Parallel`, `#Schliessen`, `#Wiederholungen`, Kommentare `#` ohne `=`, danach je Zeile ein Pfad bzw. Muster). Fehlt ein Schlüssel, gilt der Standard – rückwärtskompatibel halten.
  - `JobRunner.cs` – gemeinsamer Ablauf für Oberfläche und Befehlszeile: Einträge auflösen (Platzhalter), nicht Vorhandenes = `Uebersprungen` (kein Fehler, Exitcode 0), Geschütztes = Fehler, verschachtelte Pfade zusammenfassen, aufteilen in Papierkorb/endgültig (`PermanentWithoutBin` nur nach Rückfrage – automatische Läufe löschen Netzpfade bei Löschart Papierkorb nie endgültig), Ergebnis je Eintrag (`EntryResult`, gleiche Reihenfolge wie die Einträge). `RunOptions.Retries` (0–`MaxRetries` = 100): nach dem Erstlauf weitere Durchläufe (`RunPass`) nur für Einträge mit `Retryable` (Fehler beim Löschen selbst, nicht „geschützt“/„kein Papierkorb“), Pause `RetryPauseMs` (1 s), bis keine Fehler mehr; Summen über alle Durchläufe, Fehlerliste = letzter Durchlauf, `Passes`/`FirstPassErrors` fürs Protokoll, `RunProgress.Pass` für die Anzeige. Befehlszeile `/wiederholen:<n>`.
  - `DeleteLog.cs` – Protokoll je Lauf in `%LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle\<Datum_Uhrzeit>_<Vorgabe|Aufruf>.txt`, höchstens 200 werden aufbewahrt.
  - `AppInfo.cs`, `Format.cs` – Programmangaben (auch `LogFolder`); deutsche Zahlen/Größen/Dauer.
- `src\HSFastDelete\` – Oberfläche `HS-FastDelete.exe`: `Program.cs` (Start: ohne Parameter die zuletzt verwendete Vorgabe aus `Settings.LoadLastJob`; `Vorgabe.fdel [/auto]` öffnet bzw. führt sofort aus und schließt; `/explorer` → `SingleInstance`, **nie** eine Vorgabe), `SingleInstance.cs` (Explorer startet je markiertem Element einen Prozess; der erste wird per Mutex Sammler mit Named Pipe, die anderen schicken ihre Pfade und beenden sich; gesammelt wird, bis 350 ms nichts mehr kommt), `MainForm.cs`, `FolderPicker.cs` (IFileOpenDialog mit Mehrfachauswahl), `Settings.cs` (`Darstellung`, `Loeschart`, `Parallel` und `Wiederholungen` als Voreinstellung ohne Vorgabe, `Rueckfrage` und `SchreibschutzAufheben` (Menü Extras), `LetzteVorgabe` – gemerkt beim Öffnen/Speichern, nicht bei `/auto` und nicht aus dem Explorer). `MainForm` markiert eine geöffnete Vorgabe bei Änderungen als geändert (Titel „*“), speichert sie vor einem Lauf automatisch und fragt beim Schließen/Neu/Öffnen nach; „Protokoll anzeigen“ öffnet das letzte Protokoll, `Design\` (aus HS-CoopDesign, hier nicht ändern).
- `src\HSFastDelete.Cli\` – Konsole `HS-fDel.exe` (`Program.cs`): erstes Argument `*.fdel` = Vorgabe (Schalter überschreiben sie), `/speichern:<Datei>` legt eine an, `/keinprotokoll`; direkt angegebene Pfade werden streng geprüft (fehlend = Exitcode 3), Pfade einer Vorgabe nicht. Standard Papierkorb, `/endgueltig` fragt j/n (außer `/ja`; ohne Konsole Pflicht), Strg+C = sauberer Abbruch, `Plain()` für Codepage 850. Exitcodes 0 ok, 1 Fehler, 2 abgebrochen, 3 ungültig (auch: Netzpfad mit Papierkorb, geschützter Pfad).
- `tests\HSFastDelete.Tests\` – xUnit mit echten Dateien in `%TEMP%\hsfdel_test_*` (Junctions per `mklink /J`, Pfade > 260 Zeichen, gesperrte Dateien, Papierkorb – eigene Einträge werden danach aus dem Papierkorb entfernt).
- `tools\Benchmark.ps1` (ruft `HS-fDel.exe` mit `/keinprotokoll` auf) – Zeitmessung gegen den Explorer (Windows-Shell `SHFileOperation` über `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory`, derselbe Motor wie Entf/Umschalt+Entf), `rd /s /q` und HS-fDel; `-Varianten` vergleicht Löschmethoden und Threadzahl. Mit `powershell.exe` (5.1) ausführen.
- `installer\HS-FastDelete.iss` – Inno Setup 6, Aufgabe „Kontextmenü“ (Registry unter `HKA`), Dateizuordnung `.fdel` → `HubeSoft.FastDelete.Vorgabe` (öffnet, führt nicht aus), Deinstallation ruft `HS-fDel.exe /kontextmenue:aus`. `AppId` nie ändern.
- `tools\New-AppIcon.ps1` – Symbol (Papierkorb mit orangem Blitz), `tools\Screenshot.ps1`, `tools\Pruefe-Barrierefreiheit.ps1`.

## Löschmotor (`DeleteEngine`)

- Jeder Ordner wird **einmal** mit `NtOpenFile` geöffnet (`LIST_DIRECTORY | DELETE`, `FILE_OPEN_REPARSE_POINT`; bewusst ohne `FILE_OPEN_FOR_BACKUP_INTENT`, das je Öffnen eine Privilegienprüfung kostet) und mit `NtQueryDirectoryFile(FileFullDirectoryInformation)` in 64-KB-Blöcken gelesen. `EaSize` enthält bei Reparse-Points den Tag.
- Dateien werden **relativ zum Ordner-Handle** geöffnet (`OBJECT_ATTRIBUTES.RootDirectory`) und per `FileDispositionInformationEx` mit `DELETE | POSIX_SEMANTICS | IGNORE_READONLY_ATTRIBUTE` gelöscht. Kennt das Dateisystem das nicht (FAT, manche SMB-Server: `STATUS_INVALID_PARAMETER`/`NOT_SUPPORTED`), wird für den Rest des Laufs auf `FileDispositionInformation` umgeschaltet; Schreibschutz wird dann per `FileBasicInformation` entfernt. Samba-Server (FRITZ!Box-NAS) ignorieren `IGNORE_READONLY` und melden bei schreibgeschützten Dateien `STATUS_ACCESS_DENIED` (lokal: `STATUS_CANNOT_DELETE`) – dann `ClearReadOnly` (Handle nur mit `FILE_WRITE_ATTRIBUTES`) und erneut `TryDelete`; bei „Zugriff verweigert“ nur, wenn die Datei laut Ordnerliste schreibgeschützt ist (sonst bleiben Attribute unangetastet). Typisch: `.git\objects`.
- **Schreibschutz (`DeleteOptions.DeleteReadOnly`, Standard false):** Dateien mit `FILE_ATTRIBUTE_READONLY` (laut Ordnerliste bzw. `GetFileAttributes` bei Wurzel-Dateien) werden ohne die Option gar nicht angefasst (`KeepReadOnly`: Ordner `Failed`, aber **kein** Fehler; Zähler `ItemResult.ReadOnlyKept` an der Wurzel). Ein Element, das nur deswegen stehen bleibt, hat `Error == null` (`HasErrorsUnder`). `JobRunner` macht daraus `EntryStatus.Teilweise` (Exitcode 0, nicht `Retryable`). Alle schreibgeschützten Dateien (gelöscht oder nicht, max. 5000) stehen in `ReadOnlyFiles` und im Protokoll. Gilt nur beim endgültigen Löschen, nicht beim Papierkorb. Oberfläche: Extras-Menüpunkt, `Settings` `SchreibschutzAufheben`; Befehlszeile `/schreibschutz`.
- Arbeitsverteilung: Stapel (LIFO = Tiefe zuerst, wenige gleichzeitig offene Handles) mit festen Threads; Arbeitseinheiten sind „Ordner lesen“ und „Dateigruppe löschen“ (`BatchSize`, Standard 1024). Ein Ordner hat einen Zähler offener Einheiten (`Pending`); fällt er auf 0, wird der Ordner über sein noch offenes Handle gelöscht und der Elternordner freigegeben (Schleife, keine Rekursion). Unterordner werden erst geöffnet, wenn ihre Einheit läuft (nicht schon beim Lesen des Elternordners) – so bleiben nur wenige Handles offen.
- **Netz/überlastete Server:** `Nt.IsServerBusy` (u. a. `STATUS_UNSUCCESSFUL`, `INSUFF_SERVER_RESOURCES`) → `Wait` mit wachsender Pause (50 ms … 1,6 s, Zufallsanteil, 6 Versuche) und `Throttle` (halbiert die gleichzeitig arbeitenden Threads, mindestens 4). Beim Lesen wird der Ordner dabei neu geöffnet (`Reopen`), weil die FRITZ!Box das Handle verwirft. `AutoParallel` im Netz = 8: auf einer FRITZ!Box-NAS am schnellsten; ab 32 Threads scheitert dort das Ordnerlesen trotz allem. Messung: `Benchmark.ps1 -Ziel <UNC> -Szenarien Netz -OhnePapierkorb -Wiederholungen 1` (FRITZ!NAS: Explorer 19,8 s, `rd` 15,3 s, HS-fDel 11,0 s).
- **Sicherheit:** Reparse-Points mit Name-Surrogate-Tag (Junctions, Symlinks) werden nur als Link gelöscht und nie betreten – auch als Wurzel (`FILE_ATTRIBUTE_TAG_INFORMATION`). Andere Reparse-Points (OneDrive-Platzhalter) sind normale Ordner. Ein Fehler in einem Ordner markiert ihn und alle Eltern als `Failed` (bleiben stehen, nur der eigentliche Fehler wird gemeldet). Gesperrte Dateien: ein erneuter Versuch nach `RetryDelayMs`.
- Fortschritt per Zeitgeber alle 100 ms aus einem Fremd-Thread; `Found` (bisher gefundene Elemente) dient als Näherung für den Prozentwert – kein Vorab-Zählen.
- `DeleteMethod.NtBeimSchliessen` (`FILE_DELETE_ON_CLOSE`) und `Win32Pfad` (`DeleteFileW`) nur für Vergleichsmessungen (`HS-fDel.exe … /methode:<Name>`; ebenso `/gruppe:<n>` für `BatchSize`).

## Papierkorb (`RecycleBin`)

- **Direkt** (lokale Laufwerke): `$I`-Datei Version 2 (Version, Größe, Löschzeit, Pfadlänge inkl. Null, Pfad) schreiben, dann das Element per `MoveFileEx` nach `<Volume>\$Recycle.Bin\<SID>\$R<6 Zeichen><Erweiterung>` umbenennen, `SHChangeNotify` und `SHUpdateRecycleBinIcon`. Wiederherstellen im Explorer funktioniert.
- Zurück an Windows (`IFileOperation` mit `FOFX_RECYCLEONDELETE | FOF_WANTNUKEWARNING`, ohne Fortschrittsfenster, STA-Thread), wenn: SID-Ordner fehlt, kein `BitBucket\Volume\{GUID}`-Schlüssel mit `MaxCapacity`, `NukeOnDelete` gesetzt, Element größer als der Papierkorb oder Papierkorb würde überlaufen. Windows fragt dann selbst, statt still endgültig zu löschen.

## Bauen, Testen

```powershell
.\build.ps1                       # Tests + dist\HS-FastDelete\ (beide exe + Core.dll), .zip, _Setup.exe
.\build.ps1 -OhneSetup
dotnet test tests\HSFastDelete.Tests
powershell -File tools\Benchmark.ps1 -Ziel C:\HSfDel-Mess -Wiederholungen 3
```

- `build.ps1` bricht ab, wenn `ReadMe.txt` die Version nicht in der Kopfzeile (`HS-FastDelete x.y.z`) **und** im Abschnitt „Versionen“ nennt.
- Installer testen ohne Spuren: `Setup.exe /VERYSILENT /CURRENTUSER /DIR=<Testordner>`, danach `<Testordner>\unins000.exe /VERYSILENT`.
- Ende-zu-Ende ohne Klicken: `HS-fDel.exe <Pfad> /endgueltig /ja` bzw. `/papierkorb` und Exitcode prüfen. Test-Einträge im Papierkorb danach entfernen (`$I`-Datei nennt den Originalpfad).

## Konventionen (HubeSoft-Design)

- **Farben** nur aus der `Palette` (Hell, Dunkel, Windows-Kontrastdesign). `ThemedForm.ApplyTheme()` färbt Steuerelemente nach Typ; Sonderfälle in `OnApplyTheme(Palette)` (hier: Hinweisfarbe der Löschart). Hinweistexte als `HintLabel`, Listen als `ThemedListView`.
- **Maße** nur über `S()`, Schrift = Systemschrift, mindestens 10 pt; Varianten über `FontOf(+n)`.
- **Barrierefreiheit:** Jedes Bedienelement hat ein eindeutiges Tastenkürzel (Liste oben in `MainForm.cs`). Eine Bezeichnung (`Label` mit `&`) liegt im **selben Container direkt vor** ihrem Eingabefeld (`SettingsRow`). Elemente ohne sprechenden Text brauchen `AccessibleName`. Wichtige Meldungen per `SetStatus(label, text, announce: true)`.
- Höchstens **ein Hauptknopf** („Löschen“), rechts unten. Vor endgültigem Löschen Sicherheitsabfrage (Standardknopf Nein); abschaltbar unter Extras (`Settings` Schlüssel `Rueckfrage=0`), aber nur bei Löschart „Endgültig“ – bei Löschart Papierkorb mit Netzpfaden wird immer gefragt. Während eines Laufs ist die Bearbeitung gesperrt; Schließen bricht erst ab.
- **Screenshots** für `docs\` nur mit neutralen Demo-Inhalten (`D:\Demo\…`), keine Benutzernamen oder privaten Pfade.
- **Urheber/Lizenz:** ausschließlich HubeSoft, MIT.
- **Dateikodierung:** `.cs`, `.ps1` und `.iss` als UTF-8 **mit BOM**, `ReadMe.txt`/`LICENSE.txt` mit CRLF. Bezeichner, UI-Texte und Kommentare sind deutsch.
