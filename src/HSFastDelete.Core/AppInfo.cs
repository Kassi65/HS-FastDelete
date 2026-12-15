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
        public const string Description = "Dateien und Ordner blitzschnell löschen – endgültig oder in den Papierkorb";

        /// <summary>Webseite des Herstellers (auch im Installer als AppPublisherURL eingetragen).</summary>
        public const string Website = "https://hubesoft.de";

        /// <summary>Programmseite auf hubesoft.de (Menü Hilfe, Über-Dialog, Befehlszeile).</summary>
        public const string ProjectPage = "https://hubesoft.de/projekte/hs-fastdelete/";

        /// <summary>Programmbeschreibung (README) im öffentlichen GitHub-Repository.</summary>
        public const string ReadmeUrl = "https://github.com/Kassi65/HS-FastDelete#readme";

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
    }
}
