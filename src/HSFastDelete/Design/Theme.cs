using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// HubeSoft-Design (HS-CoopDesign) – Farben und Windows-Anbindung.
// Diese Datei wird unverändert in alle Programme kopiert. Änderungen hier vornehmen und in die
// Programme übernehmen (siehe DESIGN.md, Abschnitt „Pflege“).

namespace HubeSoft.Design
{
    /// <summary>Gewählte Darstellung. System = Windows-Einstellung „App-Modus“ folgen.</summary>
    internal enum ThemeMode { System, Hell, Dunkel }

    /// <summary>Bedeutung eines Listenstatus; die Farbe ergibt sich aus der aktiven Palette.</summary>
    internal enum StatusKind { Ready, Busy, Ok, Skipped, Error, Canceled }

    /// <summary>
    /// Farben einer Darstellung. Alle Textfarben erfüllen auf ihren Hintergründen (Fenster, Karte,
    /// Zebrazeile, Auswahl, Akzentknopf, Kopfbereich) WCAG 2.1 AA (Kontrast ≥ 4,5:1, geringster Wert 4,9:1).
    /// Bei Änderungen nachrechnen.
    /// </summary>
    internal sealed class Palette
    {
        public bool IsDark { get; private set; }
        public bool IsHighContrast { get; private set; }   // Windows-Kontrastdesign aktiv → nur Systemfarben

        public Color Back { get; private set; }            // Fensterhintergrund, Menüzeile
        public Color Card { get; private set; }            // Karten (Liste, Einstellungen)
        public Color CardBorder { get; private set; }
        public Color Text { get; private set; }
        public Color SubtleText { get; private set; }      // Hinweise, Ordnerpfade

        public Color HeaderStart { get; private set; }     // Kopfbereich (Verlauf)
        public Color HeaderEnd { get; private set; }
        public Color HeaderText { get; private set; }
        public Color HeaderSubText { get; private set; }

        public Color Accent { get; private set; }          // Hauptknopf, Fortschritt, Auswahlmarkierung
        public Color AccentHover { get; private set; }
        public Color AccentPressed { get; private set; }
        public Color AccentText { get; private set; }

        public Color ControlBack { get; private set; }     // normale Knöpfe
        public Color ControlBorder { get; private set; }
        public Color ControlHover { get; private set; }
        public Color DisabledBack { get; private set; }
        public Color InputBack { get; private set; }       // Eingabefelder

        public Color ListHeaderBack { get; private set; }  // Spaltenköpfe
        public Color AltRow { get; private set; }          // Zebrastreifen
        public Color Selection { get; private set; }       // ausgewählte Zeile
        public Color SelectionText { get; private set; }   // nur im Kontrastdesign abweichend
        public Color Track { get; private set; }           // Fortschrittsbalken-Spur

        public Color DropBorder { get; private set; }      // Ablagefläche
        public Color DropHover { get; private set; }
        public Color DropAccent { get; private set; }

        public Color MenuDropDown { get; private set; }    // aufgeklapptes Menü
        public Color MenuHover { get; private set; }
        public Color Border => CardBorder;

        private Color ok, error, busy, skipped, canceled;

        public Color StatusColor(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Ok: return ok;
                case StatusKind.Error: return error;
                case StatusKind.Busy: return busy;
                case StatusKind.Skipped: return skipped;
                case StatusKind.Canceled: return canceled;
                default: return Text;
            }
        }

        public static readonly Palette Light = new Palette
        {
            Back = Color.FromArgb(243, 243, 243),
            Card = Color.White,
            CardBorder = Color.FromArgb(225, 225, 225),
            Text = Color.FromArgb(26, 26, 26),
            SubtleText = Color.FromArgb(96, 96, 96),
            HeaderStart = Color.FromArgb(0, 95, 184),
            HeaderEnd = Color.FromArgb(0, 62, 128),
            HeaderText = Color.White,
            HeaderSubText = Color.FromArgb(214, 230, 250),
            Accent = Color.FromArgb(0, 95, 184),
            AccentHover = Color.FromArgb(0, 80, 160),
            AccentPressed = Color.FromArgb(0, 66, 135),
            AccentText = Color.White,
            ControlBack = Color.FromArgb(251, 251, 251),
            ControlBorder = Color.FromArgb(200, 200, 200),
            ControlHover = Color.FromArgb(236, 241, 248),
            DisabledBack = Color.FromArgb(230, 230, 230),
            InputBack = Color.White,
            ListHeaderBack = Color.FromArgb(247, 248, 250),
            AltRow = Color.FromArgb(248, 249, 251),
            Selection = Color.FromArgb(218, 232, 250),
            SelectionText = Color.FromArgb(26, 26, 26),
            Track = Color.FromArgb(222, 222, 222),
            DropBorder = Color.FromArgb(150, 175, 210),
            DropHover = Color.FromArgb(240, 246, 253),
            DropAccent = Color.FromArgb(0, 95, 184),
            MenuDropDown = Color.White,
            MenuHover = Color.FromArgb(218, 232, 250),
            ok = Color.FromArgb(0, 110, 0),
            error = Color.FromArgb(178, 34, 34),
            busy = Color.FromArgb(0, 90, 200),
            skipped = Color.FromArgb(96, 96, 96),
            canceled = Color.FromArgb(160, 74, 0),
        };

