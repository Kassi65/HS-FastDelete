using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HubeSoft.Design;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Hauptfenster: Menüzeile · Kopfbereich · Karte „Zu löschende Elemente“ (Werkzeugleiste + Liste bzw.
    /// Ablagefläche) · Karte „Einstellungen“ (Löschart, Threads, Schließen) · Aktionsleiste.
    /// Der Inhalt lässt sich als Vorgabe (*.fdel) speichern und wieder öffnen.
    /// </summary>
    internal sealed class MainForm : ThemedForm
    {
        // Alle sichtbaren Texte setzt ApplyTexts() – nur so wirkt ein Sprachwechsel sofort.
        // „&“ in den Texten markiert das Tastenkürzel (Alt + Buchstabe); je Sprache jedes nur einmal.

        /// <summary>Ein Listeneintrag (Pfad oder Muster wie D:\Temp\*.tmp) mit dem Ergebnis des letzten Laufs.</summary>
        private sealed class Entry
        {
            public Entry(string path, bool canRecycle) { Path = path; CanRecycle = canRecycle; }
            public string Path { get; }
            public bool CanRecycle { get; }
            public bool Done { get; set; }
            public StatusKind Kind { get; set; } = StatusKind.Ready;
            /// <summary>Text der Spalten „Art“ und „Ergebnis“ – als Funktion, damit er der Sprache folgt.</summary>
            public Func<string> Art { get; set; } = () => "";
            public Func<string> Result { get; set; } = () => "";
        }

        // Menü
        private readonly MenuStrip menu = new MenuStrip();
        private readonly ToolStripMenuItem mnuFile = new ToolStripMenuItem();
        private ToolStripMenuItem mnuTheme;
        private SprachMenu mnuLanguage;
        private readonly ToolStripMenuItem mnuNew = new ToolStripMenuItem { ShortcutKeys = Keys.Control | Keys.N };
        private readonly ToolStripMenuItem mnuOpen = new ToolStripMenuItem { ShortcutKeys = Keys.Control | Keys.O };
        private readonly ToolStripMenuItem mnuSave = new ToolStripMenuItem { ShortcutKeys = Keys.Control | Keys.S };
        private readonly ToolStripMenuItem mnuSaveAs = new ToolStripMenuItem { ShortcutKeys = Keys.Control | Keys.Shift | Keys.S };
        private readonly ToolStripMenuItem mnuAddFiles = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuAddFolders = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuClear = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuLogFolder = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuExit = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuExtras = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuConfirm = new ToolStripMenuItem { CheckOnClick = true };
        private readonly ToolStripMenuItem mnuReadOnly = new ToolStripMenuItem { CheckOnClick = true };
        private readonly ToolStripMenuItem mnuExplorer = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuTask = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuHelp = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuCli = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuWebsite = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuReadme = new ToolStripMenuItem();
        private readonly ToolStripMenuItem mnuAbout = new ToolStripMenuItem();

        // Kopf und Karten
        private readonly HeaderBanner header = new HeaderBanner();
        private readonly CardPanel listCard = new CardPanel();
        private Label lblListTitle;
        private readonly Label lblCount = new HintLabel();
        private readonly Button btnAddFiles = new Button();
        private readonly Button btnAddFolders = new Button();
        private readonly Button btnRemove = new Button();
        private readonly ThemedListView list = new ThemedListView();
        private readonly DropZone dropZone = new DropZone();

        // Karte „Einstellungen“ – Bezeichnung (mit Tastenkürzel) immer direkt vor ihrem Feld
        private readonly Label lblMode = new Label();
        private readonly RadioButton rbRecycle = new RadioButton { AutoSize = true };
        private readonly RadioButton rbPermanent = new RadioButton { AutoSize = true };
        private readonly HintLabel lblModeHint = new HintLabel { AutoSize = true };
        private readonly Label lblParallel = new Label();
        private readonly ComboBox cmbParallel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly HintLabel lblParallelHint = new HintLabel();
        private readonly Label lblRetries = new Label();
        private readonly NumericUpDown numRetries = new NumericUpDown { Minimum = 0, Maximum = JobRunner.MaxRetries };
        private readonly HintLabel lblRetriesHint = new HintLabel();
        private readonly Label lblAfter = new Label();
        private readonly CheckBox chkClose = new CheckBox { AutoSize = true };

        // Aktionsleiste
        private readonly Label lblStatus = new Label { AutoSize = false, AutoEllipsis = true, UseMnemonic = false };
        private readonly HintLabel lblDetail = new HintLabel { AutoSize = false, AutoEllipsis = true };
        private readonly SlimProgressBar progress = new SlimProgressBar();
        private readonly Button btnLog = new Button();
        private readonly Button btnStart = new Button();

        private static readonly int[] ParallelValues = { 0, 1, 2, 4, 8, 16, 32, 64 };

        private readonly bool fromExplorer;
        private readonly bool auto;
        private string jobPath;          // geöffnete bzw. gespeicherte Vorgabe oder null
        private bool dirty;              // Vorgabe geändert, aber nicht gespeichert
        private bool loading;            // während Laden/Aufbau keine Änderungen melden
        private string lastLog;          // Protokoll des letzten Laufs
        private CancellationTokenSource cts;   // != null, solange ein Lauf läuft
        private bool closeWhenDone;

        private bool Running => cts != null;

        public int ExitCode { get; private set; }

        /// <param name="paths">Pfade aus der Befehlszeile bzw. dem Explorer.</param>
        /// <param name="fromExplorer">Aufruf über das Kontextmenü: keine Vorgabe, Fenster danach schließen.</param>
        /// <param name="job">Vorgabe, die geöffnet werden soll, oder null.</param>
        /// <param name="auto">Vorgabe sofort ausführen und Fenster danach schließen (Aufgabenplanung).</param>
        public MainForm(string[] paths, bool fromExplorer, string job, bool auto)
        {
            this.fromExplorer = fromExplorer;
            this.auto = auto;
            loading = true;
            InitThemeMode(Settings.LoadTheme());
            ThemeModeChanged += (s, e) => Settings.SaveTheme(ThemeMode);
            BuildUi();
            ApplyTexts();
            WireEvents();
            LanguageChanged += (s, e) => ChangeLanguage();
            (Settings.LoadMode() == DeleteMode.Endgueltig ? rbPermanent : rbRecycle).Checked = true;
            cmbParallel.SelectedIndex = Math.Max(0, Array.IndexOf(ParallelValues, Settings.LoadParallel()));
            numRetries.Value = Settings.LoadRetries();
            chkClose.Checked = fromExplorer;
            loading = false;
            UpdateUi();
            UpdateTitle();
            SetStatus(lblStatus, () => T("Status_Bereit"), announce: false);

            Shown += (s, e) =>
            {
                if (job != null && !LoadJob(job, remember: !auto) && auto) { ExitCode = 3; Close(); return; }
                if (paths != null && paths.Length > 0) AddPaths(paths);
                btnStart.Focus();
                if (fromExplorer) { Activate(); BringToFront(); }
                if (auto) StartOrCancel();
            };
        }

        // ------------------------------------------------------------------ Aufbau

        private void BuildUi()
        {
            Text = AppInfo.Name;
            Size = new Size(S(1000), S(760));
            MinimumSize = new Size(S(860), S(640));
            AllowDrop = true;
            Icon appIcon = LoadAppIcon(32);
            if (appIcon != null) Icon = appIcon;

            mnuFile.DropDownItems.AddRange(new ToolStripItem[]
            {
                mnuNew, mnuOpen, mnuSave, mnuSaveAs, new ToolStripSeparator(),
                mnuAddFiles, mnuAddFolders, mnuClear, new ToolStripSeparator(),
                mnuLogFolder, new ToolStripSeparator(), mnuExit
            });
            mnuExtras.DropDownItems.AddRange(new ToolStripItem[] { mnuConfirm, mnuReadOnly, new ToolStripSeparator(), mnuExplorer, mnuTask });
            mnuHelp.DropDownItems.AddRange(new ToolStripItem[] { mnuCli, new ToolStripSeparator(), mnuWebsite, mnuReadme, new ToolStripSeparator(), mnuAbout });
            mnuTheme = CreateThemeMenu();
            mnuLanguage = CreateLanguageMenu();
            menu.Items.AddRange(new ToolStripItem[] { mnuFile, mnuTheme, mnuLanguage, mnuExtras, mnuHelp });
            menu.Font = Font;
            menu.Padding = new Padding(S(8), S(2), 0, S(2));
            MainMenuStrip = menu;

            header.Dock = DockStyle.Top;
            header.Height = S(76);
            header.Padding = new Padding(S(20), 0, S(20), 0);
            header.Gap = S(14);
            header.Title = AppInfo.Name;
            header.TitleFont = FontOf(6f, FontStyle.Bold);
            header.SubtitleFont = Font;
            Icon big = LoadAppIcon(S(44));
            if (big != null) header.Logo = big.ToBitmap();
            header.AllowDrop = true;

            BuildListCard();
            CardTable settingsCard = BuildSettingsCard();
            TableLayoutPanel actionBar = BuildActionBar();

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Padding = new Padding(S(20), S(16), S(20), S(16));
            listCard.Dock = DockStyle.Fill;
            listCard.Margin = new Padding(0, 0, 0, S(12));
            settingsCard.Margin = new Padding(0, 0, 0, S(14));
            actionBar.Dock = DockStyle.Fill;
            actionBar.Margin = Padding.Empty;
            root.Controls.Add(listCard, 0, 0);
            root.Controls.Add(settingsCard, 0, 1);
            root.Controls.Add(actionBar, 0, 2);

            Controls.Add(root);
            Controls.Add(header);
            Controls.Add(menu);

            int tab = 0;
            foreach (Control c in new Control[] { root, listCard, settingsCard, actionBar })
                c.TabIndex = tab++;
        }

        private void BuildListCard()
        {
            listCard.Radius = S(8);
            listCard.Padding = new Padding(S(16), S(12), S(16), S(16));

            TableLayoutPanel toolbar = NewRow(6, 2);
            toolbar.Dock = DockStyle.Top;
            lblCount.Anchor = AnchorStyles.Left;
            lblCount.Margin = new Padding(0, S(2), 0, 0);
            foreach (Button b in new[] { btnAddFiles, btnAddFolders, btnRemove })
            {
                PrepareButton(b);
                b.Margin = new Padding(S(8), 0, 0, 0);
            }
            lblListTitle = NewCardTitle("");
            toolbar.Controls.Add(lblListTitle, 0, 0);
            toolbar.Controls.Add(lblCount, 1, 0);
            toolbar.Controls.Add(new Label { AutoSize = true, Margin = Padding.Empty }, 2, 0);
            toolbar.Controls.Add(btnAddFiles, 3, 0);
            toolbar.Controls.Add(btnAddFolders, 4, 0);
            toolbar.Controls.Add(btnRemove, 5, 0);
            btnAddFiles.TabIndex = 0;
            btnAddFolders.TabIndex = 1;
            btnRemove.TabIndex = 2;

            var spacer = new Panel { Dock = DockStyle.Top, Height = S(12) };

            var host = new Panel { Dock = DockStyle.Fill };
            list.Dock = DockStyle.Fill;
            list.AllowDrop = true;
            list.SetRowHeight(34);
            list.Columns.Add("", S(480));
            list.Columns.Add("", S(170));
            list.Columns.Add("", S(200));
            list.PathColumn = 0;
            list.SubtleColumns = new[] { 1 };
            list.StatusColumn = 2;
            list.StatusOf = item => ((Entry)item.Tag).Kind;

            dropZone.Dock = DockStyle.Fill;
            dropZone.AllowDrop = true;
            dropZone.Radius = S(8);
            dropZone.MainFont = FontOf(3f);

            host.Controls.Add(list);
            host.Controls.Add(dropZone);
            host.TabIndex = 3;
            listCard.Controls.Add(host);
            listCard.Controls.Add(spacer);
            listCard.Controls.Add(toolbar);
        }

        private CardTable BuildSettingsCard()
        {
            AlignLabels(lblMode, lblParallel, lblRetries, lblAfter);

            cmbParallel.Items.AddRange(ParallelValues.Select(v => v == 0 ? T("Wahl_Automatisch") : v.ToString()).Cast<object>().ToArray());
            cmbParallel.Width = S(150);
            numRetries.Width = S(80);

            return NewSettingsCard(
                SettingsRow(3, lblMode, rbRecycle, rbPermanent, lblModeHint),
                SettingsRow(3, lblParallel, cmbParallel, lblParallelHint),
                SettingsRow(3, lblRetries, numRetries, lblRetriesHint),
                SettingsRow(2, lblAfter, chkClose));
        }

        private TableLayoutPanel BuildActionBar()
        {
            var bar = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, RowCount = 3 };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 3; i++) bar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            int lineH = TextRenderer.MeasureText("Ag", Font).Height;
            lblStatus.Height = lineH + S(2);
            lblStatus.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            lblStatus.Margin = new Padding(S(2), 0, S(24), S(2));
            lblDetail.Height = lineH + S(2);
            lblDetail.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblDetail.Margin = new Padding(S(2), 0, S(24), S(6));
            progress.Height = S(8);
            progress.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            progress.Margin = new Padding(S(2), 0, S(24), 0);
            progress.Maximum = 1000;

            PrepareButton(btnLog);
            btnLog.Anchor = AnchorStyles.Right;
            btnLog.Margin = new Padding(0, 0, S(10), 0);
            PrepareButton(btnStart, primary: true);
            btnStart.Anchor = AnchorStyles.Right;
            btnStart.Margin = Padding.Empty;

            bar.Controls.Add(lblStatus, 0, 0);
            bar.Controls.Add(lblDetail, 0, 1);
            bar.Controls.Add(progress, 0, 2);
            bar.Controls.Add(btnLog, 1, 0);
            bar.Controls.Add(btnStart, 2, 0);
            bar.SetRowSpan(btnLog, 3);
            bar.SetRowSpan(btnStart, 3);
            return bar;
        }

        // ------------------------------------------------------------------ Sprache

        protected override void ApplyTexts()
        {
            base.ApplyTexts();
            // eigene Kürzel: „Darstellung“ und „Sprache“ passend zu den Menüs dieses Fensters
            mnuTheme.Text = T("Menu_Darstellung");
            mnuLanguage.TexteSetzen();
            mnuLanguage.Text = T("Menu_Sprache");

            menu.AccessibleName = T("Menuezeile");
            mnuFile.Text = T("Menu_Datei");
            mnuExtras.Text = T("Menu_Extras");
            mnuHelp.Text = T("Menu_Hilfe");
            mnuNew.Text = T("Menu_Neu");
            mnuOpen.Text = T("Menu_Oeffnen");
            mnuSave.Text = T("Menu_Speichern");
            mnuSaveAs.Text = T("Menu_SpeichernUnter");
            mnuAddFiles.Text = T("Menu_Dateien");
            mnuAddFolders.Text = T("Menu_Ordner");
            mnuClear.Text = T("Menu_Leeren");
            mnuLogFolder.Text = T("Menu_Protokollordner");
            mnuExit.Text = T("Menu_Beenden");
            mnuConfirm.Text = T("Menu_Nachfragen");
            mnuReadOnly.Text = T("Menu_Schreibschutz");
            mnuExplorer.Text = T("Menu_Explorer");
            mnuTask.Text = T("Menu_Aufgabe");
            mnuCli.Text = T("Menu_Befehlszeile");
            mnuWebsite.Text = T("Menu_Webseite");
            mnuReadme.Text = T("Menu_Readme");
            mnuAbout.Text = F("Menu_Ueber", AppInfo.Name);

            lblListTitle.Text = T("Karte_Elemente");
            btnAddFiles.Text = T("Knopf_Dateien");
            btnAddFolders.Text = T("Knopf_Ordner");
            btnRemove.Text = T("Knopf_Entfernen");
            list.Columns[0].Text = T("Spalte_Pfad");
            list.Columns[1].Text = T("Spalte_Art");
            list.Columns[2].Text = T("Spalte_Ergebnis");
            list.AccessibleName = T("Karte_Elemente");
            list.AccessibleDescription = T("Liste_Info");
            foreach (ListViewItem item in list.Items)
            {
                var entry = (Entry)item.Tag;
                item.SubItems[1].Text = entry.Art();
                item.SubItems[2].Text = entry.Result();
            }
            dropZone.MainText = T("Ablage_Haupt");
            dropZone.SubText = T("Ablage_Unter");
            dropZone.AccessibleName = T("Ablage_Name");

            lblMode.Text = T("Feld_Loeschart");
            rbRecycle.Text = T("Wahl_Papierkorb");
            rbPermanent.Text = T("Wahl_Endgueltig");
            rbPermanent.AccessibleDescription = T("Info_Endgueltig");
            lblParallel.Text = T("Feld_Gleichzeitig");
            cmbParallel.AccessibleName = T("Name_Gleichzeitig");
            lblParallelHint.Text = T("Hinweis_Threads");
            cmbParallel.AccessibleDescription = lblParallelHint.Text;
            bool before = loading;
            loading = true;   // der neue Eintragstext ist keine Änderung der Vorgabe
            int selected = cmbParallel.SelectedIndex;
            cmbParallel.Items[0] = T("Wahl_Automatisch");
            cmbParallel.SelectedIndex = selected;
            loading = before;
            lblRetries.Text = T("Feld_Wiederholen");
            numRetries.AccessibleName = T("Name_Wiederholen");
            lblRetriesHint.Text = T("Hinweis_Wiederholen");
            numRetries.AccessibleDescription = lblRetriesHint.Text;
            lblAfter.Text = T("Feld_Danach");
            chkClose.Text = T("Option_Schliessen");
            chkClose.AccessibleDescription = T("Info_Schliessen");
            AlignLabels(lblMode, lblParallel, lblRetries, lblAfter);

            lblDetail.AccessibleName = T("Name_AktuellerOrdner");
            progress.AccessibleName = T("Name_Fortschritt");
            btnLog.Text = T("Knopf_Protokoll");
            btnLog.AccessibleDescription = T("Info_Protokoll");
            btnStart.Text = T(Running ? "Knopf_Abbrechen" : "Knopf_Loeschen");
        }

        /// <summary>Nach der Wahl im Menü „Sprache“: merken, Kopfbereich und Explorer-Kontextmenü anpassen.</summary>
        private void ChangeLanguage()
        {
            Settings.SaveLanguage(Sprache.Wahl);
            UpdateTitle();
            UpdateUi();
            header.Invalidate();
            dropZone.Invalidate();
            try { ExplorerIntegration.UpdateMenuText(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                // Der alte Menütext bleibt dann stehen
            }
        }

        private static Icon LoadAppIcon(int size)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    return s == null ? null : new Icon(s, size, size);
            }
            catch { return null; }
        }

        private void WireEvents()
        {
            foreach (Control c in new Control[] { this, list, dropZone, header })
            {
                c.DragEnter += (s, e) =>
                {
                    bool ok = !Running && e.Data.GetDataPresent(DataFormats.FileDrop);
                    // „Verknüpfen“ statt „Kopieren“/„Verschieben“: der Explorer soll nichts mit den Dateien tun
                    e.Effect = ok ? DragDropEffects.Link : DragDropEffects.None;
                    dropZone.IsDragTarget = ok && s == dropZone;
                };
                c.DragDrop += (s, e) =>
                {
                    dropZone.IsDragTarget = false;
                    if (!Running && e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths);
                };
            }
            dropZone.DragLeave += (s, e) => dropZone.IsDragTarget = false;
            dropZone.Activated += (s, e) => ChooseFolders();

            list.ItemSelectionChanged += (s, e) => UpdateUi();
            list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete) RemoveSelected();
                else if (e.KeyCode == Keys.A && e.Control) foreach (ListViewItem i in list.Items) i.Selected = true;
            };
            list.DoubleClick += (s, e) =>
            {
                if (list.SelectedItems.Count == 0) return;
                string p = ((Entry)list.SelectedItems[0].Tag).Path;
                if (PathRules.Exists(p)) Process.Start("explorer.exe", $"/select,\"{p}\"");
            };

            btnAddFiles.Click += (s, e) => ChooseFiles();
            btnAddFolders.Click += (s, e) => ChooseFolders();
            btnRemove.Click += (s, e) => RemoveSelected();
            rbRecycle.CheckedChanged += (s, e) => { if (rbRecycle.Checked) SettingChanged(); };
            rbPermanent.CheckedChanged += (s, e) => { if (rbPermanent.Checked) SettingChanged(); };
            cmbParallel.SelectedIndexChanged += (s, e) => SettingChanged();
            numRetries.ValueChanged += (s, e) => SettingChanged();
            chkClose.CheckedChanged += (s, e) => { if (jobPath != null && !loading) MarkDirty(); };

            mnuNew.Click += (s, e) => NewJob();
            mnuOpen.Click += (s, e) => OpenJob();
            mnuSave.Click += (s, e) => SaveJob(jobPath);
            mnuSaveAs.Click += (s, e) => SaveJob(null);
            mnuAddFiles.Click += (s, e) => ChooseFiles();
            mnuAddFolders.Click += (s, e) => ChooseFolders();
            mnuClear.Click += (s, e) => { if (!Running && list.Items.Count > 0) { list.Items.Clear(); MarkDirty(); UpdateUi(); } };
            mnuLogFolder.Click += (s, e) =>
            {
                Directory.CreateDirectory(AppInfo.LogFolder);
                Process.Start("explorer.exe", $"\"{AppInfo.LogFolder}\"");
            };
            mnuExit.Click += (s, e) => Close();
            mnuExtras.DropDownOpening += (s, e) => mnuExplorer.Checked = ExplorerIntegration.IsInstalled();
            mnuConfirm.Checked = Settings.LoadConfirmPermanent();
            mnuConfirm.CheckedChanged += (s, e) =>
            {
                Settings.SaveConfirmPermanent(mnuConfirm.Checked);
                UpdateUi();
                string key = mnuConfirm.Checked ? "Status_Nachfragen" : "Status_OhneRueckfrage";
                SetStatus(lblStatus, () => T(key), announce: true);
            };
            mnuReadOnly.Checked = Settings.LoadDeleteReadOnly();
            mnuReadOnly.CheckedChanged += (s, e) =>
            {
                Settings.SaveDeleteReadOnly(mnuReadOnly.Checked);
                string key = mnuReadOnly.Checked ? "Status_SchreibschutzAn" : "Status_SchreibschutzAus";
                SetStatus(lblStatus, () => T(key), announce: true);
            };
            mnuExplorer.Click += (s, e) => ToggleExplorer();
            mnuTask.Click += (s, e) => CopyTaskCommand();
            mnuCli.Click += (s, e) => MessageBox.Show(this, CliOptions.Usage + "\r\n" + T("Cli_ImFenster") + "\r\n",
                F("Cli_Titel", AppInfo.CliName), MessageBoxButtons.OK, MessageBoxIcon.Information);
            mnuWebsite.Click += (s, e) => OpenUrl(AppInfo.ProjectPage);
            mnuReadme.Click += (s, e) => OpenUrl(AppInfo.ReadmeUrl);
            mnuAbout.Click += (s, e) => ShowAbout();

            btnStart.Click += (s, e) => StartOrCancel();
            btnLog.Click += (s, e) => ShowLog();

            FormClosing += (s, e) =>
            {
                if (Running)
                {
                    closeWhenDone = true;
                    cts.Cancel();
                    btnStart.Enabled = false;
                    e.Cancel = true;
                    return;
                }
                if (!auto && !ConfirmDiscard()) e.Cancel = true;
            };
        }

        /// <summary>Löschart, Threads oder Wiederholungen geändert: zur Vorgabe gehörig, sonst als Voreinstellung merken.</summary>
        private void SettingChanged()
        {
            if (loading) return;
            if (jobPath != null) MarkDirty();
            else if (!fromExplorer)
            {
                Settings.SaveMode(rbPermanent.Checked ? DeleteMode.Endgueltig : DeleteMode.Papierkorb);
                Settings.SaveParallel(ParallelValues[Math.Max(0, cmbParallel.SelectedIndex)]);
                Settings.SaveRetries((int)numRetries.Value);
            }
            UpdateUi();
        }

        // ------------------------------------------------------------------ Vorgaben (*.fdel)

        private void MarkDirty()
        {
            if (loading || fromExplorer) return;
            dirty = true;
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            string name = jobPath != null ? Path.GetFileName(jobPath) : null;
            Text = name == null ? AppInfo.Name : $"{name}{(dirty ? " *" : "")} – {AppInfo.Name}";
            header.Subtitle = name == null ? AppInfo.Description : F(dirty ? "Titel_VorgabeGeaendert" : "Titel_Vorgabe", name);
            mnuTask.Enabled = jobPath != null;
        }

        private DeleteJob CurrentJob()
        {
            var job = new DeleteJob
            {
                Mode = rbPermanent.Checked ? DeleteMode.Endgueltig : DeleteMode.Papierkorb,
                Parallel = ParallelValues[Math.Max(0, cmbParallel.SelectedIndex)],
                CloseAfter = chkClose.Checked,
                Retries = (int)numRetries.Value
            };
            job.Paths.AddRange(Entries.Select(x => x.Path));
            return job;
        }

        /// <summary>Lädt eine Vorgabe ins Fenster; <paramref name="remember"/> merkt sie für den nächsten Start.</summary>
        private bool LoadJob(string file, bool remember)
        {
            DeleteJob job;
            try { job = DeleteJob.Load(file); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (!auto)
                    MessageBox.Show(this, F("Vorgabe_NichtOeffnen", file, ex.Message), AppInfo.Name,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            loading = true;
            list.Items.Clear();
            AddEntries(job.Paths, fromJob: true);
            (job.Mode == DeleteMode.Endgueltig ? rbPermanent : rbRecycle).Checked = true;
            cmbParallel.SelectedIndex = Math.Max(0, Array.IndexOf(ParallelValues, job.Parallel));
            numRetries.Value = job.Retries;
            chkClose.Checked = job.CloseAfter;
            loading = false;
            jobPath = Path.GetFullPath(file);
            dirty = false;
            if (remember) Settings.SaveLastJob(jobPath);
            UpdateTitle();
            UpdateUi();
            string opened = Path.GetFileName(jobPath);
            SetStatus(lblStatus, () => F("Status_VorgabeGeoeffnet", opened), announce: true);
            return true;
        }

        private void NewJob()
        {
            if (Running || !ConfirmDiscard()) return;
            loading = true;
            list.Items.Clear();
            (Settings.LoadMode() == DeleteMode.Endgueltig ? rbPermanent : rbRecycle).Checked = true;
            cmbParallel.SelectedIndex = Math.Max(0, Array.IndexOf(ParallelValues, Settings.LoadParallel()));
            numRetries.Value = Settings.LoadRetries();
            chkClose.Checked = false;
            loading = false;
            jobPath = null;
            dirty = false;
            Settings.SaveLastJob(null);
            UpdateTitle();
            UpdateUi();
            SetStatus(lblStatus, () => T("Status_Bereit"), announce: false);
        }

        private void OpenJob()
        {
            if (Running || !ConfirmDiscard()) return;
            using (var dlg = new OpenFileDialog { Title = T("Dialog_VorgabeOeffnen"), Filter = DeleteJob.FileFilter })
            {
                dlg.InitialDirectory = jobPath != null ? Path.GetDirectoryName(jobPath) : AppInfo.DataFolder;
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadJob(dlg.FileName, remember: !fromExplorer);
            }
        }

        /// <summary>Speichert unter <paramref name="file"/> bzw. fragt nach dem Namen (null).</summary>
        private bool SaveJob(string file)
        {
            if (Running) return false;
            if (list.Items.Count == 0)
            {
                MessageBox.Show(this, T("Liste_LeerSpeichern"), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (file == null)
            {
                Directory.CreateDirectory(AppInfo.DataFolder);
                using (var dlg = new SaveFileDialog { Title = T("Dialog_VorgabeSpeichern"), Filter = DeleteJob.FileFilter, DefaultExt = "fdel", AddExtension = true })
                {
                    dlg.InitialDirectory = jobPath != null ? Path.GetDirectoryName(jobPath) : AppInfo.DataFolder;
                    dlg.FileName = jobPath != null ? Path.GetFileName(jobPath) : T("Datei_Vorschlag");
                    if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                    file = dlg.FileName;
                }
            }
            try
            {
                CurrentJob().Save(file);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, F("Vorgabe_NichtSpeichern", ex.Message), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            jobPath = Path.GetFullPath(file);
            dirty = false;
            if (!fromExplorer) Settings.SaveLastJob(jobPath);
            UpdateTitle();
            string saved = Path.GetFileName(jobPath);
            SetStatus(lblStatus, () => F("Status_VorgabeGespeichert", saved), announce: true);
            return true;
        }

        /// <summary>Fragt bei ungespeicherten Änderungen der Vorgabe nach. false = abbrechen.</summary>
        private bool ConfirmDiscard()
        {
            if (!dirty || jobPath == null) return true;
            DialogResult r = MessageBox.Show(this, F("Frage_Aenderungen", Path.GetFileName(jobPath)),
                AppInfo.Name, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return SaveJob(jobPath);
            dirty = false;
            return true;
        }

        private void CopyTaskCommand()
        {
            if (jobPath == null) return;
            if (dirty && !SaveJob(jobPath)) return;
            string cli = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath) ?? "", AppInfo.CliName + ".exe");
            string cmd = $"\"{cli}\" \"{jobPath}\" /yes /silent";
            Clipboard.SetText(cmd);
            MessageBox.Show(this, F("Aufgabe_Text", cmd), F("Aufgabe_Titel", AppInfo.Name),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ------------------------------------------------------------------ Liste

        private void ChooseFiles()
        {
            if (Running) return;
            using (var dlg = new OpenFileDialog { Title = T("Dialog_Dateien"), Multiselect = true, DereferenceLinks = false })
                if (dlg.ShowDialog(this) == DialogResult.OK) AddPaths(dlg.FileNames);
        }

        private void ChooseFolders()
        {
            if (Running) return;
            try
            {
                List<string> folders = FolderPicker.Show(Handle, T("Dialog_Ordner"));
                if (folders.Count > 0) AddPaths(folders.ToArray());
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException)
            {
                using (var dlg = new FolderBrowserDialog { Description = T("Dialog_Ordner"), ShowNewFolderButton = false })
                    if (dlg.ShowDialog(this) == DialogResult.OK) AddPaths(new[] { dlg.SelectedPath });
            }
        }

        /// <summary>Vom Explorer nachgereichte Elemente (weitere Auswahl, während das Fenster offen ist).</summary>
        public void AddFromExplorer(string[] paths)
        {
            if (Running) return;
            AddPaths(paths);
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void AddPaths(string[] paths) => AddEntries(paths, fromJob: false);

        /// <summary>
        /// Fügt Einträge hinzu. Von Hand nur Vorhandenes; aus einer Vorgabe auch Muster (*.tmp) und Pfade,
        /// die gerade nicht existieren – sie werden beim Löschen aufgelöst bzw. übersprungen.
        /// </summary>
        private void AddEntries(IEnumerable<string> paths, bool fromJob)
        {
            var missing = new List<string>();
            var blocked = new List<string>();
            var existing = new HashSet<string>(Entries.Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
            int added = 0;
            list.BeginUpdate();
            foreach (string raw in paths)
            {
                string path;
                bool pattern = Path.GetFileName(raw.Trim().Trim('"')).IndexOfAny(new[] { '*', '?' }) >= 0;
                try { path = pattern ? raw.Trim().Trim('"') : PathRules.Normalize(raw); }
                catch { missing.Add(raw); continue; }
                if (existing.Contains(path)) continue;
                bool exists = !pattern && PathRules.Exists(path);
                if (!pattern && !exists && !fromJob) { missing.Add(path); continue; }
                string reason = pattern ? null : PathRules.ProtectedReason(path);
                if (reason != null) { blocked.Add($"{path}\n    {reason}"); continue; }
                DriveKind kind;
                try { kind = PathRules.KindOf(pattern ? Path.GetDirectoryName(path) ?? path : path); }
                catch { kind = DriveKind.Sonstiges; }
                var entry = new Entry(path, kind == DriveKind.Lokal)
                {
                    Art = pattern ? WithDrive("Art_Muster", kind) : exists ? KindText(path, kind) : WithDrive("Art_NichtVorhanden", kind)
                };
                var item = new ListViewItem(path) { Tag = entry, ToolTipText = path };
                item.SubItems.Add(entry.Art());
                item.SubItems.Add("");
                list.Items.Add(item);
                existing.Add(path);
                added++;
            }
            list.EndUpdate();
            if (added > 0 && jobPath != null) MarkDirty();
            UpdateUi();

            if (blocked.Count > 0)
                MessageBox.Show(this, T("Meldung_Geschuetzt") + "\n\n" + string.Join("\n", blocked.Take(10)),
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (missing.Count == 1)
                SetStatus(lblStatus, () => F("Status_NichtGefunden", missing[0]), announce: true);
            else if (missing.Count > 1)
                SetStatus(lblStatus, () => F("Status_MehrereNichtGefunden", missing.Count), announce: true);
        }

        private static Func<string> KindText(string path, DriveKind kind)
        {
            uint attr = 0;
            try { attr = (uint)new FileInfo(PathRules.LongPath(path)).Attributes; }
            catch { /* Art bleibt allgemein */ }
            bool dir = (attr & 0x10) != 0, link = (attr & 0x400) != 0;
            return WithDrive(link ? (dir ? "Art_VerknuepfterOrdner" : "Art_Verknuepfung") : dir ? "Art_Ordner" : "Art_Datei", kind);
        }

        private static Func<string> WithDrive(string key, DriveKind kind)
        {
            switch (kind)
            {
                case DriveKind.Netz: return () => F("Laufwerk_Netz", T(key));
                case DriveKind.Wechseldatentraeger: return () => F("Laufwerk_Wechsel", T(key));
                default: return () => T(key);
            }
        }

        private void RemoveSelected()
        {
            if (Running || list.SelectedItems.Count == 0) return;
            // gesammelt entfernen: erst danach neu zeichnen (sonst zeichnet die Liste je Eintrag zwischendurch)
            list.BeginUpdate();
            try
            {
                foreach (ListViewItem i in list.SelectedItems.Cast<ListViewItem>().ToList()) list.Items.Remove(i);
            }
            finally { list.EndUpdate(); }
            MarkDirty();
            UpdateUi();
        }

        private static void SetResult(ListViewItem item, Func<string> text, StatusKind kind)
        {
            var entry = (Entry)item.Tag;
            entry.Kind = kind;
            entry.Result = text;
            item.SubItems[2].Text = text();
        }

        private IEnumerable<Entry> Entries => list.Items.Cast<ListViewItem>().Select(i => (Entry)i.Tag);

        private void UpdateUi()
        {
            if (lblModeHint == null || list == null) return;
            bool empty = list.Items.Count == 0;
            list.Visible = !empty;
            dropZone.Visible = empty;
            lblCount.Text = empty ? "" : list.Items.Count == 1 ? T("Ein_Eintrag") : F("Anzahl_Eintraege", list.Items.Count);
            btnRemove.Enabled = !Running && list.SelectedItems.Count > 0;
            btnStart.Enabled = Running || !empty;
            btnLog.Enabled = lastLog != null || DeleteLog.Latest() != null;
            mnuClear.Enabled = !Running && !empty;
            mnuSave.Enabled = mnuSaveAs.Enabled = !Running && !empty;

            int noBin = Entries.Count(e => !e.CanRecycle);
            lblModeHint.Text = noBin == 0
                ? T(rbRecycle.Checked ? "Hinweis_Wiederherstellbar"
                    : mnuConfirm.Checked ? "Hinweis_Unwiderruflich" : "Hinweis_OhneRueckfrage")
                : !rbRecycle.Checked ? T("Hinweis_KeinPapierkorb")
                : noBin == 1 ? T("Hinweis_EinNurEndgueltig") : F("Hinweis_NurEndgueltig", noBin);
            lblModeHint.ForeColor = noBin > 0 && rbRecycle.Checked ? Palette.StatusColor(StatusKind.Canceled) : Palette.SubtleText;
        }

        protected override void OnApplyTheme(Palette p) => UpdateUi();   // Hinweisfarbe hängt vom Inhalt ab

        private void SetEditable(bool on)
        {
            foreach (Control c in new Control[] { btnAddFiles, btnAddFolders, rbRecycle, rbPermanent, cmbParallel, numRetries, chkClose })
                c.Enabled = on;
            mnuNew.Enabled = mnuOpen.Enabled = mnuAddFiles.Enabled = mnuAddFolders.Enabled = mnuExtras.Enabled = on;
            mnuLanguage.Enabled = on;   // während eines Laufs bleibt die Sprache
            UpdateUi();
        }

        // ------------------------------------------------------------------ Löschen

        private async void StartOrCancel()
        {
            if (Running)
            {
                cts.Cancel();
                btnStart.Enabled = false;
                SetStatus(lblStatus, () => T("Status_Abbruch"), announce: true);
                return;
            }

            List<ListViewItem> items = list.Items.Cast<ListViewItem>().ToList();
            if (items.Count == 0) { if (auto) Close(); return; }

            DeleteMode mode = rbPermanent.Checked ? DeleteMode.Endgueltig : DeleteMode.Papierkorb;
            // Sicherheitsabfrage (nicht bei automatischen Läufen – die Vorgabe wurde bewusst gespeichert).
            // Abschaltbar unter Extras – aber nur für bewusst gewähltes „Endgültig“: Wer den Papierkorb
            // gewählt hat, wird immer gefragt, bevor Netzpfade/Wechseldatenträger endgültig gelöscht werden.
            List<ListViewItem> permanent = mode == DeleteMode.Endgueltig ? items : items.Where(i => !((Entry)i.Tag).CanRecycle).ToList();
            bool permanentWithoutBin = false;
            if (!auto && permanent.Count > 0)
            {
                bool recycleWanted = mode == DeleteMode.Papierkorb;
                if ((recycleWanted || mnuConfirm.Checked) && !ConfirmPermanent(permanent, recycleWanted)) return;
                permanentWithoutBin = true;
            }
            // geänderte, bereits gespeicherte Vorgabe vor dem Lauf sichern (wie bei HS-Backup)
            if (dirty && jobPath != null && !SaveJob(jobPath)) return;

            foreach (ListViewItem i in items) SetResult(i, () => T("Status_Wartet"), StatusKind.Ready);
            cts = new CancellationTokenSource();
            btnStart.Text = T("Knopf_Abbrechen");
            SetEditable(false);
            progress.Value = 0;
            SetStatus(lblDetail, () => "", announce: false);
            SetStatus(lblStatus, () => T("Status_Laeuft"), announce: true);

            var options = new RunOptions
            {
                Mode = mode,
                Parallel = ParallelValues[Math.Max(0, cmbParallel.SelectedIndex)],
                Owner = Handle,
                PermanentWithoutBin = permanentWithoutBin,
                Retries = (int)numRetries.Value,
                DeleteReadOnly = mnuReadOnly.Checked
            };
            string[] entries = items.Select(i => ((Entry)i.Tag).Path).ToArray();
            CancellationToken token = cts.Token;
            var p = new Progress<RunProgress>(ShowProgress);
            foreach (ListViewItem i in items) SetResult(i, () => T("Status_WirdGeloescht"), StatusKind.Busy);

            RunResult result;
            try
            {
                result = await Task.Run(() => JobRunner.Run(entries, options, p, token));
            }
            catch (Exception ex)
            {
                result = new RunResult { Mode = mode, Start = DateTime.Now, End = DateTime.Now };
                result.Errors.Add(new DeleteError("", ex.Message));
                result.ErrorCount = 1;
            }
            finally
            {
                cts.Dispose();
                cts = null;
                btnStart.Text = T("Knopf_Loeschen");
                btnStart.Enabled = true;
                lblDetail.Text = "";
                SetEditable(true);
            }

            for (int k = 0; k < items.Count && k < result.Entries.Count; k++)
            {
                EntryResult er = result.Entries[k];
                SetResult(items[k], () => er.Text ?? "", KindOf(er.Status));
                ((Entry)items[k].Tag).Done = er.Status == EntryStatus.Erledigt;
            }
            if (!result.Canceled) progress.Value = 1000;

            string origin = T(auto ? "Aufruf_Automatisch" : fromExplorer ? "Aufruf_Explorer" : "Aufruf_Fenster");
            lastLog = DeleteLog.Write(result, origin, jobPath);
            ExitCode = result.ExitCode;
            SetStatus(lblStatus, result.Summary, announce: true);
            if (result.Errors.Count > 0)
                SetStatus(lblDetail, () => result.ErrorCount > 1
                    ? F("Fehler_Weitere", result.Errors[0], Format.N(result.ErrorCount - 1))
                    : F("Fehler_Zeile", result.Errors[0]), announce: false);
            else if (lastLog == null)
                SetStatus(lblDetail, () => T("Status_ProtokollFehlt"), announce: false);
            UpdateUi();

            if (closeWhenDone || auto || (chkClose.Checked && result.ExitCode == 0)) { dirty = false; Close(); }
        }

        private void ShowProgress(RunProgress x)
        {
            if (!Running) return;
            string pass = x.Pass > 1 ? F("Durchlauf", x.Pass) : "";
            if (x.Recycling)
            {
                progress.Value = x.ItemsTotal == 0 ? 0 : x.ItemsDone * 1000 / x.ItemsTotal;
                lblStatus.Text = pass + F("Fortschritt_Papierkorb", x.ItemsDone, x.ItemsTotal);
                lblDetail.Text = x.Current;
                return;
            }
            progress.Value = (int)Math.Min(1000, x.Done * 1000 / Math.Max(x.Found, 1));
            lblStatus.Text = pass + F("Fortschritt_Geloescht", Format.N(x.Files), Format.N(x.Folders), Format.Bytes(x.Bytes)) +
                             (x.Errors > 0 ? F("Fortschritt_Fehler", Format.N(x.Errors)) : "");
            string rate = Format.Rate(x.Done, x.Elapsed);
            lblDetail.Text = (rate.Length > 0 ? rate + " · " : "") + x.Current;
        }

        private static StatusKind KindOf(EntryStatus s)
        {
            switch (s)
            {
                case EntryStatus.Erledigt: return StatusKind.Ok;
                case EntryStatus.Uebersprungen: return StatusKind.Skipped;
                case EntryStatus.Abgebrochen: return StatusKind.Canceled;
                case EntryStatus.Teilweise: return StatusKind.Canceled;
                default: return StatusKind.Error;
            }
        }

        /// <summary>Sicherheitsabfrage vor dem endgültigen Löschen (Standard: Nein).</summary>
        private bool ConfirmPermanent(List<ListViewItem> items, bool recycleWanted)
        {
            var sb = new StringBuilder();
            if (recycleWanted)
                sb.Append(items.Count == 1 ? T("Frage_EinOhnePapierkorb") : F("Frage_MehrereOhnePapierkorb", items.Count)).Append("\n\n");
            sb.Append(items.Count == 1 ? T("Frage_EinEndgueltig") : F("Frage_MehrereEndgueltig", items.Count)).Append("\n\n");
            foreach (ListViewItem i in items.Take(8)) sb.Append("    ").Append(((Entry)i.Tag).Path).Append('\n');
            if (items.Count > 8) sb.Append("    ").Append(F("Frage_Weitere", items.Count - 8)).Append('\n');
            sb.Append('\n').Append(T("Frage_Unwiderruflich"));
            if (!recycleWanted) sb.Append("\n\n").Append(T("Frage_Abschaltbar"));
            return MessageBox.Show(this, sb.ToString(), F("Frage_Titel", AppInfo.Name), MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void ShowLog()
        {
            string file = lastLog ?? DeleteLog.Latest();
            if (file == null || !File.Exists(file))
            {
                SetStatus(lblStatus, () => T("Status_KeinProtokoll"), announce: true);
                return;
            }
            try { Process.Start(file); }   // öffnet mit dem Standardprogramm für .txt (meist Editor)
            catch (Exception ex)
            {
                MessageBox.Show(this, F("Protokoll_NichtOeffnen", ex.Message, file), AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ------------------------------------------------------------------ Extras und Hilfe

        private void ToggleExplorer()
        {
            try
            {
                if (ExplorerIntegration.IsInstalled())
                {
                    ExplorerIntegration.Uninstall();
                    SetStatus(lblStatus, () => T("Status_KontextEntfernt"), announce: true);
                }
                else
                {
                    ExplorerIntegration.Install(Application.ExecutablePath);
                    SetStatus(lblStatus, () => F("Status_KontextEingetragen", ExplorerIntegration.MenuText), announce: true);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, F("Kontext_Fehler", ex.Message), AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowAbout()
        {
            string text = F("Ueber_Text", AppInfo.Name, AppInfo.Version, AppInfo.Description, AppInfo.Copyright,
                AppInfo.ProjectPage, AppInfo.ReadmeUrl);
            if (MessageBox.Show(this, text, F("Ueber_Titel", AppInfo.Name), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                OpenUrl(AppInfo.ProjectPage);
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch (Exception ex)
            {
                MessageBox.Show(this, F("Fehler_Browser", ex.Message, url),
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
