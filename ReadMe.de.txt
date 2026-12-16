HS-FastDelete 1.5.0
===================
HubeSoft – MIT-Lizenz – https://hubesoft.de

Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb

HS-FastDelete (kurz HS-fDel) löscht große Ordner mit vielen Dateien um ein
Vielfaches schneller als der Windows-Explorer – wahlweise in den Papierkorb
oder endgültig. Auf Netzlaufwerken und Wechseldatenträgern gibt es keinen
Papierkorb, dort wird immer endgültig gelöscht.

Installation
------------
Voraussetzung: Windows 10 oder 11 (64 Bit).

Mit Installationsprogramm (empfohlen):
  HS-FastDelete_Setup.exe starten und dem Assistenten folgen.
  Administratorrechte sind nicht nötig. Danach ist HS-FastDelete im Startmenü
  zu finden; entfernen über Windows-Einstellungen > Apps.

Hinweis zu Windows SmartScreen:
  Programm und Installationsprogramm sind nicht digital signiert. Beim
  ersten Start kann Windows daher "Der Computer wurde durch Windows
  geschützt" bzw. "Unbekannter Herausgeber" melden. Starten über
  "Weitere Informationen" > "Trotzdem ausführen".

Ohne Installation (portabel):
  ZIP-Datei entpacken und HS-FastDelete.exe per Doppelklick starten.

Sprache
-------
Deutsch, Englisch, Spanisch und Französisch. Beim ersten Start gilt die
Windows-Anzeigesprache (andere Sprachen: Englisch); umstellen im Menü
"Sprache". Die Wahl gilt auch für die Befehlszeile und für den Eintrag im
Explorer-Kontextmenü. Für einen einzelnen Start: /lang:de|en|es|fr.

Bedienung
---------
1. Dateien und Ordner in das Fenster ziehen oder über "Dateien hinzufügen"
   bzw. "Ordner hinzufügen" auswählen.
2. Löschart wählen: "In den Papierkorb" (Standard) oder "Endgültig löschen".
   "Wiederholen": nach Fehlern bis zu so vielen weiteren Durchläufen
   (0 bis 100), bis keine Fehler mehr auftreten. Wiederholt werden nur
   Einträge, bei denen das Löschen selbst scheiterte.
3. "Löschen" klicken. Vor dem endgültigen Löschen fragt das Programm nach.
   Die Rückfrage lässt sich unter Extras > "Vor dem endgültigen Löschen
   nachfragen" abschalten (wird gemerkt). Nur wenn "In den Papierkorb"
   gewählt ist und Elemente auf einem Netzlaufwerk liegen, wird immer
   gefragt. "Abbrechen" stoppt sofort; bereits Gelöschtes bleibt gelöscht.
4. "Protokoll anzeigen" öffnet das Protokoll des Löschvorgangs.

Schreibgeschützte Dateien:
  Beim endgültigen Löschen werden schreibgeschützte Dateien (z. B. in
  .git\objects) standardmäßig NICHT gelöscht. Sie bleiben samt ihren
  Ordnern stehen; der Eintrag gilt als "teilweise" (kein Fehler), und das
  Protokoll listet jede dieser Dateien auf. Mitlöschen: Extras >
  "Schreibgeschützte Dateien löschen (Schreibschutz aufheben)" (wird
  gemerkt) bzw. in der Befehlszeile /readonly. Beim Verschieben in
  den Papierkorb gilt das nicht - dort lässt sich alles wiederherstellen.

