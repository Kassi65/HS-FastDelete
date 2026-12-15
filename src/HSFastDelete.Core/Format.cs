using System;
using System.Globalization;

namespace HubeSoft.FastDelete
{
    /// <summary>Zahlen, Größen und Dauer im deutschen Format.</summary>
    public static class Format
    {
        public static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

        public static string N(long n) => n.ToString("N0", De);

        public static string Bytes(long bytes)
        {
            string[] units = { "Bytes", "KB", "MB", "GB", "TB" };
            double v = bytes;
            int u = 0;
            while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
            return u == 0 ? $"{N(bytes)} Bytes" : v.ToString("N1", De) + " " + units[u];
        }

        public static string Duration(TimeSpan t)
        {
            if (t.TotalSeconds < 10) return t.TotalSeconds.ToString("N2", De) + " s";
            if (t.TotalMinutes < 1) return t.TotalSeconds.ToString("N1", De) + " s";
            if (t.TotalHours < 1) return $"{(int)t.TotalMinutes}:{t.Seconds:00} min";
            return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00} h";
        }

        /// <summary>Elemente je Sekunde, z. B. „12.345 Dateien/s“.</summary>
        public static string Rate(long count, TimeSpan t) =>
            t.TotalSeconds < 0.2 ? "" : N((long)(count / t.TotalSeconds)) + " Elemente/s";

        /// <summary>Zusammenfassung eines endgültigen Löschlaufs.</summary>
        public static string Summary(DeleteResult r, DeleteMode mode)
        {
            string what = mode == DeleteMode.Papierkorb
                ? $"{N(r.Files)} {(r.Files == 1 ? "Element" : "Elemente")} in den Papierkorb verschoben"
                : $"{N(r.Files)} {(r.Files == 1 ? "Datei" : "Dateien")} und {N(r.Folders)} {(r.Folders == 1 ? "Ordner" : "Ordner")} gelöscht ({Bytes(r.Bytes)})";
            string errors = r.ErrorCount == 0 ? "" : $", {N(r.ErrorCount)} {(r.ErrorCount == 1 ? "Fehler" : "Fehler")}";
            return $"{what}{errors} in {Duration(r.Elapsed)}.";
        }
    }
}
