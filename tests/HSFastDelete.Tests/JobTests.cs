using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HubeSoft.Design;
using Xunit;

namespace HubeSoft.FastDelete.Tests
{
    /// <summary>Vorgaben (*.fdel), gemeinsamer Ablauf und Protokoll.</summary>
    public sealed class JobTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "hsfdel_test_job_" + Guid.NewGuid().ToString("N").Substring(0, 8));

        public JobTests()
        {
            Sprache.Setzen("de");   // die Erwartungen unten sind deutsch
            Directory.CreateDirectory(root);
        }

        public void Dispose()
        {
            if (Directory.Exists(root)) DeleteEngine.Run(new[] { root }, new DeleteOptions { DeleteReadOnly = true }, null, CancellationToken.None);
        }

        private static RunResult Run(DeleteMode mode, params string[] entries) =>
            JobRunner.Run(entries, new RunOptions { Mode = mode }, null, CancellationToken.None);

        [Fact]
        public void Vorgabe_speichern_und_laden()
        {
            var job = new DeleteJob { Mode = DeleteMode.Endgueltig, Parallel = 8, CloseAfter = true, Retries = 5 };
            job.Paths.Add(@"D:\Build\obj");
            job.Paths.Add(@"D:\Temp\*.tmp");
            string file = Path.Combine(root, "test.fdel");
            job.Save(file);

            DeleteJob back = DeleteJob.Load(file);
            Assert.Equal(DeleteMode.Endgueltig, back.Mode);
            Assert.Equal(8, back.Parallel);
            Assert.True(back.CloseAfter);
            Assert.Equal(5, back.Retries);
            Assert.Equal(job.Paths, back.Paths);
        }

        [Fact]
        public void Vorgabe_ohne_Schluessel_nutzt_Standardwerte()
        {
            string file = Path.Combine(root, "kurz.fdel");
            File.WriteAllText(file, "# nur ein Kommentar\r\nC:\\x\r\n\r\n");
            DeleteJob job = DeleteJob.Load(file);
            Assert.Equal(DeleteMode.Papierkorb, job.Mode);
            Assert.Equal(0, job.Parallel);
            Assert.Equal(0, job.Retries);
            Assert.Equal(new[] { @"C:\x" }, job.Paths);
        }

        [Theory]
        [InlineData("#Loeschart = Endgueltig\r\n#Parallel = 3\r\n#Schliessen = 1\r\n#Wiederholungen = 2")]   // bis 1.4
        [InlineData("#Mode = Permanent\r\n#Parallel = 3\r\n#Close = 1\r\n#Retries = 2")]
        public void Vorgabe_liest_deutsche_und_englische_Schluessel(string header)
        {
            string file = Path.Combine(root, "alt.fdel");
            File.WriteAllText(file, header + "\r\nC:\\x\r\n");
            DeleteJob job = DeleteJob.Load(file);
            Assert.Equal(DeleteMode.Endgueltig, job.Mode);
            Assert.Equal(3, job.Parallel);
            Assert.True(job.CloseAfter);
            Assert.Equal(2, job.Retries);
        }

        [Theory]
        [InlineData("#Loeschart = Papierkorb")]
        [InlineData("#Mode = Recycle")]
        [InlineData("#Mode = unbekannt")]
        public void Vorgabe_loescht_im_Zweifel_in_den_Papierkorb(string header)
        {
            string file = Path.Combine(root, "korb.fdel");
            File.WriteAllText(file, header + "\r\nC:\\x\r\n");
            Assert.Equal(DeleteMode.Papierkorb, DeleteJob.Load(file).Mode);
        }

        [Fact]
        public void Vorgabe_wird_mit_englischen_Schluesseln_geschrieben()
        {
            string file = Path.Combine(root, "neu.fdel");
            new DeleteJob { Mode = DeleteMode.Endgueltig }.Save(file);
            string text = File.ReadAllText(file);
            Assert.Contains("#Mode = Permanent\r\n#Parallel = 0\r\n#Close = 0\r\n#Retries = 0\r\n", text);
        }

        [Fact]
        public void Befehlszeile_erkennt_Vorgabe_und_Speichern()
        {
            CliOptions o = CliOptions.Parse(new[] { @"D:\a.fdel", "/yes" });
            Assert.Null(o.Error);
            Assert.Equal(@"D:\a.fdel", o.JobArgument);
            Assert.Empty(o.Paths);
            o = CliOptions.Parse(new[] { @"D:\x", "/permanent", @"/save:D:\neu" });
            Assert.Equal(@"D:\neu.fdel", o.SavePath);
            Assert.True(CliOptions.Parse(new[] { @"D:\x", "/nolog" }).NoLog);
        }

        [Fact]
        public void Befehlszeile_Wiederholungen()
        {
            CliOptions o = CliOptions.Parse(new[] { @"D:\x", "/retry:3" });
            Assert.Null(o.Error);
            Assert.True(o.RetriesGiven);
            Assert.Equal(3, o.Retries);
            Assert.NotNull(CliOptions.Parse(new[] { @"D:\x", "/retry:101" }).Error);
            Assert.NotNull(CliOptions.Parse(new[] { @"D:\x", "/retry:x" }).Error);
        }

        /// <summary>Gesperrte Datei: Sperre wird nach dem Erstlauf aufgehoben, der 2. Durchlauf löscht den Rest.</summary>
        [Fact]
        public void Weiterer_Durchlauf_loescht_was_im_Erstlauf_scheiterte()
        {
            string dir = Path.Combine(root, "gesperrt");
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            string locked = Path.Combine(dir, "sub", "offen.txt");
            File.WriteAllText(locked, "x");
            File.WriteAllText(Path.Combine(dir, "frei.txt"), "y");

            var lockStream = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read);
            Task release = Task.Delay(800).ContinueWith(_ => lockStream.Dispose());
            RunResult r = JobRunner.Run(new[] { dir }, new RunOptions { Mode = DeleteMode.Endgueltig, Retries = 3, RetryPauseMs = 2000 },
                null, CancellationToken.None);
            release.Wait();

            Assert.Equal(0, r.ExitCode);
            Assert.Equal(2, r.Passes);
            Assert.Equal(1, r.FirstPassErrors);
            Assert.Equal(EntryStatus.Erledigt, r.Entries[0].Status);
            Assert.Contains("2. Durchlauf", r.Entries[0].Text);
            Assert.False(Directory.Exists(dir));
            Assert.Equal(2, r.Files);   // je eine Datei im Erst- und im 2. Durchlauf
            Assert.Contains("Durchläufe:", DeleteLog.Text(r, "Test", null));
        }

        [Fact]
        public void Ohne_Wiederholungen_bleibt_es_beim_Fehler()
        {
            string dir = Path.Combine(root, "einmal");
            Directory.CreateDirectory(dir);
            string locked = Path.Combine(dir, "offen.txt");
            File.WriteAllText(locked, "x");
            RunResult r;
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                r = JobRunner.Run(new[] { dir }, new RunOptions { Mode = DeleteMode.Endgueltig }, null, CancellationToken.None);
            Assert.Equal(1, r.ExitCode);
            Assert.Equal(1, r.Passes);
            Assert.True(r.Entries[0].Retryable);
        }

        [Fact]
        public void Schreibgeschuetzt_ist_teilweise_ohne_Fehler_und_steht_im_Protokoll()
        {
            string dir = Path.Combine(root, "git");
            Directory.CreateDirectory(Path.Combine(dir, "objects"));
            string ro = Path.Combine(dir, "objects", "ab12");
            File.WriteAllText(ro, "x");
            File.SetAttributes(ro, FileAttributes.ReadOnly);
            File.WriteAllText(Path.Combine(dir, "HEAD"), "y");

            RunResult r = JobRunner.Run(new[] { dir }, new RunOptions { Mode = DeleteMode.Endgueltig, Retries = 5, RetryPauseMs = 0 },
                null, CancellationToken.None);
            Assert.Equal(0, r.ExitCode);
            Assert.Equal(1, r.Passes);                          // nichts zu wiederholen
            Assert.Equal(EntryStatus.Teilweise, r.Entries[0].Status);
            Assert.Equal("1 schreibgeschützte Datei nicht gelöscht", r.Entries[0].Text);
            Assert.Contains("1 schreibgeschützte Datei nicht gelöscht", r.Summary());
            Assert.True(File.Exists(ro));
            string log = DeleteLog.Text(r, "Test", null);
            Assert.Contains("[teilweise]", log);
            Assert.Contains("Schreibgeschützte Dateien (1)", log);
            Assert.Contains(ro, log);

            // mit Option: Schreibschutz aufheben und löschen
            r = JobRunner.Run(new[] { dir }, new RunOptions { Mode = DeleteMode.Endgueltig, DeleteReadOnly = true }, null, CancellationToken.None);
            Assert.Equal(0, r.ExitCode);
            Assert.Equal(EntryStatus.Erledigt, r.Entries[0].Status);
            Assert.False(Directory.Exists(dir));
            log = DeleteLog.Text(r, "Test", null);
            Assert.Contains("Schreibschutz aufgehoben und gelöscht", log);
            Assert.Contains(ro, log);
        }

        [Fact]
        public void Befehlszeile_Schreibschutz()
        {
            Assert.False(CliOptions.Parse(new[] { @"D:\x" }).DeleteReadOnly);
            Assert.True(CliOptions.Parse(new[] { @"D:\x", "/readonly" }).DeleteReadOnly);
            Assert.True(CliOptions.Parse(new[] { @"D:\x", "/schreibschutz" }).DeleteReadOnly);
        }

        [Fact]
        public void Geschuetzter_Pfad_wird_nicht_wiederholt()
        {
            RunResult r = JobRunner.Run(new[] { Environment.GetFolderPath(Environment.SpecialFolder.Windows) },
                new RunOptions { Mode = DeleteMode.Endgueltig, Retries = 100 }, null, CancellationToken.None);
            Assert.Equal(1, r.ExitCode);
            Assert.Equal(1, r.Passes);
            Assert.False(r.Entries[0].Retryable);
        }

        [Fact]
        public void Nicht_vorhandene_Eintraege_werden_uebersprungen_ohne_Fehler()
        {
            string dir = Path.Combine(root, "da");
            Directory.CreateDirectory(Path.Combine(dir, "unter"));
            File.WriteAllText(Path.Combine(dir, "unter", "a.txt"), "x");

            RunResult r = Run(DeleteMode.Endgueltig, dir, Path.Combine(root, "weg"), Path.Combine(root, "*.nix"));

            Assert.Equal(0, r.ExitCode);
            Assert.False(Directory.Exists(dir));
            Assert.Equal(EntryStatus.Erledigt, r.Entries[0].Status);
            Assert.Equal(EntryStatus.Uebersprungen, r.Entries[1].Status);
            Assert.Equal(EntryStatus.Uebersprungen, r.Entries[2].Status);
            Assert.Equal(1, r.Files);
        }

        [Fact]
        public void Platzhalter_und_verschachtelte_Eintraege()
        {
            File.WriteAllText(Path.Combine(root, "a.tmp"), "");
            File.WriteAllText(Path.Combine(root, "b.tmp"), "");
            File.WriteAllText(Path.Combine(root, "c.txt"), "");
            string outer = Path.Combine(root, "aussen");
            string inner = Path.Combine(outer, "innen");
            Directory.CreateDirectory(inner);

            RunResult r = Run(DeleteMode.Endgueltig, Path.Combine(root, "*.tmp"), inner, outer);

            Assert.Equal(0, r.ExitCode);
            Assert.Equal(2, r.Entries[0].Paths.Count);
            Assert.All(r.Entries, e => Assert.Equal(EntryStatus.Erledigt, e.Status));
            Assert.True(File.Exists(Path.Combine(root, "c.txt")));
            Assert.False(Directory.Exists(outer));
        }

        [Fact]
        public void Geschuetzter_Pfad_ist_Fehler()
        {
            RunResult r = Run(DeleteMode.Endgueltig, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            Assert.Equal(1, r.ExitCode);
            Assert.Equal(EntryStatus.Fehler, r.Entries[0].Status);
            Assert.StartsWith("geschützt", r.Entries[0].Text);
        }

        [Fact]
        public void Protokoll_nennt_Eintraege_Ergebnis_und_Zeit()
        {
            string dir = Path.Combine(root, "proto");
            Directory.CreateDirectory(dir);
            RunResult r = Run(DeleteMode.Endgueltig, dir, Path.Combine(root, "fehlt"));
            string logs = Path.Combine(root, "logs");
            string file = DeleteLog.Write(r, "Test", @"C:\Vorgaben\Aufräumen.fdel", logs);

            Assert.NotNull(file);
            Assert.EndsWith("_Aufräumen.txt", file);
            string text = File.ReadAllText(file);
            Assert.Contains(dir, text);
            Assert.Contains("[erledigt]", text);
            Assert.Contains("[übersprungen]", text);
            Assert.Contains("Gestartet:", text);
            Assert.Contains("Dauer:", text);
            Assert.Contains("Ergebnis:", text);
            Assert.Equal(file, DeleteLog.Latest(logs));
        }
    }
}
