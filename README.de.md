# HS-FastDelete

[English](README.md) · **Deutsch** · [Español](README.es.md) · [Français](README.fr.md)

Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb.

HS-FastDelete (kurz **HS-fDel**) löscht große Ordner mit vielen Dateien um ein Vielfaches schneller als der Windows-Explorer. Bedienung per Fenster, per Rechtsklick im Explorer oder per Befehlszeile.

<p>
  <img src="docs/screenshot-de-hell.png" alt="HS-FastDelete in heller Darstellung" width="49%">
  <img src="docs/screenshot-de-dunkel.png" alt="HS-FastDelete in dunkler Darstellung" width="49%">
</p>

## Funktionen

- **Endgültig löschen** oder **in den Papierkorb** verschieben (Standard). Auf Netzlaufwerken und Wechseldatenträgern gibt es keinen Papierkorb – dort wird nach Rückfrage endgültig gelöscht.
- **Explorer-Kontextmenü:** „Mit HS-FastDelete löschen“ für Dateien und Ordner; das Fenster öffnet sich mit allen markierten Elementen (Windows 11: unter „Weitere Optionen anzeigen“).
- **Befehlszeile** `HS-fDel.exe` für Skripte, mit Exitcodes und Strg+C zum Abbrechen.
- **Vorgaben** (`*.fdel`): Pfade (auch mit Platzhaltern wie `*.tmp`) und Optionen speichern, wiederholt ausführen und per Windows-Aufgabenplanung automatisieren. Die zuletzt verwendete Vorgabe erscheint beim nächsten Start wieder.
- **Wiederholen nach Fehlern:** Auf Wunsch bis zu 100 weitere Durchläufe, bis keine Fehler mehr auftreten – z. B. wenn eine Datei kurz gesperrt war oder ein Server zwischendurch nicht antwortet.
- **Protokoll** nach jedem Löschvorgang: Einträge, Ergebnis, Start, Ende und Dauer, alle Fehler.
- **Sicher:** Verknüpfungen (Junctions, symbolische Links) werden nur als Link gelöscht – ihr Ziel bleibt unberührt. Laufwerke, Windows-, Programm- und Benutzerordner sind geschützt. Vor dem endgültigen Löschen fragt das Programm nach. Wer das nicht möchte, schaltet die Rückfrage unter *Extras → Vor dem endgültigen Löschen nachfragen* ab; die Wahl wird gemerkt. Ist der Papierkorb gewählt und liegen Elemente auf einem Netzlaufwerk, wird trotzdem immer gefragt.
- **Schreibschutz wird respektiert:** Schreibgeschützte Dateien (z. B. in `.git\objects`) werden beim endgültigen Löschen standardmäßig **nicht** gelöscht – sie bleiben samt ihren Ordnern stehen, der Eintrag gilt als „teilweise“ (kein Fehler), und das Protokoll listet jede dieser Dateien auf. Wer sie mitlöschen will, schaltet *Extras → Schreibgeschützte Dateien löschen (Schreibschutz aufheben)* ein (wird gemerkt) bzw. nutzt `/readonly`.
- **Vier Sprachen:** Deutsch, Englisch, Spanisch und Französisch – beim ersten Start wie Windows (sonst Englisch), umstellbar im Menü *Sprache*; auch Installation, Befehlszeile und Explorer-Kontextmenü
- Helle und dunkle Darstellung (folgt standardmäßig Windows), Windows-Kontrastdesigns
- Barrierearm: Mindestkontrast nach WCAG 2.1 AA, Schrift folgt der Windows-Textgröße, vollständig per Tastatur bedienbar, Statusmeldungen für Screenreader
- 64-Bit-Programm, keine Installation von Laufzeitumgebungen nötig

## Wie schnell?

Gemessen mit `tools\Benchmark.ps1` auf einer NVMe-SSD (Intel Core i7-10750H, 6 Kerne/12 Threads, Windows 11), Median aus 3 Durchläufen, Daten jeweils frisch erzeugt:

| Szenario | Explorer endgültig | `rd /s /q` | HS-fDel endgültig | Explorer Papierkorb | HS-fDel Papierkorb |
|---|---:|---:|---:|---:|---:|
| 100.000 kleine Dateien in 1.111 Ordnern | 39,39 s | 19,48 s | **5,99 s** (6,6×) | 20,37 s | **0,22 s** (92×) |
| 29.500 Dateien in 9.841 Ordnern (Entwicklerprojekt) | 37,11 s | 9,01 s | **2,89 s** (12,8×) | 13,33 s | **0,51 s** (26×) |
| 1.100 Dateien à 2 MB | 1,03 s | 0,53 s | **0,17 s** (6,0×) | 0,35 s | **0,09 s** (4,0×) |
| Netzlaufwerk (FRITZ!Box-NAS): 1.560 Dateien in 156 Ordnern, 1 Durchlauf | 19,80 s | 15,34 s | **11,02 s** (1,8×) | – | – |

