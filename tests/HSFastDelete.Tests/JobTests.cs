using System;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;

namespace HubeSoft.FastDelete.Tests
{
    /// <summary>Vorgaben (*.fdel), gemeinsamer Ablauf und Protokoll.</summary>
    public sealed class JobTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "hsfdel_test_job_" + Guid.NewGuid().ToString("N").Substring(0, 8));

        public JobTests() => Directory.CreateDirectory(root);

        public void Dispose()
        {
            if (Directory.Exists(root)) DeleteEngine.Run(new[] { root }, new DeleteOptions(), null, CancellationToken.None);
        }

        private static RunResult Run(DeleteMode mode, params string[] entries) =>
            JobRunner.Run(entries, new RunOptions { Mode = mode }, null, CancellationToken.None);

        [Fact]
        public void Vorgabe_speichern_und_laden()
        {
            var job = new DeleteJob { Mode = DeleteMode.Endgueltig, Parallel = 8, CloseAfter = true };
            job.Paths.Add(@"D:\Build\obj");
            job.Paths.Add(@"D:\Temp\*.tmp");
            string file = Path.Combine(root, "test.fdel");
            job.Save(file);

            DeleteJob back = DeleteJob.Load(file);
            Assert.Equal(DeleteMode.Endgueltig, back.Mode);
            Assert.Equal(8, back.Parallel);
            Assert.True(back.CloseAfter);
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
            Assert.Equal(new[] { @"C:\x" }, job.Paths);
        }

        [Fact]
        public void Befehlszeile_erkennt_Vorgabe_und_Speichern()
        {
            CliOptions o = CliOptions.Parse(new[] { @"D:\a.fdel", "/ja" });
            Assert.Null(o.Error);
            Assert.Equal(@"D:\a.fdel", o.JobArgument);
            Assert.Empty(o.Paths);
            o = CliOptions.Parse(new[] { @"D:\x", "/endgueltig", @"/speichern:D:\neu" });
            Assert.Equal(@"D:\neu.fdel", o.SavePath);
            Assert.True(CliOptions.Parse(new[] { @"D:\x", "/keinprotokoll" }).NoLog);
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
