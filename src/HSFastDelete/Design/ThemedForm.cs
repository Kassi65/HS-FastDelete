using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

// HubeSoft-Design (HS-CoopDesign) – Basisklasse für Fenster.
// Diese Datei wird unverändert in alle Programme kopiert (siehe DESIGN.md).

namespace HubeSoft.Design
{
    /// <summary>
    /// Fenster im HubeSoft-Design. Übernimmt alles, was in jedem Programm gleich ist:
    /// Systemschrift (mindestens 10 pt), Maße über <see cref="S"/>, Titelleiste hell/dunkel,
    /// Reaktion auf Windows-Einstellungen (App-Modus, Kontrastdesign), Menüs „Darstellung“ und „Sprache“,
    /// Einfärben aller Steuerelemente nach Typ (<see cref="ApplyTheme"/>), Knöpfe, Zeilenraster
    /// und Statusmeldungen für Screenreader.
    /// <para>
    /// Abgeleitete Fenster bauen ihre Oberfläche im Konstruktor auf und färben nur Sonderfälle in
    /// <see cref="OnApplyTheme"/>. Die gewählte Darstellung speichert das Programm selbst
    /// (Ereignis <see cref="ThemeModeChanged"/>).
    /// </para>
    /// </summary>
    internal class ThemedForm : Form
    {
        private readonly HashSet<Button> primaryButtons = new HashSet<Button>();
        private readonly HashSet<Control> themeHooks = new HashSet<Control>();
        private readonly List<ToolStripMenuItem> themeItems = new List<ToolStripMenuItem>();
        private ThemeMode themeMode;
        private ToolStripMenuItem themeMenu;
        private readonly Dictionary<Label, Func<string>> statusTexts = new Dictionary<Label, Func<string>>();

