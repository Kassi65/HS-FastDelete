using System;
using System.Windows.Forms;

// HubeSoft-Design (HS-CoopDesign) – Menü „Sprache“.
// Diese Datei wird unverändert in alle Programme kopiert (siehe DESIGN.md).

namespace HubeSoft.Design
{
    /// <summary>
    /// Menü „Sprache“ mit „wie Windows“ und den vier Sprachen (jeweils im Eigennamen).
    /// Nach der Wahl ist <see cref="Sprache"/> bereits umgestellt; das Programm setzt dann seine Texte neu
    /// (dabei <see cref="TexteSetzen"/> aufrufen) und speichert <see cref="Sprache.Wahl"/>.
    /// </summary>
    internal sealed class SprachMenu : ToolStripMenuItem
    {
        public SprachMenu()
        {
            Eintrag(Sprache.System, "");
            DropDownItems.Add(new ToolStripSeparator());
            foreach (var sprache in Sprache.Alle) Eintrag(sprache.Key, sprache.Value);
            TexteSetzen();
        }

        /// <summary>Der Benutzer hat eine andere Sprache gewählt.</summary>
        public event EventHandler Geaendert;

        /// <summary>Beschriftung und Häkchen an die aktive Sprache anpassen.</summary>
        public void TexteSetzen()
        {
            Text = DesignTexte.T("Sprache_Menu");
            foreach (ToolStripItem item in DropDownItems)
                if (item is ToolStripMenuItem eintrag)
                {
                    string code = (string)eintrag.Tag;
                    if (code == Sprache.System) eintrag.Text = DesignTexte.T("Sprache_System");
                    eintrag.Checked = code == Sprache.Wahl;
                }
        }

        private void Eintrag(string code, string text)
        {
            var item = new ToolStripMenuItem(text) { Tag = code };
            item.Click += (s, e) =>
            {
                if (code == Sprache.Wahl) return;
                Sprache.Setzen(code);
                TexteSetzen();
                Geaendert?.Invoke(this, EventArgs.Empty);
            };
            DropDownItems.Add(item);
        }
    }
}
