using System;
using System.IO;
using Microsoft.Win32;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Eintrag „Mit HS-FastDelete löschen“ im Kontextmenü des Explorers (klassisches Menü; unter
    /// Windows 11 unter „Weitere Optionen anzeigen“ bzw. Umschalt+F10). Nur für den angemeldeten
    /// Benutzer (HKCU), daher ohne Administratorrechte. Wählt man mehrere Elemente, startet der
    /// Explorer je Element einen Aufruf; die Oberfläche sammelt sie in einem Fenster (SingleInstance).
    /// </summary>
    public static class ExplorerIntegration
    {
        /// <summary>Menütext in der aktiven Sprache.</summary>
        public static string MenuText => T("Menue_Kontext");
        private const string VerbName = "HS-FastDelete";
        private static readonly string[] Classes = { "*", "Directory" };

        private static string KeyPath(string cls) => $@"Software\Classes\{cls}\shell\{VerbName}";

        /// <summary>Trägt den Menüeintrag für die angegebene Oberflächen-exe ein.</summary>
        public static void Install(string guiExe)
        {
            if (!File.Exists(guiExe)) throw new FileNotFoundException(T("Kontext_ProgrammFehlt"), guiExe);
            foreach (string cls in Classes)
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath(cls)))
                {
                    k.SetValue("MUIVerb", MenuText);
                    k.SetValue("Icon", $"\"{guiExe}\",0");
                    // erlaubt auch mehr als 15 markierte Elemente
                    k.SetValue("MultiSelectModel", "Player");
                    using (RegistryKey c = k.CreateSubKey("command"))
                        c.SetValue("", $"\"{guiExe}\" /explorer \"%1\"");
                }
            }
        }

        /// <summary>
        /// Schreibt nach einem Sprachwechsel nur den Menütext eines vorhandenen Eintrags neu (Pfad und
        /// Befehl bleiben). Einträge „für alle Benutzer“ (HKLM) bleiben unverändert.
        /// </summary>
        public static void UpdateMenuText()
        {
            foreach (string cls in Classes)
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath(cls), writable: true))
                    if (k?.GetValue("MUIVerb") != null) k.SetValue("MUIVerb", MenuText);
        }

        public static void Uninstall()
        {
            foreach (string cls in Classes)
                Registry.CurrentUser.DeleteSubKeyTree(KeyPath(cls), throwOnMissingSubKey: false);
            if (IsInstalled())
                throw new InvalidOperationException(T("Kontext_AlleBenutzer"));
        }

        /// <summary>Ist der Eintrag vorhanden (für diesen Benutzer oder für alle)?</summary>
        public static bool IsInstalled()
        {
            using (RegistryKey k = Registry.ClassesRoot.OpenSubKey($@"Directory\shell\{VerbName}\command"))
                return k?.GetValue("") is string s && s.Length > 0;
        }

        /// <summary>Oberflächen-exe neben der laufenden exe (für die Befehlszeile).</summary>
        public static string GuiExeNextTo(string exePath) =>
            Path.Combine(Path.GetDirectoryName(exePath) ?? "", AppInfo.Name + ".exe");
    }
}
