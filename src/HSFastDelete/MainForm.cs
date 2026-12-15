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

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Hauptfenster: Menüzeile · Kopfbereich · Karte „Zu löschende Elemente“ (Werkzeugleiste + Liste bzw.
    /// Ablagefläche) · Karte „Einstellungen“ (Löschart, Threads, Schließen) · Aktionsleiste.
    /// Der Inhalt lässt sich als Vorgabe (*.fdel) speichern und wieder öffnen.
    /// </summary>
    internal sealed class MainForm : ThemedForm
    {
        // „&“ markiert das Tastenkürzel (Alt + Buchstabe); jedes Kürzel nur einmal vergeben.
        // Vergeben: D A X H (Menü) · T O E (Elemente) · P N G W S (Einstellungen) · Z L C (Aktionsleiste)
        private const string StartText = "&Löschen";
        private const string CancelText = "Abbre&chen";

        /// <summary>Ein Listeneintrag (Pfad oder Muster wie D:\Temp\*.tmp) mit dem Ergebnis des letzten Laufs.</summary>
        private sealed class Entry
        {
            public Entry(string path, bool canRecycle) { Path = path; CanRecycle = canRecycle; }
            public string Path { get; }
            public bool CanRecycle { get; }
            public bool Done { get; set; }
            public StatusKind Kind { get; set; } = StatusKind.Ready;
        }

        // Menü
        private readonly MenuStrip menu = new MenuStrip();
        private readonly ToolStripMenuItem mnuFile = new ToolStripMenuItem("&Datei");
        private readonly ToolStripMenuItem mnuNew = new ToolStripMenuItem("&Neu") { ShortcutKeys = Keys.Control | Keys.N };
        private readonly ToolStripMenuItem mnuOpen = new ToolStripMenuItem("Vorgabe &öffnen …") { ShortcutKeys = Keys.Control | Keys.O };
        private readonly ToolStripMenuItem mnuSave = new ToolStripMenuItem("Vorgabe &speichern") { ShortcutKeys = Keys.Control | Keys.S };
        private readonly ToolStripMenuItem mnuSaveAs = new ToolStripMenuItem("Vorgabe speichern &unter …") { ShortcutKeys = Keys.Control | Keys.Shift | Keys.S };
        private readonly ToolStripMenuItem mnuAddFiles = new ToolStripMenuItem("Dateien &hinzufügen …");
        private readonly ToolStripMenuItem mnuAddFolders = new ToolStripMenuItem("&Ordner hinzufügen …");
        private readonly ToolStripMenuItem mnuClear = new ToolStripMenuItem("Liste &leeren");
        private readonly ToolStripMenuItem mnuLogFolder = new ToolStripMenuItem("&Protokollordner öffnen");
        private readonly ToolStripMenuItem mnuExit = new ToolStripMenuItem("&Beenden");
        private readonly ToolStripMenuItem mnuExtras = new ToolStripMenuItem("E&xtras");
        private readonly ToolStripMenuItem mnuConfirm = new ToolStripMenuItem("Vor dem endgültigen Löschen &nachfragen") { CheckOnClick = true };
        private readonly ToolStripMenuItem mnuReadOnly = new ToolStripMenuItem("&Schreibgeschützte Dateien löschen (Schreibschutz aufheben)") { CheckOnClick = true };
        private readonly ToolStripMenuItem mnuExplorer = new ToolStripMenuItem("Im &Explorer-Kontextmenü eintragen");
        private readonly ToolStripMenuItem mnuTask = new ToolStripMenuItem("Aufruf für die &Aufgabenplanung kopieren");
        private readonly ToolStripMenuItem mnuHelp = new ToolStripMenuItem("&Hilfe");
        private readonly ToolStripMenuItem mnuCli = new ToolStripMenuItem("Befehls&zeile und Automatisierung …");
        private readonly ToolStripMenuItem mnuWebsite = new ToolStripMenuItem("&Programmseite auf hubesoft.de");
        private readonly ToolStripMenuItem mnuReadme = new ToolStripMenuItem("Programmbeschreibung auf &GitHub (README)");
        private readonly ToolStripMenuItem mnuAbout = new ToolStripMenuItem("Ü&ber " + AppInfo.Name + " …");

        // Kopf und Karten
        private readonly HeaderBanner header = new HeaderBanner();
        private readonly CardPanel listCard = new CardPanel();
        private readonly Label lblCount = new HintLabel();
        private readonly Button btnAddFiles = new Button { Text = "Da&teien hinzufügen …" };
        private readonly Button btnAddFolders = new Button { Text = "&Ordner hinzufügen …" };
        private readonly Button btnRemove = new Button { Text = "Markierte &entfernen" };
        private readonly ThemedListView list = new ThemedListView();
        private readonly DropZone dropZone = new DropZone();

        // Karte „Einstellungen“ – Bezeichnung (mit Tastenkürzel) immer direkt vor ihrem Feld
        private readonly Label lblMode = new Label { Text = "Löschart:" };
        private readonly RadioButton rbRecycle = new RadioButton { Text = "In den &Papierkorb", AutoSize = true };
        private readonly RadioButton rbPermanent = new RadioButton { Text = "E&ndgültig löschen", AutoSize = true };
        private readonly HintLabel lblModeHint = new HintLabel { AutoSize = true };
        private readonly Label lblParallel = new Label { Text = "&Gleichzeitig:" };
        private readonly ComboBox cmbParallel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly HintLabel lblParallelHint = new HintLabel { Text = "Threads beim endgültigen Löschen; automatisch passt sich dem Laufwerk an" };
        private readonly Label lblRetries = new Label { Text = "&Wiederholen:" };
        private readonly NumericUpDown numRetries = new NumericUpDown { Minimum = 0, Maximum = JobRunner.MaxRetries };
        private readonly HintLabel lblRetriesHint = new HintLabel { Text = "weitere Durchläufe nach Fehlern, bis keine mehr auftreten (0 = keine, höchstens 100)" };
        private readonly Label lblAfter = new Label { Text = "Danach:" };
        private readonly CheckBox chkClose = new CheckBox { Text = "Fenster nach fehlerfreiem Löschen &schließen", AutoSize = true };

        // Aktionsleiste
        private readonly Label lblStatus = new Label { AutoSize = false, AutoEllipsis = true, UseMnemonic = false };
        private readonly HintLabel lblDetail = new HintLabel { AutoSize = false, AutoEllipsis = true };
        private readonly SlimProgressBar progress = new SlimProgressBar();
        private readonly Button btnLog = new Button { Text = "Protokoll an&zeigen" };
        private readonly Button btnStart = new Button { Text = StartText };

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
            WireEvents();
            (Settings.LoadMode() == DeleteMode.Endgueltig ? rbPermanent : rbRecycle).Checked = true;
            cmbParallel.SelectedIndex = Math.Max(0, Array.IndexOf(ParallelValues, Settings.LoadParallel()));
            numRetries.Value = Settings.LoadRetries();
            chkClose.Checked = fromExplorer;
            loading = false;
            UpdateUi();
            UpdateTitle();
            SetStatus(lblStatus, "Bereit.", announce: false);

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
            menu.Items.AddRange(new ToolStripItem[] { mnuFile, CreateThemeMenu(), mnuExtras, mnuHelp });
            menu.Font = Font;
            menu.Padding = new Padding(S(8), S(2), 0, S(2));
            menu.AccessibleName = "Menüzeile";
            MainMenuStrip = menu;

            header.Dock = DockStyle.Top;
            header.Height = S(76);
            header.Padding = new Padding(S(20), 0, S(20), 0);
            header.Gap = S(14);
            header.Title = AppInfo.Name;
            header.Subtitle = AppInfo.Description;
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
            toolbar.Controls.Add(NewCardTitle("Zu löschende Elemente"), 0, 0);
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
            list.Columns.Add("Pfad", S(480));
            list.Columns.Add("Art", S(170));
            list.Columns.Add("Ergebnis", S(200));
            list.PathColumn = 0;
            list.SubtleColumns = new[] { 1 };
            list.StatusColumn = 2;
            list.StatusOf = item => ((Entry)item.Tag).Kind;
            list.AccessibleName = "Zu löschende Elemente";
            list.AccessibleDescription = "Dateien und Ordner, die gelöscht werden sollen, mit dem Ergebnis. Entf entfernt markierte Einträge aus der Liste.";

            dropZone.Dock = DockStyle.Fill;
            dropZone.AllowDrop = true;
            dropZone.Radius = S(8);
            dropZone.MainText = "Dateien und Ordner hierher ziehen";
            dropZone.SubText = "oder hier klicken, um Ordner auszuwählen";
            dropZone.MainFont = FontOf(3f);
            dropZone.AccessibleName = "Ordner hinzufügen – oder Dateien und Ordner hierher ziehen";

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

            cmbParallel.Items.AddRange(ParallelValues.Select(v => v == 0 ? "automatisch" : v.ToString()).Cast<object>().ToArray());
            cmbParallel.Width = S(150);
            cmbParallel.AccessibleName = "Gleichzeitig";
            cmbParallel.AccessibleDescription = lblParallelHint.Text;
            numRetries.Width = S(80);
            numRetries.AccessibleName = "Wiederholen";
            numRetries.AccessibleDescription = lblRetriesHint.Text;
            rbPermanent.AccessibleDescription = "Ohne Papierkorb – lässt sich nicht rückgängig machen. Auf Netzlaufwerken die einzige Möglichkeit.";
            chkClose.AccessibleDescription = "Schließt das Fenster, wenn alles ohne Fehler gelöscht wurde";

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
            lblDetail.AccessibleName = "Aktueller Ordner";
            progress.Height = S(8);
            progress.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            progress.Margin = new Padding(S(2), 0, S(24), 0);
            progress.Maximum = 1000;
            progress.AccessibleName = "Fortschritt";

            PrepareButton(btnLog);
            btnLog.Anchor = AnchorStyles.Right;
            btnLog.Margin = new Padding(0, 0, S(10), 0);
            btnLog.AccessibleDescription = "Öffnet das Protokoll des letzten Löschvorgangs";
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
                SetStatus(lblStatus, mnuConfirm.Checked
                    ? "Vor dem endgültigen Löschen wird wieder nachgefragt."
                    : "Endgültiges Löschen startet ab jetzt ohne Rückfrage.", announce: true);
            };
            mnuReadOnly.Checked = Settings.LoadDeleteReadOnly();
            mnuReadOnly.CheckedChanged += (s, e) =>
            {
                Settings.SaveDeleteReadOnly(mnuReadOnly.Checked);
                SetStatus(lblStatus, mnuReadOnly.Checked
                    ? "Schreibgeschützte Dateien werden beim endgültigen Löschen mitgelöscht (Schreibschutz wird aufgehoben)."
                    : "Schreibgeschützte Dateien bleiben beim endgültigen Löschen stehen und stehen im Protokoll.", announce: true);
            };
            mnuExplorer.Click += (s, e) => ToggleExplorer();
            mnuTask.Click += (s, e) => CopyTaskCommand();
            mnuCli.Click += (s, e) => MessageBox.Show(this, CliOptions.Usage + "\r\nIm Fenster ausführen und danach schließen:\r\n" +
                "  HS-FastDelete.exe <Vorgabe.fdel> /auto\r\n", $"{AppInfo.CliName}.exe – Befehlszeile und Automatisierung",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            header.Subtitle = name == null ? AppInfo.Description : $"Vorgabe: {name}{(dirty ? " (geändert)" : "")}";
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
                    MessageBox.Show(this, $"Die Vorgabe kann nicht geöffnet werden:\n{file}\n\n{ex.Message}", AppInfo.Name,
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
            SetStatus(lblStatus, $"Vorgabe „{Path.GetFileName(jobPath)}“ geöffnet.", announce: true);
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
            SetStatus(lblStatus, "Bereit.", announce: false);
        }

        private void OpenJob()
        {
            if (Running || !ConfirmDiscard()) return;
            using (var dlg = new OpenFileDialog { Title = "Vorgabe öffnen", Filter = DeleteJob.FileFilter })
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
                MessageBox.Show(this, "Die Liste ist leer – es gibt nichts zu speichern.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (file == null)
            {
                Directory.CreateDirectory(AppInfo.DataFolder);
                using (var dlg = new SaveFileDialog { Title = "Vorgabe speichern", Filter = DeleteJob.FileFilter, DefaultExt = "fdel", AddExtension = true })
                {
                    dlg.InitialDirectory = jobPath != null ? Path.GetDirectoryName(jobPath) : AppInfo.DataFolder;
                    dlg.FileName = jobPath != null ? Path.GetFileName(jobPath) : "Aufräumen.fdel";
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
                MessageBox.Show(this, $"Die Vorgabe kann nicht gespeichert werden:\n{ex.Message}", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            jobPath = Path.GetFullPath(file);
            dirty = false;
            if (!fromExplorer) Settings.SaveLastJob(jobPath);
            UpdateTitle();
            SetStatus(lblStatus, $"Vorgabe „{Path.GetFileName(jobPath)}“ gespeichert.", announce: true);
            return true;
        }

        /// <summary>Fragt bei ungespeicherten Änderungen der Vorgabe nach. false = abbrechen.</summary>
        private bool ConfirmDiscard()
        {
            if (!dirty || jobPath == null) return true;
            DialogResult r = MessageBox.Show(this, $"Die Vorgabe „{Path.GetFileName(jobPath)}“ wurde geändert. Änderungen speichern?",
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
            MessageBox.Show(this,
                "Der Aufruf steht in der Zwischenablage:\n\n" + cmd + "\n\n" +
                "In der Windows-Aufgabenplanung („Einfache Aufgabe erstellen“ › Aktion „Programm starten“) " +
                "den Teil in den ersten Anführungszeichen als Programm und den Rest als Argumente eintragen.\n\n" +
                "Mit Fenster statt ohne: HS-FastDelete.exe \"<Vorgabe>\" /auto",
                AppInfo.Name + " – Aufgabenplanung", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ------------------------------------------------------------------ Liste

        private void ChooseFiles()
        {
            if (Running) return;
            using (var dlg = new OpenFileDialog { Title = "Dateien zum Löschen auswählen", Multiselect = true, DereferenceLinks = false })
                if (dlg.ShowDialog(this) == DialogResult.OK) AddPaths(dlg.FileNames);
        }

        private void ChooseFolders()
        {
            if (Running) return;
            try
            {
                List<string> folders = FolderPicker.Show(Handle, "Ordner zum Löschen auswählen (samt Inhalt)");
                if (folders.Count > 0) AddPaths(folders.ToArray());
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException)
            {
                using (var dlg = new FolderBrowserDialog { Description = "Ordner zum Löschen auswählen (samt Inhalt)", ShowNewFolderButton = false })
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
                var item = new ListViewItem(path) { Tag = new Entry(path, kind == DriveKind.Lokal), ToolTipText = path };
                item.SubItems.Add(pattern ? WithDrive("Muster", kind) : exists ? KindText(path, kind) : WithDrive("nicht vorhanden", kind));
                item.SubItems.Add("");
                list.Items.Add(item);
                existing.Add(path);
                added++;
            }
            list.EndUpdate();
            if (added > 0 && jobPath != null) MarkDirty();
            UpdateUi();

            if (blocked.Count > 0)
                MessageBox.Show(this, "Diese Elemente werden zum Schutz nicht gelöscht:\n\n" + string.Join("\n", blocked.Take(10)),
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (missing.Count > 0)
                SetStatus(lblStatus, missing.Count == 1 ? $"Nicht gefunden: {missing[0]}" : $"{missing.Count} Elemente wurden nicht gefunden.", announce: true);
        }

        private static string KindText(string path, DriveKind kind)
        {
            uint attr = 0;
            try { attr = (uint)new FileInfo(PathRules.LongPath(path)).Attributes; }
            catch { /* Art bleibt allgemein */ }
            bool dir = (attr & 0x10) != 0, link = (attr & 0x400) != 0;
            return WithDrive(link ? (dir ? "Verknüpfter Ordner" : "Verknüpfung") : dir ? "Ordner" : "Datei", kind);
        }

        private static string WithDrive(string what, DriveKind kind)
        {
            switch (kind)
            {
                case DriveKind.Netz: return what + " · Netzlaufwerk";
                case DriveKind.Wechseldatentraeger: return what + " · Wechseldatenträger";
                default: return what;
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

        private static void SetResult(ListViewItem item, string text, StatusKind kind)
        {
            ((Entry)item.Tag).Kind = kind;
            item.SubItems[2].Text = text;
        }

        private IEnumerable<Entry> Entries => list.Items.Cast<ListViewItem>().Select(i => (Entry)i.Tag);

        private void UpdateUi()
        {
            if (lblModeHint == null || list == null) return;
            bool empty = list.Items.Count == 0;
            list.Visible = !empty;
            dropZone.Visible = empty;
            lblCount.Text = empty ? "" : $"{list.Items.Count} {(list.Items.Count == 1 ? "Eintrag" : "Einträge")}";
            btnRemove.Enabled = !Running && list.SelectedItems.Count > 0;
            btnStart.Enabled = Running || !empty;
            btnLog.Enabled = lastLog != null || DeleteLog.Latest() != null;
            mnuClear.Enabled = !Running && !empty;
            mnuSave.Enabled = mnuSaveAs.Enabled = !Running && !empty;

            int noBin = Entries.Count(e => !e.CanRecycle);
            lblModeHint.Text = noBin == 0
                ? (rbRecycle.Checked ? "lässt sich im Papierkorb wiederherstellen"
                   : mnuConfirm.Checked ? "lässt sich nicht rückgängig machen"
                   : "lässt sich nicht rückgängig machen – ohne Rückfrage (Extras)")
                : rbRecycle.Checked ? $"{noBin} {(noBin == 1 ? "Element liegt" : "Elemente liegen")} auf einem Netzlaufwerk oder Wechseldatenträger: nur endgültig möglich"
                : "Netzlaufwerke und Wechseldatenträger haben keinen Papierkorb";
            lblModeHint.ForeColor = noBin > 0 && rbRecycle.Checked ? Palette.StatusColor(StatusKind.Canceled) : Palette.SubtleText;
        }

        protected override void OnApplyTheme(Palette p) => UpdateUi();   // Hinweisfarbe hängt vom Inhalt ab

        private void SetEditable(bool on)
        {
            foreach (Control c in new Control[] { btnAddFiles, btnAddFolders, rbRecycle, rbPermanent, cmbParallel, numRetries, chkClose })
                c.Enabled = on;
            mnuNew.Enabled = mnuOpen.Enabled = mnuAddFiles.Enabled = mnuAddFolders.Enabled = mnuExtras.Enabled = on;
            UpdateUi();
        }

        // ------------------------------------------------------------------ Löschen

        private async void StartOrCancel()
        {
            if (Running)
            {
                cts.Cancel();
                btnStart.Enabled = false;
                SetStatus(lblStatus, "Wird abgebrochen …", announce: true);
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

            foreach (ListViewItem i in items) SetResult(i, "wartet", StatusKind.Ready);
            cts = new CancellationTokenSource();
            btnStart.Text = CancelText;
            SetEditable(false);
            progress.Value = 0;
            SetStatus(lblStatus, "Löschen läuft …", announce: true);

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
            foreach (ListViewItem i in items) SetResult(i, "wird gelöscht …", StatusKind.Busy);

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
                btnStart.Text = StartText;
                btnStart.Enabled = true;
                lblDetail.Text = "";
                SetEditable(true);
            }

            for (int k = 0; k < items.Count && k < result.Entries.Count; k++)
            {
                EntryResult er = result.Entries[k];
                SetResult(items[k], er.Text ?? "", KindOf(er.Status));
                ((Entry)items[k].Tag).Done = er.Status == EntryStatus.Erledigt;
            }
            if (!result.Canceled) progress.Value = 1000;

            string origin = auto ? "automatisch (Vorgabe)" : fromExplorer ? "Explorer-Kontextmenü" : "Fenster";
            lastLog = DeleteLog.Write(result, origin, jobPath);
            ExitCode = result.ExitCode;
            SetStatus(lblStatus, result.Summary(), announce: true);
            if (result.Errors.Count > 0)
                lblDetail.Text = "Fehler: " + result.Errors[0] + (result.ErrorCount > 1 ? $" (und {Format.N(result.ErrorCount - 1)} weitere – siehe Protokoll)" : "");
            else if (lastLog == null)
                lblDetail.Text = "Das Protokoll konnte nicht geschrieben werden.";
            UpdateUi();

            if (closeWhenDone || auto || (chkClose.Checked && result.ExitCode == 0)) { dirty = false; Close(); }
        }

        private void ShowProgress(RunProgress x)
        {
            if (!Running) return;
            string pass = x.Pass > 1 ? $"Durchlauf {x.Pass}: " : "";
            if (x.Recycling)
            {
                progress.Value = x.ItemsTotal == 0 ? 0 : x.ItemsDone * 1000 / x.ItemsTotal;
                lblStatus.Text = pass + $"Papierkorb: {x.ItemsDone} von {x.ItemsTotal} Elementen";
                lblDetail.Text = x.Current;
                return;
            }
            progress.Value = (int)Math.Min(1000, x.Done * 1000 / Math.Max(x.Found, 1));
            lblStatus.Text = pass + $"{Format.N(x.Files)} Dateien und {Format.N(x.Folders)} Ordner gelöscht ({Format.Bytes(x.Bytes)})" +
                             (x.Errors > 0 ? $", {Format.N(x.Errors)} Fehler" : "");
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
                sb.Append(items.Count == 1
                    ? "Dieses Element liegt auf einem Netzlaufwerk oder Wechseldatenträger. Dort gibt es keinen Papierkorb.\n\n"
                    : $"{items.Count} Elemente liegen auf einem Netzlaufwerk oder Wechseldatenträger. Dort gibt es keinen Papierkorb.\n\n");
            sb.Append(items.Count == 1 ? "Endgültig löschen?\n\n" : $"Diese {items.Count} Elemente endgültig löschen?\n\n");
            foreach (ListViewItem i in items.Take(8)) sb.Append("    ").Append(((Entry)i.Tag).Path).Append('\n');
            if (items.Count > 8) sb.Append($"    … und {items.Count - 8} weitere\n");
            sb.Append("\nDas lässt sich nicht rückgängig machen.");
            if (!recycleWanted) sb.Append("\n\n(Diese Rückfrage lässt sich unter Extras abschalten.)");
            return MessageBox.Show(this, sb.ToString(), AppInfo.Name + " – endgültig löschen", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void ShowLog()
        {
            string file = lastLog ?? DeleteLog.Latest();
            if (file == null || !File.Exists(file))
            {
                SetStatus(lblStatus, "Es gibt noch kein Protokoll.", announce: true);
                return;
            }
            try { Process.Start(file); }   // öffnet mit dem Standardprogramm für .txt (meist Editor)
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Das Protokoll kann nicht geöffnet werden:\n{ex.Message}\n\n{file}", AppInfo.Name,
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
                    SetStatus(lblStatus, "Der Eintrag im Explorer-Kontextmenü wurde entfernt.", announce: true);
                }
                else
                {
                    ExplorerIntegration.Install(Application.ExecutablePath);
                    SetStatus(lblStatus, $"„{ExplorerIntegration.MenuText}“ steht jetzt im Kontextmenü des Explorers " +
                                         "(Windows 11: unter „Weitere Optionen anzeigen“).", announce: true);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Der Eintrag im Kontextmenü konnte nicht geändert werden:\n{ex.Message}", AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowAbout()
        {
            string text =
                $"{AppInfo.Name}  Version {AppInfo.Version} (64 Bit)\n" +
                $"{AppInfo.Description}\n\n" +
                $"{AppInfo.Copyright}\n" +
                "Lizenztext: siehe LICENSE.txt.\n\n" +
                $"Programmseite: {AppInfo.ProjectPage}\n" +
                $"Beschreibung: {AppInfo.ReadmeUrl}\n\n" +
                "Programmseite jetzt im Browser öffnen?";
            if (MessageBox.Show(this, text, "Über " + AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                OpenUrl(AppInfo.ProjectPage);
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Der Browser kann nicht geöffnet werden:\n{ex.Message}\n\nAdresse: {url}",
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
