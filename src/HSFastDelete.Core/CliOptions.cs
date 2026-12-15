using System;
using System.Collections.Generic;
using System.Linq;

namespace HubeSoft.FastDelete
{
    public enum DeleteMode { Papierkorb, Endgueltig }

    /// <summary>
    /// Befehlszeile von HS-fDel.exe auswerten (ohne Konsolenzugriff, damit testbar).
    /// </summary>
    public sealed class CliOptions
    {
        public const string Usage =
            "Aufruf:\r\n" +
            "  HS-fDel.exe <Pfad> [<Pfad> ...] [Optionen]\r\n" +
            "  HS-fDel.exe <Vorgabe.fdel> [<Pfad> ...] [Optionen]\r\n" +
            "  HS-fDel.exe /contextmenu:on | /contextmenu:off\r\n" +
            "\r\n" +
            "  <Pfad>              Datei oder Ordner (samt Inhalt); mehrfach möglich.\r\n" +
            "                      Platzhalter * und ? im letzten Teil erlaubt (z. B. C:\\Temp\\*.tmp).\r\n" +
            "  <Vorgabe.fdel>      gespeicherte Vorgabe (Pfade und Optionen, in HS-FastDelete\r\n" +
            "                      oder mit /save angelegt) - für wiederkehrende und\r\n" +
            "                      geplante Löschvorgänge. Nicht vorhandene Pfade einer Vorgabe\r\n" +
            "                      werden übersprungen (kein Fehler). Schalter überschreiben\r\n" +
            "                      die Angaben der Vorgabe.\r\n" +
            "\r\n" +
            "Optionen:\r\n" +
            "  /recycle            in den Papierkorb verschieben (Standard).\r\n" +
            "  /permanent          endgültig löschen - auf Netzlaufwerken und\r\n" +
            "                      Wechseldatenträgern die einzige Möglichkeit.\r\n" +
            "  /yes                ohne Rückfrage (für Skripte).\r\n" +
            "  /parallel:<n>       so viele Threads, 1-64 (Standard: automatisch).\r\n" +
            "  /readonly           auch schreibgeschützte Dateien löschen (Schreibschutz\r\n" +
            "                      aufheben). Ohne diesen Schalter bleiben sie stehen und\r\n" +
            "                      werden im Protokoll aufgeführt.\r\n" +
            "  /retry:<n>          nach Fehlern bis zu n weitere Durchläufe, bis keine Fehler\r\n" +
            "                      mehr auftreten (0-100, Standard 0).\r\n" +
            "  /silent             keine Fortschrittsanzeige, nur das Ergebnis.\r\n" +
            "  /save:<Datei.fdel>  Pfade und Optionen als Vorgabe speichern, ohne zu löschen.\r\n" +
            "  /nolog              kein Protokoll schreiben (Standard: Protokoll unter\r\n" +
            "                      %LOCALAPPDATA%\\HubeSoft\\HS-FastDelete\\Protokolle).\r\n" +
            "  /contextmenu:on     \"Mit HS-FastDelete löschen\" im Explorer-Kontextmenü eintragen\r\n" +
            "  /contextmenu:off    und wieder austragen (für den angemeldeten Benutzer).\r\n" +
            "  /?                  diese Hilfe.\r\n" +
            "\r\n" +
            "Schalter dürfen mit / oder - beginnen. Pfade mit Leerzeichen in \"...\" setzen.\r\n" +
            "Die deutschen Schalter früherer Versionen (/endgueltig, /ja, /ruhig ...) gelten weiter.\r\n" +
            "Verknüpfungen (Junctions, symbolische Links) werden nur als Link gelöscht,\r\n" +
            "ihr Ziel bleibt unberührt. Laufwerke und Systemordner werden nicht gelöscht.\r\n" +
            "\r\n" +
            "Exitcodes: 0 = fehlerfrei, 1 = mit Fehlern, 2 = abgebrochen (Strg+C oder Nein),\r\n" +
            "           3 = Aufruf, Pfad oder Löschart ungültig.\r\n" +
            "\r\n" +
            "Beispiele:\r\n" +
            "  HS-fDel.exe \"D:\\Projekte\\alt\"                       (in den Papierkorb)\r\n" +
            "  HS-fDel.exe D:\\Build\\obj D:\\Build\\bin /permanent /yes\r\n" +
            "  HS-fDel.exe \\\\nas\\daten\\temp /permanent\r\n" +
            "  HS-fDel.exe D:\\Build\\obj D:\\Temp\\*.tmp /permanent /save:D:\\Aufraeumen.fdel\r\n" +
            "  HS-fDel.exe D:\\Aufraeumen.fdel /yes /silent    (z. B. in der Windows-Aufgabenplanung)\r\n";