        // Angelehnt an die dunklen Farben von Windows 11
        public static readonly Palette Dark = new Palette
        {
            IsDark = true,
            Back = Color.FromArgb(32, 32, 32),
            Card = Color.FromArgb(43, 43, 43),
            CardBorder = Color.FromArgb(60, 60, 60),
            Text = Color.FromArgb(240, 240, 240),
            SubtleText = Color.FromArgb(180, 180, 180),
            HeaderStart = Color.FromArgb(16, 64, 118),
            HeaderEnd = Color.FromArgb(10, 40, 78),
            HeaderText = Color.White,
            HeaderSubText = Color.FromArgb(214, 230, 250),
            Accent = Color.FromArgb(0, 103, 192),
            AccentHover = Color.FromArgb(0, 88, 168),
            AccentPressed = Color.FromArgb(0, 74, 145),
            AccentText = Color.White,
            ControlBack = Color.FromArgb(55, 55, 55),
            ControlBorder = Color.FromArgb(85, 85, 85),
            ControlHover = Color.FromArgb(68, 68, 68),
            DisabledBack = Color.FromArgb(50, 50, 50),
            InputBack = Color.FromArgb(32, 32, 32),
            ListHeaderBack = Color.FromArgb(50, 50, 50),
            AltRow = Color.FromArgb(48, 48, 48),
            Selection = Color.FromArgb(40, 54, 72),
            SelectionText = Color.FromArgb(240, 240, 240),
            Track = Color.FromArgb(64, 64, 64),
            DropBorder = Color.FromArgb(90, 110, 140),
            DropHover = Color.FromArgb(48, 54, 62),
            DropAccent = Color.FromArgb(110, 180, 255),
            MenuDropDown = Color.FromArgb(43, 43, 43),
            MenuHover = Color.FromArgb(62, 62, 62),
            ok = Color.FromArgb(120, 210, 105),
            error = Color.FromArgb(255, 135, 125),
            busy = Color.FromArgb(110, 180, 255),
            skipped = Color.FromArgb(180, 180, 180),
            canceled = Color.FromArgb(255, 180, 90),
        };