        public ThemedForm()
        {
            Font = ThemeHelper.CreateBaseFont();   // Systemschrift (folgt „Textgröße“), mindestens 10 pt
            AutoScaleMode = AutoScaleMode.None;    // skaliert wird über S() passend zu Schrift und DPI
            StartPosition = FormStartPosition.CenterScreen;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        /// <summary>Aktive Farben (Hell, Dunkel oder Windows-Kontrastdesign).</summary>
        protected Palette Palette { get; private set; } = Palette.Light;

        /// <summary>Gewählte Darstellung; ein aktives Windows-Kontrastdesign hat trotzdem Vorrang.</summary>
        public ThemeMode ThemeMode
        {
            get => themeMode;
            set
            {
                if (themeMode == value) return;
                themeMode = value;
                if (IsHandleCreated) ApplyTheme();
                ThemeModeChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Der Benutzer hat im Menü „Darstellung“ gewählt – das Programm speichert die Auswahl.</summary>
        public event EventHandler ThemeModeChanged;

        /// <summary>Rechnet eine für 10 pt bei 96 dpi gedachte Pixelgröße auf Schrift und Bildschirm um.</summary>
        protected int S(int px) => (int)Math.Round(px * DeviceDpi / 96f * Font.SizeInPoints / 10f);

        /// <summary>Schrift relativ zur Grundschrift, z. B. Überschrift: <c>FontOf(+2, FontStyle.Bold)</c>.</summary>
        protected Font FontOf(float deltaPoints, FontStyle style = FontStyle.Regular) =>
            new Font(Font.FontFamily, Font.SizeInPoints + deltaPoints, style);

        // ------------------------------------------------------------------ Fenstergröße

        /// <summary>
        /// Begrenzt Mindest- und Startgröße auf den Arbeitsbereich des Bildschirms. Die Maße entstehen
        /// über <see cref="S"/> aus Schrift und DPI; bei großer Textgröße auf einem kleinen Bildschirm
        /// (z. B. 1920×1080 mit 150 % Skalierung und 150 % Textgröße) wären sie sonst größer als der
        /// Bildschirm und das Fenster ragte unbedienbar über den Rand.
        /// </summary>
        protected override void OnLoad(EventArgs e)
        {
            // CenterScreen zentriert auf dem Bildschirm mit dem Mauszeiger – denselben hier verwenden
            Screen screen = StartPosition == FormStartPosition.CenterScreen
                ? Screen.FromPoint(MousePosition)
                : Screen.FromRectangle(Bounds);
            FitToScreen(screen.WorkingArea, moveInside: StartPosition != FormStartPosition.CenterScreen);
            base.OnLoad(e);   // zentriert danach mit der begrenzten Größe
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            FitToScreen(Screen.FromRectangle(e.SuggestedRectangle).WorkingArea, moveInside: true);
        }

        private void FitToScreen(Rectangle area, bool moveInside)
        {
            Size min = MinimumSize;
            if (min.Width > area.Width || min.Height > area.Height)
                MinimumSize = new Size(Math.Min(min.Width, area.Width), Math.Min(min.Height, area.Height));
            if (Width > area.Width || Height > area.Height)
                Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            if (moveInside && WindowState == FormWindowState.Normal && !area.Contains(Bounds))
                Location = new Point(
                    Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
                    Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }

        // ------------------------------------------------------------------ Darstellung

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTheme();   // vor dem ersten Anzeigen, damit nichts hell aufblitzt
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;   // statisches Ereignis
            base.Dispose(disposing);
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            switch (e.Category)
            {
                case UserPreferenceCategory.General:        // heller/dunkler App-Modus
                case UserPreferenceCategory.VisualStyle:
                case UserPreferenceCategory.Color:          // Kontrastdesign, Systemfarben
                case UserPreferenceCategory.Accessibility:
                    BeginInvoke((Action)ApplyTheme);
                    break;
            }
        }

        /// <summary>
        /// Färbt das ganze Fenster nach der aktiven Palette ein. Bekannte Steuerelemente werden nach
        /// ihrem Typ gefärbt; Sonderfälle ergänzt <see cref="OnApplyTheme"/>.
        /// </summary>
        protected void ApplyTheme()
        {
            Palette = ThemeHelper.Resolve(themeMode);
            Palette p = Palette;
            SuspendLayout();
            if (IsHandleCreated) ThemeHelper.SetTitleBar(Handle, p.IsDark);
            BackColor = p.Back;
            ForeColor = p.Text;

            foreach (ToolStripMenuItem item in themeItems)
            {
                item.Checked = (ThemeMode)item.Tag == themeMode;
                item.Enabled = !p.IsHighContrast;
                item.ToolTipText = p.IsHighContrast ? DesignTexte.T("Darstellung_Kontrast") : null;
            }

            foreach (Control c in Controls) ThemeControl(c, p);
            OnApplyTheme(p);
            ResumeLayout();
            Invalidate(true);
        }

        /// <summary>Für Sonderfälle der abgeleiteten Fenster (wird nach dem Einfärben aufgerufen).</summary>
        protected virtual void OnApplyTheme(Palette p) { }

        /// <summary>Hintergrund, auf dem ein Steuerelement liegt: Karte oder Fenster.</summary>
        protected static Color SurfaceOf(Control c, Palette p)
        {
            for (Control x = c.Parent; x != null; x = x.Parent)
                if (x is CardPanel || x is CardTable) return p.Card;
            return p.Back;
        }

        private void ThemeControl(Control c, Palette p)
        {
            switch (c)
            {
                case MenuStrip menu:
                    menu.Renderer = p.IsHighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new ThemedMenuRenderer(p);
                    menu.BackColor = p.Back;
                    return;
                case ToolStrip strip:
                    strip.Renderer = p.IsHighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new ThemedMenuRenderer(p);
                    strip.BackColor = SurfaceOf(c, p);
                    return;
                case HeaderBanner header: header.Palette = p; return;
                case DropZone zone: zone.Palette = p; return;
                case SlimProgressBar bar: bar.Palette = p; return;
                case ThemedListView list: list.Palette = p; return;
                case ListView list:
                    list.BackColor = p.Card;
                    list.ForeColor = p.Text;
                    Hook(list, () => ThemeHelper.SetControlTheme(list.Handle, Palette.IsDark));
                    return;
                case Button b: StyleButton(b); return;
                case CheckBox _:
                case RadioButton _:
                    var bb = (ButtonBase)c;
                    bb.FlatStyle = p.IsDark ? FlatStyle.Flat : FlatStyle.Standard;
                    bb.ForeColor = p.Text;
                    bb.BackColor = SurfaceOf(c, p);
                    return;
                case HintLabel hint:
                    hint.ForeColor = p.SubtleText;
                    hint.BackColor = SurfaceOf(c, p);
                    return;
                case Label label:
                    label.ForeColor = p.Text;
                    label.BackColor = SurfaceOf(c, p);
                    return;
                case ComboBox combo:
                    combo.BackColor = p.InputBack;
                    combo.ForeColor = p.Text;
                    Hook(combo, () => ThemeHelper.SetComboTheme(combo.Handle, Palette.IsDark));
                    return;
                case TextBoxBase _:
                case UpDownBase _:
                    c.BackColor = p.InputBack;
                    c.ForeColor = p.Text;
                    return;
                case CardPanel card: card.Palette = p; break;
                case CardTable table: table.Palette = p; break;
            }
            foreach (Control child in c.Controls) ThemeControl(child, p);
        }

        /// <summary>Fenster-Designs (SetWindowTheme) gehen erst, wenn das Steuerelement erzeugt ist.</summary>
        private void Hook(Control c, Action apply)
        {
            if (c.IsHandleCreated) apply();
            if (themeHooks.Add(c)) c.HandleCreated += (s, e) => apply();
        }

        /// <summary>
        /// Menü „Darstellung“ mit System (wie Windows), Hell und Dunkel. Im Windows-Kontrastdesign
        /// ist die Auswahl gesperrt. Die Beschriftung setzt <see cref="ApplyTexts"/>.
        /// </summary>
        protected ToolStripMenuItem CreateThemeMenu()
        {
            themeMenu = new ToolStripMenuItem();
            foreach (ThemeMode mode in new[] { ThemeMode.System, ThemeMode.Hell, ThemeMode.Dunkel })
            {
                var item = new ToolStripMenuItem { Tag = mode };
                item.Click += (s, e) => ThemeMode = (ThemeMode)((ToolStripMenuItem)s).Tag;
                themeItems.Add(item);
                themeMenu.DropDownItems.Add(item);
            }
            return themeMenu;
        }

        /// <summary>
        /// Menü „Sprache“. Nach der Wahl werden alle Texte neu gesetzt (<see cref="ApplyTexts"/>) und
        /// <see cref="LanguageChanged"/> ausgelöst – das Programm speichert die Auswahl.
        /// </summary>
        protected SprachMenu CreateLanguageMenu()
        {
            var menu = new SprachMenu();
            menu.Geaendert += (s, e) =>
            {
                ApplyTexts();
                if (IsHandleCreated) ApplyTheme();
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            };
            return menu;
        }

        /// <summary>Der Benutzer hat im Menü „Sprache“ gewählt.</summary>
        public event EventHandler LanguageChanged;

        /// <summary>
        /// Setzt alle sichtbaren Texte in der aktiven Sprache. Abgeleitete Fenster überschreiben die
        /// Methode, rufen <c>base.ApplyTexts()</c> auf und rufen sie selbst einmal im Konstruktor auf.
        /// </summary>
        protected virtual void ApplyTexts()
        {
            if (themeMenu != null)
            {
                themeMenu.Text = DesignTexte.T("Darstellung_Menu");
                foreach (ToolStripMenuItem item in themeItems)
                    item.Text = DesignTexte.T("Darstellung_" + (ThemeMode)item.Tag);
            }
            foreach (var status in statusTexts) status.Key.Text = status.Value();
        }

        /// <summary>Startwert der Darstellung (z. B. aus den Einstellungen) – ohne Ereignis.</summary>
        protected void InitThemeMode(ThemeMode mode)
        {
            themeMode = mode;
            Palette = ThemeHelper.Resolve(mode);
        }

        // ------------------------------------------------------------------ Bausteine

        /// <summary>
        /// Knopf im HubeSoft-Stil. <paramref name="primary"/> = Hauptaktion (Akzentfarbe, fett, größer) –
        /// höchstens einer je Fenster.
        /// </summary>
        protected void PrepareButton(Button b, bool primary = false)
        {
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;   // schrumpft auch beim Sprachwechsel
            b.MinimumSize = primary ? new Size(S(210), S(44)) : new Size(0, S(34));
            b.Padding = new Padding(S(10), 0, S(10), 0);
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.Cursor = Cursors.Hand;
            if (primary)
            {
                b.Font = FontOf(1f, FontStyle.Bold);
                primaryButtons.Add(b);
            }
            b.EnabledChanged += (s, e) => StyleButton(b);
        }

        /// <summary>Flache Knöpfe in den Farben der Palette; der Hauptknopf ist mit der Akzentfarbe gefüllt.</summary>
        private void StyleButton(Button b)
        {
            Palette p = Palette;
            if (p.IsHighContrast)
            {
                b.FlatStyle = FlatStyle.Standard;
                b.UseVisualStyleBackColor = true;
                b.ForeColor = SystemColors.ControlText;
                return;
            }
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            if (primaryButtons.Contains(b))
            {
                b.BackColor = b.Enabled ? p.Accent : p.DisabledBack;
                b.ForeColor = b.Enabled ? p.AccentText : p.SubtleText;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = p.AccentHover;
                b.FlatAppearance.MouseDownBackColor = p.AccentPressed;
            }
            else
            {
                b.BackColor = b.Enabled ? p.ControlBack : p.DisabledBack;
                b.ForeColor = p.Text;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = p.ControlBorder;
                b.FlatAppearance.MouseOverBackColor = p.ControlHover;
                b.FlatAppearance.MouseDownBackColor = p.ControlBorder;
            }
        }

        /// <summary>Einzeiliges Raster, dessen Elemente vertikal mittig stehen; <paramref name="fillColumn"/> nimmt den Rest.</summary>
        protected static TableLayoutPanel NewRow(int columns, int fillColumn)
        {
            var t = new TableLayoutPanel { AutoSize = true, ColumnCount = columns, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
            for (int i = 0; i < columns; i++)
                t.ColumnStyles.Add(i == fillColumn ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return t;
        }

        /// <summary>
        /// Eine Zeile einer Einstellungskarte: Bezeichnung, dann ihre Eingaben. Bezeichnung und Feld
        /// liegen bewusst im selben Container und in dieser Reihenfolge (TabIndex) – nur so melden
        /// Screenreader das Tastenkürzel der Bezeichnung beim Feld.
        /// </summary>
        protected TableLayoutPanel SettingsRow(int fillColumn, params Control[] controls)
        {
            int columns = Math.Max(controls.Length, fillColumn + 1);
            TableLayoutPanel row = NewRow(columns, fillColumn);
            row.Margin = new Padding(0, S(4), 0, S(4));
            // Eine Auswahlliste erhält ihre Höhe erst beim Erzeugen (die Zeile wäre sonst zu niedrig):
            // Mindesthöhe der Zeile = Höhe eines Textfelds
            if (controls.Any(c => c is ComboBox))
                using (var probe = new TextBox { Font = Font, BorderStyle = BorderStyle.FixedSingle })
                    row.MinimumSize = new Size(0, probe.PreferredHeight);
            for (int i = 0; i < controls.Length; i++)
            {
                Control c = controls[i];
                c.TabIndex = i;
                // vertikal mittig; Auswahllisten oben, da ihre endgültige Höhe beim Anordnen noch nicht feststeht
                if (c.Anchor == (AnchorStyles.Top | AnchorStyles.Left) && !(c is ComboBox)) c.Anchor = AnchorStyles.Left;
                bool last = i == controls.Length - 1;
                if (i > 0 && c is HintLabel) c.Margin = new Padding(S(12), 0, 0, 0);      // Hinweis rechts vom Feld
                else if (i > 0 || !(c is Label))                                         // Bezeichnung: AlignLabels
                    c.Margin = new Padding(0, 0, last ? 0 : (c is CheckBox || c is RadioButton ? S(20) : S(8)), 0);
                row.Controls.Add(c, i, 0);
            }
            return row;
        }

        /// <summary>
        /// Gibt allen Bezeichnungen der ersten Spalte dieselbe Breite, damit die Eingaben an einer Kante
        /// beginnen. Für Zeilen ohne Bezeichnung einen leeren <c>new Label()</c> mitgeben.
        /// </summary>
        protected void AlignLabels(params Label[] labels)
        {
            int width = labels.Max(l => TextRenderer.MeasureText(l.Text.Replace("&", ""), Font).Width);
            foreach (Label l in labels)
            {
                l.AutoSize = true;
                l.Anchor = AnchorStyles.Left;
                l.MinimumSize = new Size(width, 0);
                l.Margin = new Padding(0, 0, S(16), 0);
            }
        }

        /// <summary>Karte als Raster mit automatisch passender Höhe, Zeilen untereinander.</summary>
        protected CardTable NewSettingsCard(params Control[] rows)
        {
            var card = new CardTable
            {
                Radius = S(8),
                AutoSize = true,
                Dock = DockStyle.Fill,
                Padding = new Padding(S(16), S(12), S(16), S(12)),
                ColumnCount = 1,
                RowCount = rows.Length,
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < rows.Length; i++)
            {
                card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                rows[i].TabIndex = i;
                card.Controls.Add(rows[i], 0, i);
            }
            return card;
        }

        /// <summary>Kartenüberschrift (2 pt größer, fett).</summary>
        protected Label NewCardTitle(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            UseMnemonic = false,
            Font = FontOf(2f, FontStyle.Bold),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, S(10), 0),
        };

        /// <summary>
        /// Statuszeile setzen; wichtige Meldungen werden zusätzlich Screenreadern angesagt. Der Text kommt
        /// als Funktion, damit er nach einem Sprachwechsel neu erzeugt werden kann.
        /// </summary>
        protected void SetStatus(Label status, Func<string> text, bool announce)
        {
            statusTexts[status] = text;
            status.Text = text();
            if (announce) Ui.Announce(status, status.Text);
        }
    }
}