        private CliOptions() { }

        public List<string> Paths { get; } = new List<string>();
        /// <summary>Angegebene Vorgabe (*.fdel), wie in der Befehlszeile geschrieben, oder null.</summary>
        public string JobArgument { get; private set; }
        /// <summary>Ziel von /save oder null.</summary>
        public string SavePath { get; private set; }
        public bool NoLog { get; private set; }
        public bool ParallelGiven { get; private set; }
        public bool RetriesGiven { get; private set; }
        /// <summary>/readonly – schreibgeschützte Dateien mitlöschen.</summary>
        public bool DeleteReadOnly { get; private set; }
        /// <summary>/retry:n – weitere Durchläufe nach Fehlern.</summary>
        public int Retries { get; private set; }
        public DeleteMode Mode { get; private set; } = DeleteMode.Papierkorb;
        /// <summary>Wurde die Löschart ausdrücklich angegeben?</summary>
        public bool ModeGiven { get; private set; }
        public bool Yes { get; private set; }
        public bool Quiet { get; private set; }
        public bool Help { get; private set; }
        public int Parallel { get; private set; }
        /// <summary>/contextmenu:on → true, :off → false, sonst null.</summary>
        public bool? ContextMenu { get; private set; }
        /// <summary>Nur für Vergleichsmessungen (tools\Benchmark.ps1): /method:… und /batch:n.</summary>
        public DeleteMethod Method { get; private set; } = DeleteMethod.NtRelativ;
        public int BatchSize { get; private set; } = 1024;
        /// <summary>Aufruf aus dem Explorer-Kontextmenü (nur Oberfläche).</summary>
        public bool FromExplorer { get; private set; }
        public string Error { get; private set; }