Im Netz bremst vor allem der Server. Jede Datei kostet dort eine Anfrage, und kleine Server wie ein Router-NAS beantworten nur wenige hundert pro Sekunde. Der Vorsprung ist deshalb kleiner als lokal, bleibt aber deutlich. Die Automatik nutzt im Netz 8 Threads; mehr bringt auf kleinen Servern nichts, und manche lehnen bei vielen gleichzeitigen Anfragen ab. HS-FastDelete wartet dann kurz und versucht es erneut. Treten trotzdem Fehler auf, die Einstellung „Gleichzeitig“ verringern.

Der Faktor in Klammern bezieht sich auf den Explorer mit derselben Löschart. Gemessen wurde der Löschmotor des Explorers (Windows-Shell, wie bei Entf bzw. Umschalt+Entf) ohne sein Fortschrittsfenster und ohne das vorherige Durchzählen im Dialog – im echten Explorer dauert es eher länger. Beim Erzeugen der Testdaten prüft Microsoft Defender jede neue Datei; für eigene Messungen empfiehlt sich ein Dev Drive oder ein vorübergehender Defender-Ausschluss für den Messordner.

## Warum so schnell?

| Explorer | HS-FastDelete |
|---|---|
| zählt vorab alle Dateien (Fortschrittsanzeige, Papierkorb-Größe) | kein Vorab-Zählen beim endgültigen Löschen |
| ein Thread | mehrere Threads, bevorzugt in verschiedenen Ordnern |
| öffnet jede Datei über den vollständigen Pfad | öffnet jeden Ordner **einmal** und löscht die Dateien relativ zu diesem Ordner (`NtOpenFile` mit `RootDirectory`) – Windows muss den Pfad nicht für jede Datei neu auflösen |
| klassisches Löschen (Datei verschwindet erst nach dem Schließen aller Handles) | POSIX-Löschen (`FileDispositionInformationEx`): Der Name verschwindet sofort – auch schreibgeschützte Dateien ohne Zusatzschritt, wenn sie mitgelöscht werden sollen |
| Papierkorb: zählt und prüft jede Datei einzeln | Papierkorb: Größe parallel ermitteln, Element auf dem Laufwerk direkt in den Papierkorb umbenennen – „Wiederherstellen“ funktioniert wie gewohnt |

## Bedienung

1. Dateien und Ordner ins Fenster ziehen oder über „Dateien hinzufügen …“ bzw. „Ordner hinzufügen …“ auswählen – oder im Explorer rechtsklicken: „Mit HS-FastDelete löschen“.
2. Löschart wählen: **In den Papierkorb** oder **Endgültig löschen**. Unter **Wiederholen** lässt sich festlegen, wie viele weitere Durchläufe es nach Fehlern höchstens geben soll (0 bis 100). Wiederholt werden nur Einträge, bei denen das Löschen selbst scheiterte. Zwischen den Durchläufen wartet das Programm eine Sekunde.
3. **Löschen** klicken. „Protokoll anzeigen“ öffnet danach das Protokoll.

### Vorgaben und Automatisierung

Über *Datei › Vorgabe speichern* werden die Einträge der Liste samt Löschart, Threadzahl, Wiederholungen und „Fenster schließen“ als `*.fdel`-Datei gespeichert. Beim nächsten normalen Start öffnet HS-FastDelete die zuletzt verwendete Vorgabe wieder; beim Aufruf über das Explorer-Kontextmenü dagegen nur die dort markierten Elemente. Einträge, die bei einem späteren Lauf nicht (mehr) vorhanden sind, werden übersprungen – das ist kein Fehler.

Automatisch ausführen, z. B. in der Windows-Aufgabenplanung (*Extras › Aufruf für die Aufgabenplanung kopieren* legt den passenden Befehl in die Zwischenablage):

```powershell
HS-fDel.exe "D:\Vorgaben\Aufräumen.fdel" /yes /silent   # ohne Fenster
HS-FastDelete.exe "D:\Vorgaben\Aufräumen.fdel" /auto    # mit Fenster, schließt danach
```

Bei automatischen Läufen wird nicht nachgefragt. Elemente auf Netzlaufwerken werden dann nur gelöscht, wenn in der Vorgabe „endgültig“ eingestellt ist.

Eine Vorgabe ist eine einfache Textdatei:

```text
# HS-FastDelete-Vorgabe
#Mode = Permanent
#Parallel = 0
#Close = 0
#Retries = 3
D:\Projekte\App\obj
D:\Projekte\App\bin
D:\Temp\*.tmp
```

`#Mode` ist die Löschart (`Recycle` = Papierkorb, `Permanent` = endgültig), `#Close` schließt danach das Fenster, `#Retries` ist die Zahl der Wiederholungen. Vorgaben mit den deutschen Schlüsseln früherer Versionen lassen sich weiter öffnen; beim Speichern entstehen die englischen Schlüssel, die Versionen vor 1.5 nicht verstehen (sie nähmen den Papierkorb).

### Protokoll

Nach jedem Löschvorgang (Fenster und Befehlszeile) entsteht ein Protokoll unter `%LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle` – mit Vorgabe, Löschart, Start, Ende, Dauer, jedem Eintrag samt Ergebnis, der Zusammenfassung, allen Fehlern und allen schreibgeschützten Dateien (stehen gelassen bzw. Schreibschutz aufgehoben). Aufbewahrt werden die letzten 200 Protokolle.

