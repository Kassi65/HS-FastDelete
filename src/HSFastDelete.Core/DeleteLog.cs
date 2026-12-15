using System;
using System.IO;
using System.Linq;
using System.Text;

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
            string title = $"{AppInfo.Name} {AppInfo.Version} – Protokoll";
            sb.Append(title).Append("\r\n").Append(new string('=', title.Length)).Append("\r\n");
            Line(sb, "Vorgabe", jobPath ?? "(keine)");
            Line(sb, "Aufruf", origin);
            Line(sb, "Löschart", r.Mode == DeleteMode.Endgueltig ? "endgültig löschen" : "in den Papierkorb");
            if (r.AnyPermanent || r.Mode == DeleteMode.Endgueltig)
                Line(sb, "Schreibschutz", r.DeleteReadOnly ? "aufheben und Dateien löschen" : "schreibgeschützte Dateien nicht löschen");
            Line(sb, "Gestartet", r.Start.ToString("dd.MM.yyyy HH:mm:ss", Format.De));
            Line(sb, "Beendet", r.End.ToString("dd.MM.yyyy HH:mm:ss", Format.De));
            Line(sb, "Dauer", Format.Duration(r.Elapsed));
            if (r.Threads > 0) Line(sb, "Threads", r.Threads.ToString());
            if (r.Passes > 1)
                Line(sb, "Durchläufe", $"{r.Passes} (Erstlauf mit {Format.N(r.FirstPassErrors)} Fehlern, danach Wiederholungen)");
            sb.Append("\r\n");

            sb.Append("Einträge:\r\n");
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
            sb.Append("Ergebnis: ").Append(r.Summary()).Append("\r\n");

            if (r.Errors.Count > 0)
            {
                sb.Append("\r\n").Append($"Fehler ({Format.N(r.ErrorCount)}");
                if (r.ErrorCount > r.Errors.Count) sb.Append($", die ersten {Format.N(r.Errors.Count)}");
                sb.Append("):\r\n");
                foreach (DeleteError e in r.Errors)
                    sb.Append("  ").Append(e.Path).Append("\r\n    ").Append(e.Message.Trim()).Append("\r\n");
            }

            if (r.ReadOnlyCount > 0)
            {
                sb.Append("\r\n").Append($"Schreibgeschützte Dateien ({Format.N(r.ReadOnlyCount)}");
                if (r.ReadOnlyCount > r.ReadOnlyFiles.Count) sb.Append($", die ersten {Format.N(r.ReadOnlyFiles.Count)}");
                sb.Append("):\r\n");
                var kept = r.ReadOnlyFiles.Where(f => !f.Deleted).Select(f => f.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                var deleted = r.ReadOnlyFiles.Where(f => f.Deleted).Select(f => f.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                if (kept.Count > 0)
                {
                    sb.Append("  nicht gelöscht (mitlöschen: Extras > Schreibgeschützte Dateien löschen bzw. /schreibschutz):\r\n");
                    foreach (string p in kept) sb.Append("    ").Append(p).Append("\r\n");
                }
                if (deleted.Count > 0)
                {
                    sb.Append("  Schreibschutz aufgehoben und gelöscht:\r\n");
                    foreach (string p in deleted) sb.Append("    ").Append(p).Append("\r\n");
                }
            }
            return sb.ToString();
        }

        private static string StatusText(EntryStatus s)
        {
            switch (s)
            {
                case EntryStatus.Erledigt: return "erledigt";
                case EntryStatus.Uebersprungen: return "übersprungen";
                case EntryStatus.Abgebrochen: return "abgebrochen";
                case EntryStatus.Teilweise: return "teilweise";
                default: return "Fehler";
            }
        }

        private static void Line(StringBuilder sb, string label, string value) =>
            sb.Append((label + ":").PadRight(15)).Append(value).Append("\r\n");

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
