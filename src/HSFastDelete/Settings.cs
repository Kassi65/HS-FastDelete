using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HubeSoft.Design;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Benutzereinstellungen in %APPDATA%\HubeSoft\&lt;Name&gt;\einstellungen.ini
    /// (nicht neben der exe, da dort evtl. keine Schreibrechte bestehen). Je Zeile „Schlüssel=Wert“.
    /// </summary>
    internal static class Settings
    {
        private static readonly string FilePath = AppInfo.SettingsFile;

        private const string ThemeKey = "Darstellung";

        public static ThemeMode LoadTheme() =>
            Enum.TryParse(Get(ThemeKey), true, out ThemeMode mode) ? mode : ThemeMode.System;

        public static void SaveTheme(ThemeMode mode) => Set(ThemeKey, mode.ToString());

        private const string LanguageKey = "Sprache";

        /// <summary>Gewählte Sprache; Standard: wie Windows.</summary>
        public static string LoadLanguage() => Get(LanguageKey) ?? Sprache.System;

        public static void SaveLanguage(string code) => Set(LanguageKey, code);

        private const string ModeKey = "Loeschart";
        private const string ParallelKey = "Parallel";

        /// <summary>Zuletzt gewählte Löschart; Standard ist der Papierkorb.</summary>
        public static DeleteMode LoadMode() =>
            Enum.TryParse(Get(ModeKey), true, out DeleteMode mode) ? mode : DeleteMode.Papierkorb;

        public static void SaveMode(DeleteMode mode) => Set(ModeKey, mode.ToString());

        /// <summary>Anzahl Threads, 0 = automatisch.</summary>
        public static int LoadParallel() =>
            int.TryParse(Get(ParallelKey), out int n) && n >= 0 && n <= 64 ? n : 0;

        public static void SaveParallel(int n) => Set(ParallelKey, n.ToString());

        private const string RetriesKey = "Wiederholungen";

        /// <summary>Weitere Durchläufe nach Fehlern (0 bis 100).</summary>
        public static int LoadRetries() =>
            int.TryParse(Get(RetriesKey), out int n) && n >= 0 && n <= JobRunner.MaxRetries ? n : 0;

        public static void SaveRetries(int n) => Set(RetriesKey, n.ToString());

        private const string ReadOnlyKey = "SchreibschutzAufheben";

        /// <summary>Schreibgeschützte Dateien löschen (Standard: nein, sie bleiben stehen).</summary>
        public static bool LoadDeleteReadOnly() => Get(ReadOnlyKey) == "1";

        public static void SaveDeleteReadOnly(bool on) => Set(ReadOnlyKey, on ? "1" : "0");

        private const string ConfirmKey = "Rueckfrage";

        /// <summary>Vor dem endgültigen Löschen nachfragen (Standard: ja).</summary>
        public static bool LoadConfirmPermanent() => Get(ConfirmKey) != "0";

        public static void SaveConfirmPermanent(bool ask) => Set(ConfirmKey, ask ? "1" : "0");

        private const string LastJobKey = "LetzteVorgabe";

        /// <summary>Zuletzt geöffnete bzw. gespeicherte Vorgabe, sofern sie noch existiert.</summary>
        public static string LoadLastJob()
        {
            string p = Get(LastJobKey);
            return !string.IsNullOrEmpty(p) && File.Exists(p) ? p : null;
        }

        public static void SaveLastJob(string path) => Set(LastJobKey, path ?? "");

        // ------------------------------------------------------------------ ini lesen/schreiben

        private static List<KeyValuePair<string, string>> ReadAll()
        {
            var list = new List<KeyValuePair<string, string>>();
            try
            {
                if (!File.Exists(FilePath)) return list;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) list.Add(new KeyValuePair<string, string>(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim()));
                }
            }
            catch { /* unlesbar → Standardwerte */ }
            return list;
        }

        public static string Get(string key) =>
            ReadAll().FirstOrDefault(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)).Value;

        public static void Set(string key, string value)
        {
            try
            {
                var list = ReadAll().Where(kv => !string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)).ToList();
                list.Add(new KeyValuePair<string, string>(key, value));
                Directory.CreateDirectory(AppInfo.DataFolder);
                File.WriteAllLines(FilePath, list.Select(kv => kv.Key + "=" + kv.Value));
            }
            catch { /* Einstellungen sind nicht kritisch */ }
        }
    }
}
