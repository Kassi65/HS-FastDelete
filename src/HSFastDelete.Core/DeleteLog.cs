using System;
using System.IO;
using System.Linq;
using System.Text;
using HubeSoft.Design;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Protokoll je Lauf als Textdatei in %LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle
    /// (Name: Datum_Uhrzeit_Vorgabe.txt). Es werden höchstens <see cref="Keep"/> Protokolle aufbewahrt.
    /// </summary>
    public static class DeleteLog
    {
        public const int Keep = 200;

        /// <summary>Schreibt das Protokoll und liefert den Pfad (null, wenn das Schreiben scheitert).</summary>
        /// <param name="origin">Aufrufart, z. B. „Fenster“, „Explorer-Kontextmenü“, „Befehlszeile“, „automatisch“.</param>
        /// <param name="jobPath">Vorgabe (*.fdel) oder null.</param>
        public static string Write(RunResult r, string origin, string jobPath, string folder = null)
        {
            try
            {
                folder = folder ?? AppInfo.LogFolder;
                Directory.CreateDirectory(folder);
                string name = jobPath != null ? Path.GetFileNameWithoutExtension(jobPath) : origin;
                foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                string file = Path.Combine(folder, $"{r.Start:yyyy-MM-dd_HH-mm-ss}_{name}.txt");
                for (int i = 2; File.Exists(file); i++)
                    file = Path.Combine(folder, $"{r.Start:yyyy-MM-dd_HH-mm-ss}_{name}_{i}.txt");
                File.WriteAllText(file, Text(r, origin, jobPath), new UTF8Encoding(true));
                Cleanup(folder);
                return file;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static string Text(RunResult r, string origin, string jobPath)
        {
            var sb = new StringBuilder();
            string title = F("Log_Titel", AppInfo.Name, AppInfo.Version);
            sb.Append(title).Append("\r\n").Append(new string('=', title.Length)).Append("\r\n");
            Line(sb, T("Log_Vorgabe"), jobPath ?? T("Log_Keine"));
            Line(sb, T("Log_Aufruf"), origin);
            Line(sb, T("Log_Loeschart"), T(r.Mode == DeleteMode.Endgueltig ? "Modus_Endgueltig" : "Modus_Papierkorb"));
            if (r.AnyPermanent || r.Mode == DeleteMode.Endgueltig)
                Line(sb, T("Log_Schreibschutz"), T(r.DeleteReadOnly ? "Log_SchutzAufheben" : "Log_SchutzBleibt"));
            Line(sb, T("Log_Gestartet"), r.Start.ToString("G", Sprache.Kultur));
            Line(sb, T("Log_Beendet"), r.End.ToString("G", Sprache.Kultur));
            Line(sb, T("Log_Dauer"), Format.Duration(r.Elapsed));
            if (r.Threads > 0) Line(sb, T("Log_Threads"), r.Threads.ToString());
            if (r.Passes > 1)
                Line(sb, T("Log_Durchlaeufe"), F("Log_DurchlaeufeWert", r.Passes, Format.N(r.FirstPassErrors)));
            sb.Append("\r\n");

            sb.Append(T("Log_Eintraege")).Append("\r\n");
            int w = r.Entries.Count == 0 ? 0 : r.Entries.Max(e => StatusText(e.Status).Length);
            foreach (EntryResult e in r.Entries)
            {
                sb.Append("  ").Append(("[" + StatusText(e.Status) + "]").PadRight(w + 3)).Append(e.Entry);
                if (!string.IsNullOrEmpty(e.Text)) sb.Append("  –  ").Append(e.Text);
                sb.Append("\r\n");
                if (e.Paths.Count > 1 || (e.Paths.Count == 1 && !e.Paths[0].Equals(e.Entry, StringComparison.OrdinalIgnoreCase)))
                    foreach (string p in e.Paths) sb.Append(new string(' ', w + 5)).Append("· ").Append(p).Append("\r\n");
            }
            sb.Append("\r\n");
            sb.Append(F("Log_Ergebnis", r.Summary())).Append("\r\n");

            if (r.Errors.Count > 0)
            {
                sb.Append("\r\n").Append(r.ErrorCount > r.Errors.Count
                    ? F("Log_FehlerGekuerzt", Format.N(r.ErrorCount), Format.N(r.Errors.Count))
                    : F("Log_Fehler", Format.N(r.ErrorCount))).Append("\r\n");
                foreach (DeleteError e in r.Errors)
                    sb.Append("  ").Append(e.Path).Append("\r\n    ").Append(e.Message.Trim()).Append("\r\n");
            }

            if (r.ReadOnlyCount > 0)
            {
                sb.Append("\r\n").Append(r.ReadOnlyCount > r.ReadOnlyFiles.Count
                    ? F("Log_GeschuetzteGekuerzt", Format.N(r.ReadOnlyCount), Format.N(r.ReadOnlyFiles.Count))
                    : F("Log_Geschuetzte", Format.N(r.ReadOnlyCount))).Append("\r\n");
                var kept = r.ReadOnlyFiles.Where(f => !f.Deleted).Select(f => f.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                var deleted = r.ReadOnlyFiles.Where(f => f.Deleted).Select(f => f.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                if (kept.Count > 0)
                {
                    sb.Append("  ").Append(T("Log_Behalten")).Append("\r\n");
                    foreach (string p in kept) sb.Append("    ").Append(p).Append("\r\n");
                }
                if (deleted.Count > 0)
                {
                    sb.Append("  ").Append(T("Log_Geloescht")).Append("\r\n");
                    foreach (string p in deleted) sb.Append("    ").Append(p).Append("\r\n");
                }
            }
            return sb.ToString();
        }

        private static string StatusText(EntryStatus s)
        {
            switch (s)
            {
                case EntryStatus.Erledigt: return T("Stat_Erledigt");
                case EntryStatus.Uebersprungen: return T("Stat_Uebersprungen");
                case EntryStatus.Abgebrochen: return T("Stat_Abgebrochen");
                case EntryStatus.Teilweise: return T("Stat_Teilweise");
                default: return T("Stat_Fehler");
            }
        }

        private static void Line(StringBuilder sb, string label, string value) =>
            sb.Append((label + ":").PadRight(16)).Append(value).Append("\r\n");

        /// <summary>Neuestes Protokoll (oder null).</summary>
        public static string Latest(string folder = null)
        {
            folder = folder ?? AppInfo.LogFolder;
            if (!Directory.Exists(folder)) return null;
            return new DirectoryInfo(folder).GetFiles("*.txt").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
        }

        private static void Cleanup(string folder)
        {
            foreach (FileInfo f in new DirectoryInfo(folder).GetFiles("*.txt").OrderByDescending(f => f.LastWriteTimeUtc).Skip(Keep))
                try { f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
