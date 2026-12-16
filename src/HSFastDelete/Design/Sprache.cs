using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

// HubeSoft-Design (HS-CoopDesign) – Sprachwahl.
// Diese Datei wird unverändert in alle Programme kopiert (siehe DESIGN.md).
// Sie hängt bewusst nicht von WinForms ab, damit auch Kernbibliotheken sie nutzen können.

namespace HubeSoft.Design
{
    /// <summary>
    /// Aktive Sprache des Programms: Deutsch, Englisch, Spanisch oder Französisch. Ohne eigene Wahl gilt
    /// die Anzeigesprache von Windows; ist sie keine der vier, gilt Englisch.
    /// Texte werden immer ausdrücklich mit <see cref="UiKultur"/> geholt und Zahlen mit
    /// <see cref="Kultur"/> geschrieben – so wirkt ein Wechsel sofort und in jedem Thread.
    /// </summary>
    public static class Sprache
    {
        /// <summary>Wahl „wie Windows“ (Standard).</summary>
        public const string System = "system";

        /// <summary>Unterstützte Sprachen mit ihrem Eigennamen.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, string>> Alle = new[]
        {
            new KeyValuePair<string, string>("de", "&Deutsch"),
            new KeyValuePair<string, string>("en", "&English"),
            new KeyValuePair<string, string>("es", "Es&pañol"),
            new KeyValuePair<string, string>("fr", "&Français"),
        };

        // Vor der ersten Umstellung gemerkt: So sah Windows beim Programmstart aus.
        private static readonly CultureInfo WindowsAnzeige = CultureInfo.CurrentUICulture;
        private static readonly CultureInfo WindowsFormat = CultureInfo.CurrentCulture;

        static Sprache() => Setzen(System);

        /// <summary>Die Wahl des Benutzers: „system“, „de“, „en“, „es“ oder „fr“.</summary>
        public static string Wahl { get; private set; }

        /// <summary>Die tatsächlich verwendete Sprache: „de“, „en“, „es“ oder „fr“.</summary>
        public static string Aktiv { get; private set; }

        /// <summary>Kultur zum Holen der Texte.</summary>
        public static CultureInfo UiKultur { get; private set; }

        /// <summary>Kultur für Zahlen und Datumsangaben, passend zur Sprache der Texte.</summary>
        public static CultureInfo Kultur { get; private set; }

        /// <summary>Stellt die Sprache um; unbekannte Werte bedeuten „wie Windows“.</summary>
        public static void Setzen(string wahl)
        {
            string code = Kennung(wahl);
            Wahl = code ?? System;
            Aktiv = code ?? Kennung(WindowsAnzeige.TwoLetterISOLanguageName) ?? "en";
            UiKultur = CultureInfo.GetCultureInfo(Aktiv);
            // Passt die Windows-Region zur Sprache, gelten die Einstellungen des Benutzers
            Kultur = WindowsFormat.TwoLetterISOLanguageName == Aktiv
                ? WindowsFormat
                : CultureInfo.GetCultureInfo(Aktiv == "de" ? "de-DE" : Aktiv == "es" ? "es-ES" : Aktiv == "fr" ? "fr-FR" : "en-US");

            CultureInfo.DefaultThreadCurrentUICulture = UiKultur;
            CultureInfo.DefaultThreadCurrentCulture = Kultur;
            Thread.CurrentThread.CurrentUICulture = UiKultur;
            Thread.CurrentThread.CurrentCulture = Kultur;
        }

        /// <summary>
        /// Programmstart: wendet die gespeicherte Wahl an; der Startparameter <c>/lang:de|en|es|fr</c>
        /// hat Vorrang (ohne gespeichert zu werden). Liefert die übrigen Argumente.
        /// </summary>
        public static string[] Start(string[] args, string gespeichert)
        {
            string wahl = gespeichert;
            var rest = new List<string>();
            foreach (string a in args ?? Array.Empty<string>())
            {
                string code = AusSchalter(a);
                if (code != null) wahl = code;
                else rest.Add(a);
            }
            Setzen(wahl);
            return rest.ToArray();
        }

        /// <summary>„/lang:fr“, „-lang:fr“ oder „--lang=fr“ → „fr“; sonst null.</summary>
        public static string AusSchalter(string argument)
        {
            if (string.IsNullOrEmpty(argument)) return null;
            string a = argument.TrimStart('/', '-');
            if (a.Length == argument.Length || a.Length < 6) return null;
            if (!a.StartsWith("lang:", StringComparison.OrdinalIgnoreCase) &&
                !a.StartsWith("lang=", StringComparison.OrdinalIgnoreCase)) return null;
            return Kennung(a.Substring(5));
        }

        private static string Kennung(string wert)
        {
            if (wert == null) return null;
            string w = wert.Trim().ToLowerInvariant();
            return w == "de" || w == "en" || w == "es" || w == "fr" ? w : null;
        }
    }
}