        /// <summary>
        /// Windows-Kontrastdesign: ausschließlich Systemfarben, damit die vom Benutzer gewählten
        /// Kontrastfarben gelten. Wird jedes Mal neu erzeugt, da sich die Systemfarben ändern können.
        /// </summary>
        public static Palette CreateHighContrast() => new Palette
        {
            IsHighContrast = true,
            Back = SystemColors.Control,
            Card = SystemColors.Window,
            CardBorder = SystemColors.WindowText,
            Text = SystemColors.WindowText,
            SubtleText = SystemColors.WindowText,
            HeaderStart = SystemColors.Window,
            HeaderEnd = SystemColors.Window,
            HeaderText = SystemColors.WindowText,
            HeaderSubText = SystemColors.WindowText,
            Accent = SystemColors.Highlight,
            AccentHover = SystemColors.Highlight,
            AccentPressed = SystemColors.Highlight,
            AccentText = SystemColors.HighlightText,
            ControlBack = SystemColors.Control,
            ControlBorder = SystemColors.ControlText,
            ControlHover = SystemColors.Control,
            DisabledBack = SystemColors.Control,
            InputBack = SystemColors.Window,
            ListHeaderBack = SystemColors.Control,
            AltRow = SystemColors.Window,
            Selection = SystemColors.Highlight,
            SelectionText = SystemColors.HighlightText,
            Track = SystemColors.Window,
            DropBorder = SystemColors.WindowText,
            DropHover = SystemColors.Window,
            DropAccent = SystemColors.WindowText,
            MenuDropDown = SystemColors.Menu,
            MenuHover = SystemColors.Highlight,
            ok = SystemColors.WindowText,
            error = SystemColors.WindowText,
            busy = SystemColors.WindowText,
            skipped = SystemColors.WindowText,
            canceled = SystemColors.WindowText,
        };
    }

    internal static class ThemeHelper
    {
        /// <summary>true, wenn Windows für Apps den dunklen Modus eingestellt hat.</summary>
        public static bool SystemUsesDarkMode()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
                }
            }
            catch { return false; }
        }

        /// <summary>Ein aktives Windows-Kontrastdesign hat immer Vorrang vor der gewählten Darstellung.</summary>
        public static Palette Resolve(ThemeMode mode)
        {
            if (SystemInformation.HighContrast) return Palette.CreateHighContrast();
            bool dark = mode == ThemeMode.Dunkel || (mode == ThemeMode.System && SystemUsesDarkMode());
            return dark ? Palette.Dark : Palette.Light;
        }

        /// <summary>
        /// Grundschrift: Windows-Systemschrift (berücksichtigt die Windows-Einstellung „Textgröße“),
        /// mindestens aber 10 pt für gute Lesbarkeit.
        /// </summary>
        public static Font CreateBaseFont()
        {
            Font sys = SystemFonts.MessageBoxFont;
            return new Font(sys.FontFamily, Math.Max(10f, sys.SizeInPoints), FontStyle.Regular, GraphicsUnit.Point);
        }

        /// <summary>Titelleiste hell/dunkel (Windows 10 ab 1809 und Windows 11).</summary>
        public static void SetTitleBar(IntPtr hwnd, bool dark)
        {
            int on = dark ? 1 : 0;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE; 19 = derselbe Wert auf Windows 10 vor 20H1
            if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));
        }

        /// <summary>Bildlaufleisten u. ä. eines Steuerelements hell/dunkel darstellen.</summary>
        public static void SetControlTheme(IntPtr hwnd, bool dark)
        {
            SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : "Explorer", null);
        }

        /// <summary>Auswahlliste (ComboBox) inkl. Pfeil hell/dunkel darstellen.</summary>
        public static void SetComboTheme(IntPtr hwnd, bool dark)
        {
            SetWindowTheme(hwnd, dark ? "DarkMode_CFD" : null, null);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);
    }

    /// <summary>Zeichnet Menüzeile und Menüs in den Farben der Palette (hell und dunkel).</summary>
    internal sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly Palette p;

        public ThemedMenuRenderer(Palette palette) : base(new PaletteColorTable(palette))
        {
            p = palette;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? p.Text : p.SubtleText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = p.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // Häkchen selbst zeichnen, damit es auch im dunklen Modus sichtbar ist
            Rectangle r = e.ImageRectangle;
            using (var pen = new Pen(p.Text, Math.Max(1.5f, r.Height / 9f)))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawLines(pen, new[]
                {
                    new PointF(r.Left + r.Width * 0.20f, r.Top + r.Height * 0.52f),
                    new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.74f),
                    new PointF(r.Left + r.Width * 0.82f, r.Top + r.Height * 0.28f),
                });
            }
        }

        private sealed class PaletteColorTable : ProfessionalColorTable
        {
            private readonly Palette p;
            public PaletteColorTable(Palette palette) { p = palette; UseSystemColors = false; }

            public override Color MenuStripGradientBegin => p.Back;
            public override Color MenuStripGradientEnd => p.Back;
            public override Color ToolStripDropDownBackground => p.MenuDropDown;
            public override Color ImageMarginGradientBegin => p.MenuDropDown;
            public override Color ImageMarginGradientMiddle => p.MenuDropDown;
            public override Color ImageMarginGradientEnd => p.MenuDropDown;
            public override Color MenuBorder => p.Border;
            public override Color MenuItemBorder => p.Border;
            public override Color MenuItemSelected => p.MenuHover;
            public override Color MenuItemSelectedGradientBegin => p.MenuHover;
            public override Color MenuItemSelectedGradientEnd => p.MenuHover;
            public override Color MenuItemPressedGradientBegin => p.MenuDropDown;
            public override Color MenuItemPressedGradientMiddle => p.MenuDropDown;
            public override Color MenuItemPressedGradientEnd => p.MenuDropDown;
            public override Color CheckBackground => p.MenuDropDown;
            public override Color CheckSelectedBackground => p.MenuHover;
            public override Color CheckPressedBackground => p.MenuHover;
            public override Color SeparatorDark => p.Border;
            public override Color SeparatorLight => p.Border;
        }
    }
}
