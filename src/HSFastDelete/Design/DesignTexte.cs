using System.Resources;

// HubeSoft-Design (HS-CoopDesign) – Texte der gemeinsamen Bausteine (DesignTexte[.de|.es|.fr].resx).
// Diese Datei wird unverändert in alle Programme kopiert (siehe DESIGN.md).

namespace HubeSoft.Design
{
    internal static class DesignTexte
    {
        // Der Ressourcenname ist in der .csproj fest vergeben (LogicalName), unabhängig vom Programm
        private static readonly ResourceManager Texte =
            new ResourceManager("HubeSoft.Design.DesignTexte", typeof(DesignTexte).Assembly);

        public static string T(string schluessel) => Texte.GetString(schluessel, Sprache.UiKultur) ?? schluessel;
    }
}