### Befehlszeile

```text
HS-fDel.exe <Pfad> [<Pfad> ...] [/recycle | /permanent] [/yes] [/parallel:<n>] [/silent]
HS-fDel.exe <Vorgabe.fdel> [/yes] [/silent] [weitere Schalter überschreiben die Vorgabe]
HS-fDel.exe /contextmenu:on | /contextmenu:off
```

| Schalter | Bedeutung |
|---|---|
| `/recycle` | in den Papierkorb verschieben (Standard) |
| `/permanent` | endgültig löschen (fragt j/n, außer mit `/yes`) |
| `/yes` | ohne Rückfrage, für Skripte |
| `/parallel:<n>` | Anzahl Threads 1–64 (Standard: automatisch) |
| `/readonly` | auch schreibgeschützte Dateien löschen (Schreibschutz aufheben); ohne den Schalter bleiben sie stehen und stehen im Protokoll |
| `/retry:<n>` | nach Fehlern bis zu n weitere Durchläufe, bis keine Fehler mehr auftreten (0–100, Standard 0) |
| `/silent` | nur das Ergebnis ausgeben |
| `/save:<Datei.fdel>` | Pfade und Optionen als Vorgabe speichern, ohne zu löschen |
| `/nolog` | kein Protokoll schreiben |
| `/contextmenu:on\|off` | Explorer-Kontextmenü für den angemeldeten Benutzer ein- bzw. austragen |
| `/lang:de\|en\|es\|fr` | Sprache für diesen Aufruf (gilt auch für `HS-FastDelete.exe`) |

Ohne `/lang` gilt die im Programm gewählte Sprache, sonst die von Windows. Die deutschen Schalter früherer Versionen (`/endgueltig`, `/ja`, `/ruhig`, `/papierkorb`, `/schreibschutz`, `/wiederholen`, `/speichern`, `/keinprotokoll`, `/kontextmenue:ein|aus`) werden weiterhin verstanden – bestehende Skripte und geplante Aufgaben laufen unverändert.

Platzhalter im letzten Pfadteil sind erlaubt (`D:\Temp\*.tmp`). Direkt angegebene Pfade müssen existieren; nicht vorhandene Pfade einer Vorgabe werden übersprungen. Exitcodes: 0 = fehlerfrei, 1 = mit Fehlern, 2 = abgebrochen, 3 = Aufruf, Pfad oder Löschart ungültig.

```powershell
HS-fDel.exe "D:\Projekte\alt"                       # in den Papierkorb
HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
HS-fDel.exe \\nas\daten\temp /permanent
HS-fDel.exe D:\Build\obj D:\Temp\*.tmp /permanent /save:D:\Vorgaben\Aufräumen.fdel
```

## Download und Installation

Voraussetzung: Windows 10 oder 11 (64 Bit). Das benötigte .NET Framework 4.8 ist in Windows enthalten.

| Datei | Beschreibung |
|---|---|
| `HS-FastDelete_Setup.exe` | Installationsprogramm (empfohlen). Installiert ohne Administratorrechte für den aktuellen Benutzer, trägt auf Wunsch das Explorer-Kontextmenü ein, öffnet `*.fdel`-Vorgaben per Doppelklick; Deinstallation über *Einstellungen › Apps*. |
| `HS-FastDelete.zip` | Portable Version: entpacken und `HS-FastDelete.exe` starten. Kontextmenü über *Extras › Im Explorer-Kontextmenü eintragen*. |

Die Dateien stehen unter [Releases](../../releases).

> **Hinweis zu SmartScreen:** Programm und Setup sind nicht digital signiert. Windows meldet beim ersten Start daher eventuell „Der Computer wurde durch Windows geschützt“. Starten über *Weitere Informationen › Trotzdem ausführen*.

## Selbst bauen

Benötigt: ein aktuelles [.NET SDK](https://dotnet.microsoft.com/download) und für das Setup [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup --scope user`).

```powershell
.\build.ps1                                   # Tests, Programm, ZIP und Setup → dist\
powershell -File tools\Benchmark.ps1          # eigene Zeitmessung gegen den Explorer
```

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Kassi65](https://github.com/Kassi65)
- Approvers: [Kassi65](https://github.com/Kassi65)

Programmdateien und Setup werden von GitHub Actions aus diesem Repository gebaut ([release.yml](.github/workflows/release.yml)) und über SignPath signiert; jede Signierung wird von Hand freigegeben.

Datenschutz: Das Programm überträgt keine Daten an andere Systeme im Netzwerk, außer der Benutzer oder die Person, die es installiert oder bedient, verlangt das ausdrücklich. (Original: „This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.“)

## Lizenz

HS-FastDelete steht unter der [MIT-Lizenz](LICENSE.txt) – © 2026 [HubeSoft](https://hubesoft.de).
Programmseite: [hubesoft.de/projekte/hs-fastdelete](https://hubesoft.de/projekte/hs-fastdelete/)
