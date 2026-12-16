using System;
using System.Collections.Generic;
using System.Linq;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    public enum DeleteMode { Papierkorb, Endgueltig }

    /// <summary>
    /// Befehlszeile von HS-fDel.exe auswerten (ohne Konsolenzugriff, damit testbar).
    /// </summary>
    public sealed class CliOptions
    {
        /// <summary>Hilfetext von HS-fDel.exe /? in der aktiven Sprache.</summary>
        public static string Usage => T("Cli_Hilfe").Replace("\r\n", "\n").TrimEnd().Replace("\n", "\r\n") + "\r\n";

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
                                return o.Fail(T("Cli_Parallel"));
                            o.Parallel = n;
                            o.ParallelGiven = true;
                            break;
                        case "retry": case "retries":
                        case "wiederholen": case "wiederholungen":
                            if (!int.TryParse(val, out int w) || w < 0 || w > JobRunner.MaxRetries)
                                return o.Fail(F("Cli_Retry", JobRunner.MaxRetries));
                            o.Retries = w;
                            o.RetriesGiven = true;
                            break;
                        case "save": case "speichern":
                            if (string.IsNullOrWhiteSpace(val)) return o.Fail(T("Cli_Save"));
                            o.SavePath = val.Trim('"');
                            if (!DeleteJob.IsJobFile(o.SavePath)) o.SavePath += DeleteJob.Extension;
                            break;
                        case "nolog": case "keinprotokoll": o.NoLog = true; break;
                        case "readonly": case "schreibschutz": case "schreibgeschuetzt": case "schreibgeschützt": o.DeleteReadOnly = true; break;
                        case "batch": case "gruppe":
                            if (!int.TryParse(val, out int g) || g < 16 || g > 1000000)
                                return o.Fail(T("Cli_Batch"));
                            o.BatchSize = g;
                            break;
                        case "method": case "methode":
                            if (!Enum.TryParse(val, true, out DeleteMethod m)) return o.Fail(T("Cli_Method"));
                            o.Method = m;
                            break;
                        case "contextmenu": case "kontextmenue": case "kontextmenü":
                            string v = (val ?? "").ToLowerInvariant();
                            if (v == "on" || v == "ein") o.ContextMenu = true;
                            else if (v == "off" || v == "aus") o.ContextMenu = false;
                            else return o.Fail(T("Cli_Kontext"));
                            break;
                        default:
                            return o.Fail(F("Cli_Unbekannt", a));
                    }
                }
                else if (o.JobArgument == null && !o.FromExplorer && DeleteJob.IsJobFile(a)) o.JobArgument = a.Trim('"');
                else o.Paths.Add(a.Trim('"'));
            }
            if (!o.Help && o.ContextMenu == null && o.Paths.Count == 0 && o.JobArgument == null && !o.FromExplorer)
                return o.Fail(T("Cli_PfadAngeben"));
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