        public static CliOptions Parse(IList<string> args)
        {
            var o = new CliOptions();
            foreach (string raw in args)
            {
                string a = raw?.Trim() ?? "";
                if (a.Length == 0) continue;
                if (a == "?" || ((a[0] == '/' || a[0] == '-') && a.Length > 1 && !LooksLikePath(a)))
                {
                    string sw = a == "?" ? "?" : a.Substring(1);
                    string val = null;
                    int colon = sw.IndexOfAny(new[] { ':', '=' });
                    if (colon > 0) { val = sw.Substring(colon + 1).Trim(); sw = sw.Substring(0, colon); }
                    switch (sw.ToLowerInvariant())
                    {
                        case "?": case "h": case "help": case "hilfe": o.Help = true; break;
                        case "recycle": case "recyclebin": case "papierkorb": case "p": o.Mode = DeleteMode.Papierkorb; o.ModeGiven = true; break;
                        case "permanent": case "endgueltig": case "endgültig": case "e": o.Mode = DeleteMode.Endgueltig; o.ModeGiven = true; break;
                        case "ja": case "j": case "y": case "yes": o.Yes = true; break;
                        case "silent": case "quiet": case "ruhig": case "q": o.Quiet = true; break;
                        case "explorer": o.FromExplorer = true; break;
                        case "parallel":
                            if (!int.TryParse(val, out int n) || n < 1 || n > 64)
                                return o.Fail("/parallel erwartet eine Zahl von 1 bis 64, z. B. /parallel:8.");
                            o.Parallel = n;
                            o.ParallelGiven = true;
                            break;
                        case "retry": case "retries":
                        case "wiederholen": case "wiederholungen":
                            if (!int.TryParse(val, out int w) || w < 0 || w > JobRunner.MaxRetries)
                                return o.Fail($"/retry erwartet eine Zahl von 0 bis {JobRunner.MaxRetries}, z. B. /retry:3.");
                            o.Retries = w;
                            o.RetriesGiven = true;
                            break;
                        case "save": case "speichern":
                            if (string.IsNullOrWhiteSpace(val)) return o.Fail("/save erwartet einen Dateinamen, z. B. /save:D:\\Aufraeumen.fdel.");
                            o.SavePath = val.Trim('"');
                            if (!DeleteJob.IsJobFile(o.SavePath)) o.SavePath += DeleteJob.Extension;
                            break;
                        case "nolog": case "keinprotokoll": o.NoLog = true; break;
                        case "readonly": case "schreibschutz": case "schreibgeschuetzt": case "schreibgeschützt": o.DeleteReadOnly = true; break;
                        case "batch": case "gruppe":
                            if (!int.TryParse(val, out int g) || g < 16 || g > 1000000)
                                return o.Fail("/batch erwartet eine Zahl von 16 bis 1000000.");
                            o.BatchSize = g;
                            break;
                        case "method": case "methode":
                            if (!Enum.TryParse(val, true, out DeleteMethod m)) return o.Fail("/method: NtRelativ, NtBeimSchliessen oder Win32Pfad.");
                            o.Method = m;
                            break;
                        case "contextmenu": case "kontextmenue": case "kontextmenü":
                            string v = (val ?? "").ToLowerInvariant();
                            if (v == "on" || v == "ein") o.ContextMenu = true;
                            else if (v == "off" || v == "aus") o.ContextMenu = false;
                            else return o.Fail("/contextmenu erwartet :on oder :off.");
                            break;
                        default:
                            return o.Fail($"Unbekannter Schalter „{a}“.");
                    }
                }
                else if (o.JobArgument == null && !o.FromExplorer && DeleteJob.IsJobFile(a)) o.JobArgument = a.Trim('"');
                else o.Paths.Add(a.Trim('"'));
            }
            if (!o.Help && o.ContextMenu == null && o.Paths.Count == 0 && o.JobArgument == null && !o.FromExplorer)
                return o.Fail("Bitte mindestens einen Pfad angeben.");
            return o;
        }

        /// <summary>„/“ am Anfang ist bei Windows-Pfaden unüblich, aber „-Ordner“ kann ein Name sein: Pfade mit \ gelten als Pfad.</summary>
        private static bool LooksLikePath(string a) => a.IndexOf('\\') >= 0 && a[0] == '-';

        private CliOptions Fail(string message)
        {
            Error = message;
            return this;
        }

        /// <summary>
        /// Platzhalter auflösen, doppelte und verschachtelte Pfade entfernen (liegt ein Pfad in einem
        /// anderen, genügt der äußere). Nicht vorhandene Pfade bleiben drin und werden als Fehler gemeldet.
        /// </summary>
        public static List<string> PreparePaths(IEnumerable<string> paths)
        {
            var list = new List<string>();
            foreach (string p in paths)
                foreach (string e in PathRules.ExpandWildcards(p))
                {
                    string n;
                    try { n = PathRules.Normalize(e); } catch { n = e; }
                    list.Add(n);
                }
            var distinct = list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return distinct.Where(p => !distinct.Any(o => !ReferenceEquals(o, p) && !o.Equals(p, StringComparison.OrdinalIgnoreCase)
                && p.StartsWith(o.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))).ToList();
        }
    }
}
