using System;
using HubeSoft.Design;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>Zahlen, Größen und Dauer im Format der aktiven Sprache.</summary>
    public static class Format
    {
        public static string N(long n) => n.ToString("N0", Sprache.Kultur);

        public static string Bytes(long bytes)
        {
            string[] units = T("Einheiten").Split('|');
            double v = bytes;
            int u = 0;
            while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
            return u == 0 ? $"{N(bytes)} {units[0]}" : v.ToString("N1", Sprache.Kultur) + " " + units[u];
        }

        public static string Duration(TimeSpan t)
        {
            if (t.TotalSeconds < 10) return t.TotalSeconds.ToString("N2", Sprache.Kultur) + " s";
            if (t.TotalMinutes < 1) return t.TotalSeconds.ToString("N1", Sprache.Kultur) + " s";
            if (t.TotalHours < 1) return $"{(int)t.TotalMinutes}:{t.Seconds:00} min";
            return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00} h";
        }

        /// <summary>Elemente je Sekunde, z. B. „12.345 Elemente/s“.</summary>
        public static string Rate(long count, TimeSpan t) =>
            t.TotalSeconds < 0.2 ? "" : F("Rate_Elemente", N((long)(count / t.TotalSeconds)));
    }
}
