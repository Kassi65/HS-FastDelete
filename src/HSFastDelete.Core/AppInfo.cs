using System;
using System.IO;
using System.Reflection;

namespace HubeSoft.FastDelete
{
    /// <summary>Programmangaben aus den Assembly-Attributen (gepflegt in src\Directory.Build.props) und Datenordner.</summary>
    public static class AppInfo
    {
        /// <summary>Muss zu &lt;AssemblyName&gt; in der .csproj passen.</summary>
        public const string Name = "HS-FastDelete";

        /// <summary>Kurzbeschreibung für Kopfbereich und Über-Dialog.</summary>
        public static string Description => Texte.T("App_Beschreibung");

        /// <summary>Webseite des Herstellers (auch im Installer als AppPublisherURL eingetragen).</summary>
        public const string Website = "https://hubesoft.de";

        /// <summary>Programmseite auf hubesoft.de (Menü Hilfe, Über-Dialog, Befehlszeile).</summary>
        public const string ProjectPage = "https://hubesoft.de/projekte/hs-fastdelete/";

        /// <summary>Programmbeschreibung (README) im öffentlichen GitHub-Repository, in der aktiven Sprache.</summary>
        public static string ReadmeUrl
        {
            get
            {
                const string repo = "https://github.com/Kassi65/HS-FastDelete";
                string code = HubeSoft.Design.Sprache.Aktiv;
                return code == "en" ? repo + "#readme" : repo + "/blob/main/README." + code + ".md";
            }
        }

        private static readonly Assembly Self = typeof(AppInfo).Assembly;

        public static string Version =>
            Self.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Self.GetName().Version.ToString(3);

        public static string Copyright =>
            Self.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "";

        /// <summary>Kurzname der Befehlszeile (HS-fDel.exe).</summary>
        public const string CliName = "HS-fDel";

        /// <summary>%LOCALAPPDATA%\HubeSoft\&lt;Name&gt;\Protokolle – ein Protokoll je Lauf.</summary>
        public static string LogFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HubeSoft", Name, "Protokolle");

        /// <summary>%APPDATA%\HubeSoft\&lt;Name&gt; – Einstellungen.</summary>
        public static string DataFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HubeSoft", Name);

        /// <summary>Einstellungsdatei der Oberfläche (je Zeile „Schlüssel=Wert“).</summary>
        public static string SettingsFile => Path.Combine(DataFolder, "einstellungen.ini");

        /// <summary>Im Programm gewählte Sprache – gilt auch für die Befehlszeile; sonst „wie Windows“.</summary>
        public static string SavedLanguage()
        {
            try
            {
                if (File.Exists(SettingsFile))
                    foreach (string line in File.ReadAllLines(SettingsFile))
                        if (line.StartsWith("Sprache=", StringComparison.OrdinalIgnoreCase))
                            return line.Substring("Sprache=".Length).Trim();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return HubeSoft.Design.Sprache.System;
        }
    }
}