Vorgaben (*.fdel) für wiederkehrende Löschvorgänge:
  "Datei > Vorgabe speichern" speichert die Liste mit Löschart, Threads,
  Wiederholungen und "Fenster schließen". Beim nächsten normalen Start erscheint die zuletzt
  verwendete Vorgabe wieder (nicht beim Aufruf über das Explorer-
  Kontextmenü). Platzhalter wie D:\Temp\*.tmp sind erlaubt; Einträge, die
  bei einem späteren Lauf nicht vorhanden sind, werden übersprungen.
  Automatisch ausführen (z. B. Windows-Aufgabenplanung; "Extras > Aufruf
  für die Aufgabenplanung kopieren" legt den Befehl in die Zwischenablage):
    HS-fDel.exe "D:\Vorgaben\Aufraeumen.fdel" /yes /silent  (ohne Fenster)
    HS-FastDelete.exe "D:\Vorgaben\Aufraeumen.fdel" /auto   (mit Fenster)
  Automatische Läufe fragen nicht nach; Elemente auf Netzlaufwerken werden
  dabei nur gelöscht, wenn die Vorgabe "endgültig" vorsieht.

Protokoll:
  Nach jedem Löschvorgang entsteht ein Protokoll (Einträge, Ergebnis,
  Start, Ende, Dauer, Fehler, schreibgeschützte Dateien) unter
  %LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle
  Die letzten 200 Protokolle werden aufbewahrt.

Im Explorer (Rechtsklick):
  Bei der Installation (oder im Programm über "Extras > Im Explorer-
  Kontextmenü eintragen") erscheint im Kontextmenü von Dateien und Ordnern
  "Mit HS-FastDelete löschen". Unter Windows 11 steht der Eintrag unter
  "Weitere Optionen anzeigen" (oder Umschalt+F10). Das Fenster öffnet sich
  mit allen markierten Elementen.

Befehlszeile (ohne Fenster, z. B. für Skripte):
  HS-fDel.exe <Pfad> [<Pfad> ...] [/recycle | /permanent] [/yes]
              [/parallel:<n>] [/silent]
  HS-fDel.exe <Vorgabe.fdel> [/yes] [/silent]
  HS-fDel.exe /contextmenu:on | /contextmenu:off
  Weitere Schalter: /readonly (schreibgeschützte Dateien mitlöschen),
  /retry:<n> (nach Fehlern bis zu n weitere Durchläufe, 0-100),
  /save:<Datei.fdel> (Vorgabe anlegen, ohne zu löschen), /nolog,
  /lang:de|en|es|fr (Sprache für diesen Aufruf).
  Die deutschen Schalter früherer Versionen (/endgueltig, /ja, /ruhig,
  /papierkorb, /schreibschutz, /wiederholen, /speichern, /keinprotokoll,
  /kontextmenue:ein|aus) werden weiterhin verstanden.
  Beispiele:
    HS-fDel.exe "D:\Projekte\alt"                  (in den Papierkorb)
    HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
  Exitcodes: 0 = fehlerfrei, 1 = mit Fehlern, 2 = abgebrochen,
             3 = Aufruf, Pfad oder Löschart ungültig.
  Ausführliche Hilfe: HS-fDel.exe /?

Warum so schnell?
  - Jeder Ordner wird nur einmal geöffnet und gelesen; die Dateien darin
    werden relativ zu diesem Ordner gelöscht – Windows muss nicht für jede
    Datei den ganzen Pfad neu auflösen.
  - Mehrere Threads löschen gleichzeitig in verschiedenen Ordnern.
  - Kein langes Vorab-Zählen wie beim Explorer.
  - Papierkorb: Das Element wird auf dem Laufwerk direkt in den Papierkorb
    umbenannt (wie Windows selbst); "Wiederherstellen" funktioniert wie
    gewohnt.

Sicherheit:
  - Verknüpfungen (Junctions, symbolische Links) werden nur als Link
    gelöscht, ihr Ziel bleibt unberührt.
  - Laufwerke, Freigaben, der Windows-Ordner, die Programmordner und das
    Benutzerprofil mit seinen Hauptordnern werden nicht gelöscht.
  - Passt etwas nicht in den Papierkorb, fragt Windows nach, statt es
    stillschweigend endgültig zu löschen.

Hinweise
--------
- Menü "Darstellung": "System" (Standard) folgt der Windows-Einstellung für
  den hellen/dunklen App-Modus; alternativ fest "Hell" oder "Dunkel".
  Die Auswahl wird gespeichert unter
  %APPDATA%\HubeSoft\HS-FastDelete\einstellungen.ini
- Die Löschart, die Anzahl gleichzeitiger Threads und die Wiederholungen
  werden in derselben Datei gespeichert.
- Bedienung per Tastatur: Alt zeigt die Tastenkürzel an; Tab wechselt
  zwischen den Feldern.
- Barrierefreiheit: Die Schrift folgt der Windows-Einstellung "Textgröße"
  (mindestens 10 pt), alle Texte erfüllen den Mindestkontrast nach
  WCAG 2.1 AA, Statusmeldungen werden Screenreadern angesagt. Ein
  Windows-Kontrastdesign wird automatisch übernommen.

Lizenz
------
HS-FastDelete: MIT-Lizenz, Copyright (c) 2026 HubeSoft (siehe LICENSE.txt).

Programmseite: https://hubesoft.de/projekte/hs-fastdelete/
Beschreibung:  https://github.com/Kassi65/HS-FastDelete#readme

Versionen
---------
1.5.0  Vorgaben (.fdel) haben jetzt englische Schlüssel (Mode, Close,
       Retries). Vorgaben mit den deutschen Schlüsseln lassen sich weiter
       öffnen; Versionen vor 1.5 verstehen die neuen Schlüssel nicht und
       nähmen den Papierkorb.
1.4.0  Mehrsprachig: Deutsch, Englisch, Spanisch und Französisch in Fenster,
       Befehlszeile, Protokollen und Installation; Menü "Sprache", Schalter
       /lang.
1.3.0  Befehlszeile mit englischen Schaltern (/permanent, /yes, /silent,
       /recycle, /readonly, /retry, /save, /nolog, /contextmenu:on|off);
       die deutschen Schalter gelten weiter.
1.2.1  Menü Hilfe: Programmseite auf hubesoft.de und Programmbeschreibung
       auf GitHub; doppeltes Tastenkürzel im Hilfemenü behoben.
1.2.0  Schreibgeschützte Dateien werden beim endgültigen Löschen standard-
       mäßig nicht gelöscht und im Protokoll aufgeführt; mitlöschen über
       Extras bzw. /schreibschutz (auch auf FRITZ!Box-NAS u. a. Samba-
       Servern). Neue Option "Wiederholen": nach Fehlern bis zu 100 weitere
       Durchläufe (/wiederholen:n, Vorgabe #Wiederholungen).
1.1.1  Absturz bei "Markierte entfernen" behoben; direkt ausgewählte Dateien
       zählen beim endgültigen Löschen ihre Größe mit.
1.1.0  Rückfrage vor dem endgültigen Löschen abschaltbar (Extras, wird
       gemerkt).
1.0.0  Erste Version.
