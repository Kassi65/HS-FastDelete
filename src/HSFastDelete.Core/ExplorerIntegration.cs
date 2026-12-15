using System;
using System.IO;
using Microsoft.Win32;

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
        public const string MenuText = "Mit HS-FastDelete löschen";
        private const string VerbName = "HS-FastDelete";
        private static readonly string[] Classes = { "*", "Directory" };

        private static string KeyPath(string cls) => $@"Software\Classes\{cls}\shell\{VerbName}";

        /// <summary>Trägt den Menüeintrag für die angegebene Oberflächen-exe ein.</summary>
        public static void Install(string guiExe)
        {
            if (!File.Exists(guiExe)) throw new FileNotFoundException("Das Programm wurde nicht gefunden.", guiExe);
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

        public static void Uninstall()
        {
            foreach (string cls in Classes)
                Registry.CurrentUser.DeleteSubKeyTree(KeyPath(cls), throwOnMissingSubKey: false);
            if (IsInstalled())
                throw new InvalidOperationException("Der Eintrag wurde bei der Installation für alle Benutzer angelegt. " +
                    "Er lässt sich nur über eine Neuinstallation (ohne „Kontextmenü“) oder die Deinstallation entfernen.");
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
