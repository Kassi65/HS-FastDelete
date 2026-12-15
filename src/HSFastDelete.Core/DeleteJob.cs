using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Gespeicherte Vorgabe (*.fdel) für wiederkehrende Löschvorgänge. Aufbau (UTF-8):
    /// <code>
    /// # HS-FastDelete-Vorgabe
    /// #Loeschart = Endgueltig        (oder Papierkorb)
    /// #Parallel = 0                  (0 = automatisch)
    /// #Schliessen = 1                (Fenster danach schließen)
    /// #Wiederholungen = 3            (weitere Durchläufe nach Fehlern, 0 bis 100)
    /// D:\Build\obj
    /// D:\Temp\*.tmp
    /// </code>
    /// Zeilen mit „#“ ohne „=“ sind Kommentare, alle anderen nicht leeren Zeilen sind Pfade
    /// (Platzhalter * und ? im letzten Teil erlaubt). Fehlt ein Schlüssel, gilt der Standard.
    /// </summary>
    public sealed class DeleteJob
    {
        public const string Extension = ".fdel";
        public const string FileFilter = "HS-FastDelete-Vorgaben (*.fdel)|*.fdel|Alle Dateien (*.*)|*.*";

        public List<string> Paths { get; } = new List<string>();
        public DeleteMode Mode { get; set; } = DeleteMode.Papierkorb;
        public int Parallel { get; set; }
        public bool CloseAfter { get; set; }
        /// <summary>Weitere Durchläufe nach Fehlern (0 bis <see cref="JobRunner.MaxRetries"/>).</summary>
        public int Retries { get; set; }

        public static bool IsJobFile(string path) =>
            !string.IsNullOrEmpty(path) && path.Trim().Trim('"').EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

        public static DeleteJob Load(string file)
        {
            var job = new DeleteJob();
            foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;   // Kommentar
                    string key = line.Substring(1, eq - 1).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "loeschart":
                        case "löschart":
                            job.Mode = val.StartsWith("e", StringComparison.OrdinalIgnoreCase) ? DeleteMode.Endgueltig : DeleteMode.Papierkorb;
                            break;
                        case "parallel":
                            if (int.TryParse(val, out int n) && n >= 0 && n <= 64) job.Parallel = n;
                            break;
                        case "schliessen":
                        case "schließen":
                            job.CloseAfter = val == "1" || val.Equals("ja", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "wiederholungen":
                            if (int.TryParse(val, out int w) && w >= 0 && w <= JobRunner.MaxRetries) job.Retries = w;
                            break;
                    }
                    continue;
                }
                job.Paths.Add(line.Trim('"'));
            }
            return job;
        }

        public void Save(string file)
        {
            var sb = new StringBuilder();
            sb.Append("# HS-FastDelete-Vorgabe – je Zeile ein Pfad (Platzhalter * und ? im letzten Teil erlaubt)\r\n");
            sb.Append("# Ausführen: HS-fDel.exe \"").Append(Path.GetFileName(file)).Append("\" /yes   oder   HS-FastDelete.exe \"")
              .Append(Path.GetFileName(file)).Append("\" /auto\r\n");
            sb.Append("#Loeschart = ").Append(Mode == DeleteMode.Endgueltig ? "Endgueltig" : "Papierkorb").Append("\r\n");
            sb.Append("#Parallel = ").Append(Parallel).Append("\r\n");
            sb.Append("#Schliessen = ").Append(CloseAfter ? 1 : 0).Append("\r\n");
            sb.Append("#Wiederholungen = ").Append(Retries).Append("\r\n");
            foreach (string p in Paths.Where(p => !string.IsNullOrWhiteSpace(p))) sb.Append(p.Trim()).Append("\r\n");
            string dir = Path.GetDirectoryName(Path.GetFullPath(file));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>Sucht eine Vorgabe wie angegeben, sonst im Datenordner (%APPDATA%\HubeSoft\HS-FastDelete).</summary>
        public static string Resolve(string path)
        {
            string p = path.Trim().Trim('"');
            if (File.Exists(p)) return Path.GetFullPath(p);
            if (!Path.IsPathRooted(p))
            {
                string inData = Path.Combine(AppInfo.DataFolder, p);
                if (File.Exists(inData)) return inData;
            }
            return null;
        }
    }
}
