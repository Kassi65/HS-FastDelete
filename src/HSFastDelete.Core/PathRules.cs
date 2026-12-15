using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HubeSoft.FastDelete
{
    /// <summary>Art des Laufwerks, auf dem ein Pfad liegt.</summary>
    public enum DriveKind { Lokal, Netz, Wechseldatentraeger, Sonstiges }

    /// <summary>Prüfungen und Hilfen rund um Pfade: Laufwerksart, Papierkorb möglich?, Schutzliste, Platzhalter.</summary>
    public static class PathRules
    {
        /// <summary>Vollständiger Pfad ohne abschließenden Backslash (außer bei Laufwerkswurzeln).</summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Leerer Pfad.");
            string p = path.Trim().Trim('"');
            bool longPrefix = p.StartsWith(@"\\?\");
            string full = longPrefix ? p : Path.GetFullPath(p);
            if (full.Length > 3 && (full.EndsWith("\\") || full.EndsWith("/")) && !IsRoot(full)) full = full.TrimEnd('\\', '/');
            return full;
        }

        /// <summary>Präfix \\?\ für Pfade über 260 Zeichen (Win32-Aufrufe).</summary>
        public static string LongPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.StartsWith(@"\\?\")) return path;
            if (path.StartsWith(@"\\")) return @"\\?\UNC\" + path.Substring(2);
            return @"\\?\" + path;
        }

        private static string StripLong(string p) =>
            p.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) ? @"\\" + p.Substring(8)
            : p.StartsWith(@"\\?\") ? p.Substring(4) : p;

        /// <summary>Laufwerkswurzel („C:\“) oder Freigabewurzel („\\server\freigabe“)?</summary>
        public static bool IsRoot(string path)
        {
            string p = StripLong(path).TrimEnd('\\', '/');
            if (p.Length == 2 && p[1] == ':') return true;
            if (p.StartsWith(@"\\"))
            {
                string[] parts = p.Substring(2).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
                return parts.Length <= 2;
            }
            return false;
        }

        public static DriveKind KindOf(string path)
        {
            string p = StripLong(Normalize(path));
            if (p.StartsWith(@"\\")) return DriveKind.Netz;
            if (p.Length < 2 || p[1] != ':') return DriveKind.Sonstiges;
            switch (Kernel32.GetDriveType(p.Substring(0, 2) + "\\"))
            {
                case Kernel32.DriveFixed: return DriveKind.Lokal;
                case Kernel32.DriveRemote: return DriveKind.Netz;
                case Kernel32.DriveRemovable: return DriveKind.Wechseldatentraeger;
                default: return DriveKind.Sonstiges;
            }
        }

        /// <summary>Nur auf lokalen Festplatten gibt es einen Papierkorb; Netzpfade und Wechseldatenträger werden endgültig gelöscht.</summary>
        public static bool CanRecycle(string path) => KindOf(path) == DriveKind.Lokal;

        /// <summary>
        /// Automatische Anzahl Threads: lokal so viele wie Prozessorkerne (höchstens 16). Im Netz 8 –
        /// mehr bringt auf kleinen Servern (NAS, Router) nichts, und manche lehnen bei 16 und mehr
        /// gleichzeitigen Anfragen das Öffnen ab. Werte aus den Messungen mit tools\Benchmark.ps1.
        /// </summary>
        public static int AutoParallel(IEnumerable<string> paths)
        {
            bool net = false;
            foreach (string p in paths)
            {
                try { if (KindOf(p) == DriveKind.Netz) { net = true; break; } }
                catch { /* ungültiger Pfad – Fehler meldet später das Löschen */ }
            }
            return net ? 8 : Math.Max(4, Math.Min(16, Environment.ProcessorCount));
        }

        /// <summary>
        /// Liefert einen Grund, warum der Pfad nicht gelöscht werden darf (Laufwerkswurzel, Windows-,
        /// Programm- oder Benutzerordner …), sonst null. Schützt vor folgenschweren Fehlbedienungen.
        /// </summary>
        public static string ProtectedReason(string path)
        {
            string full;
            try { full = StripLong(Normalize(path)); }
            catch (Exception ex) { return "ungültiger Pfad (" + ex.Message.Trim() + ")"; }

            if (IsRoot(full)) return "Ein ganzes Laufwerk bzw. eine ganze Freigabe kann nicht gelöscht werden.";

            string name = Path.GetFileName(full);
            if (name.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)
                || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                return $"„{name}“ ist ein Systemordner von Windows.";

            foreach (string sys in ProtectedFolders())
            {
                if (string.IsNullOrEmpty(sys)) continue;
                string s = sys.TrimEnd('\\');
                if (full.Equals(s, StringComparison.OrdinalIgnoreCase))
                    return $"„{full}“ ist ein geschützter Ordner von Windows oder des Benutzerkontos.";
                // Windows- und Programmordner auch nicht teilweise
                if (IsSystemTree(s) && full.StartsWith(s + "\\", StringComparison.OrdinalIgnoreCase))
                    return $"„{full}“ liegt in einem geschützten Systemordner ({s}).";
            }
            return null;
        }

        private static bool IsSystemTree(string folder) =>
            folder.Equals(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);

        private static IEnumerable<string> ProtectedFolders()
        {
            yield return Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string users = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (!string.IsNullOrEmpty(users)) yield return users;
        }

        /// <summary>Platzhalter (* ?) im letzten Pfadteil auflösen; Pfade ohne Platzhalter bleiben unverändert.</summary>
        public static IEnumerable<string> ExpandWildcards(string path)
        {
            string p = path.Trim().Trim('"');
            string name = Path.GetFileName(p);
            if (name.IndexOfAny(new[] { '*', '?' }) < 0) return new[] { p };
            string dir = Path.GetDirectoryName(p);
            if (string.IsNullOrEmpty(dir)) dir = ".";
            if (dir.IndexOfAny(new[] { '*', '?' }) >= 0) throw new ArgumentException("Platzhalter sind nur im letzten Teil des Pfads erlaubt: " + p);
            if (!Directory.Exists(LongPath(Path.GetFullPath(dir)))) return Enumerable.Empty<string>();
            return Directory.EnumerateFileSystemEntries(Path.GetFullPath(dir), name).ToList();
        }

        /// <summary>Existiert der Pfad als Datei oder Ordner (Verknüpfungen werden nicht verfolgt)?</summary>
        public static bool Exists(string path)
        {
            try { return Kernel32.GetFileAttributes(LongPath(Normalize(path))) != Kernel32.InvalidFileAttributes; }
            catch { return false; }
        }

        public static bool IsDirectory(string path)
        {
            try
            {
                uint a = Kernel32.GetFileAttributes(LongPath(Normalize(path)));
                return a != Kernel32.InvalidFileAttributes && (a & Nt.AttrDirectory) != 0;
            }
            catch { return false; }
        }
    }
}
