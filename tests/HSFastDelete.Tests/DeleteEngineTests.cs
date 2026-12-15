using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;

namespace HubeSoft.FastDelete.Tests
{
    /// <summary>Löschtests mit echten Dateien in %TEMP%\hsfdel_test_*.</summary>
    public sealed class DeleteEngineTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "hsfdel_test_" + Guid.NewGuid().ToString("N").Substring(0, 8));

        public DeleteEngineTests() => Directory.CreateDirectory(root);

        public void Dispose()
        {
            // auch Reste nach fehlgeschlagenen Tests entfernen (Schreibschutz, lange Pfade)
            if (Directory.Exists(root)) DeleteEngine.Run(new[] { root }, new DeleteOptions { DeleteReadOnly = true }, null, CancellationToken.None);
        }

        private string Tree(string name, int dirs = 3, int filesPerDir = 20)
        {
            string top = Path.Combine(root, name);
            string d = top;
            for (int i = 0; i < dirs; i++)
            {
                d = Path.Combine(d, "ebene" + i);
                Directory.CreateDirectory(d);
                for (int f = 0; f < filesPerDir; f++) File.WriteAllText(Path.Combine(d, $"datei{f}.txt"), new string('x', f));
            }
            return top;
        }

        private static DeleteResult Run(params string[] paths) =>
            DeleteEngine.Run(paths, new DeleteOptions(), null, CancellationToken.None);

        [Theory]
        [InlineData(DeleteMethod.NtRelativ, 1)]
        [InlineData(DeleteMethod.NtRelativ, 8)]
        [InlineData(DeleteMethod.NtBeimSchliessen, 4)]
        [InlineData(DeleteMethod.Win32Pfad, 4)]
        public void Baum_wird_vollstaendig_geloescht(DeleteMethod method, int parallel)
        {
            string top = Tree("baum", dirs: 4, filesPerDir: 30);
            DeleteResult r = DeleteEngine.Run(new[] { top }, new DeleteOptions { Method = method, Parallel = parallel, BatchSize = 16 },
                null, CancellationToken.None);
            Assert.Equal(0, r.ExitCode);
            Assert.False(Directory.Exists(top));
            Assert.Equal(120, r.Files);
            Assert.Equal(5, r.Folders);   // 4 Ebenen + Wurzel
            Assert.True(r.Items.Single().Deleted);
        }

        [Fact]
        public void Einzelne_Datei_und_leerer_Ordner()
        {
            string file = Path.Combine(root, "einzeln.txt");
            File.WriteAllText(file, "hallo");
            string empty = Path.Combine(root, "leer");
            Directory.CreateDirectory(empty);
            DeleteResult r = Run(file, empty);
            Assert.Equal(0, r.ExitCode);
            Assert.False(File.Exists(file));
            Assert.False(Directory.Exists(empty));
            Assert.Equal(1, r.Files);
            Assert.Equal(1, r.Folders);
            Assert.Equal(5, r.Bytes);   // auch direkt angegebene Dateien zählen ihre Größe
        }

        [Fact]
        public void Schreibgeschuetzte_und_versteckte_Dateien_und_Ordner()
        {
            string top = Tree("ro", dirs: 2, filesPerDir: 3);
            string f = Path.Combine(top, "ebene0", "datei1.txt");
            File.SetAttributes(f, FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System);
            var di = new DirectoryInfo(Path.Combine(top, "ebene0", "ebene1"));
            di.Attributes |= FileAttributes.ReadOnly | FileAttributes.Hidden;
            DeleteResult r = DeleteEngine.Run(new[] { top }, new DeleteOptions { DeleteReadOnly = true }, null, CancellationToken.None);
            Assert.Equal(0, r.ExitCode);
            Assert.False(Directory.Exists(top));
            Assert.Contains(r.ReadOnlyFiles, x => x.Path == f && x.Deleted);
        }

        [Fact]
        public void Schreibgeschuetzte_Dateien_bleiben_standardmaessig_stehen()
        {
            string top = Tree("ro_bleibt", dirs: 2, filesPerDir: 3);
            string f = Path.Combine(top, "ebene0", "datei1.txt");
            File.SetAttributes(f, FileAttributes.ReadOnly);
            string einzeln = Path.Combine(root, "einzeln_ro.txt");
            File.WriteAllText(einzeln, "x");
            File.SetAttributes(einzeln, FileAttributes.ReadOnly);

            DeleteResult r = Run(top, einzeln);
            Assert.Equal(0, r.ExitCode);                       // kein Fehler – gewollt
            Assert.True(File.Exists(f));
            Assert.True(File.Exists(einzeln));
            Assert.False(Directory.Exists(Path.Combine(top, "ebene0", "ebene1")));   // Rest gelöscht
            Assert.Equal(2, r.ReadOnlyCount);
            Assert.All(r.ReadOnlyFiles, x => Assert.False(x.Deleted));
            Assert.All(r.Items, i => { Assert.False(i.Deleted); Assert.Null(i.Error); Assert.Equal(1, i.ReadOnlyKept); });
        }

        [Fact]
        public void Lange_Pfade_ueber_260_Zeichen()
        {
            string top = Path.Combine(root, "lang");
            string deep = top;
            for (int i = 0; i < 6; i++) deep = Path.Combine(deep, new string((char)('a' + i), 60));
            Directory.CreateDirectory(PathRules.LongPath(deep));
            File.WriteAllText(PathRules.LongPath(Path.Combine(deep, "tief.txt")), "x");
            Assert.True(deep.Length > 300);
            DeleteResult r = Run(top);
            Assert.Equal(0, r.ExitCode);
            Assert.False(Directory.Exists(top));
        }

        [Fact]
        public void Junction_wird_nur_als_Link_geloescht_das_Ziel_bleibt()
        {
            string target = Path.Combine(root, "ziel");
            Directory.CreateDirectory(Path.Combine(target, "unter"));
            File.WriteAllText(Path.Combine(target, "unter", "wichtig.txt"), "bleibt");
            string top = Tree("mitlink", dirs: 1, filesPerDir: 2);
            string link = Path.Combine(top, "ebene0", "verweis");
            MkLink("/J", link, target);
            string rootLink = Path.Combine(root, "wurzellink");
            MkLink("/J", rootLink, target);

            DeleteResult r = Run(top, rootLink);

            Assert.Equal(0, r.ExitCode);
            Assert.False(Directory.Exists(top));
            Assert.False(Directory.Exists(rootLink));
            Assert.True(File.Exists(Path.Combine(target, "unter", "wichtig.txt")));
        }

        [Fact]
        public void Gesperrte_Datei_wird_gemeldet_der_Rest_geloescht()
        {
            string top = Tree("gesperrt", dirs: 2, filesPerDir: 5);
            string locked = Path.Combine(top, "ebene0", "datei2.txt");
            string other = Path.Combine(top, "ebene0", "ebene1", "datei3.txt");
            DeleteResult r;
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                r = DeleteEngine.Run(new[] { top }, new DeleteOptions { RetryDelayMs = 20 }, null, CancellationToken.None);
            Assert.Equal(1, r.ExitCode);
            Assert.Equal(1, r.ErrorCount);
            Assert.Contains(r.Errors, e => e.Path.EndsWith("datei2.txt"));
            Assert.True(File.Exists(locked));
            Assert.False(File.Exists(other));
            Assert.False(r.Items.Single().Deleted);
        }

        [Fact]
        public void Nicht_vorhandener_Pfad_ist_ein_Fehler()
        {
            DeleteResult r = Run(Path.Combine(root, "gibtsnicht"));
            Assert.Equal(1, r.ExitCode);
            Assert.NotNull(r.Items.Single().Error);
        }

        [Fact]
        public void Abbruch_stoppt_und_meldet_Exitcode_2()
        {
            string top = Tree("abbruch", dirs: 3, filesPerDir: 10);
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                DeleteResult r = DeleteEngine.Run(new[] { top }, new DeleteOptions(), null, cts.Token);
                Assert.Equal(2, r.ExitCode);
                Assert.True(Directory.Exists(top));
            }
        }

        [Fact]
        public void Fortschritt_wird_gemeldet()
        {
            string top = Tree("fortschritt", dirs: 2, filesPerDir: 10);
            DeleteProgress last = null;
            var p = new SyncProgress<DeleteProgress>(x => last = x);
            DeleteEngine.Run(new[] { top }, new DeleteOptions(), p, CancellationToken.None);
            Assert.NotNull(last);
            Assert.Equal(20, last.Files);
            Assert.Equal(1, last.ItemsDone);
        }

        private static void MkLink(string kind, string link, string target)
        {
            var psi = new ProcessStartInfo("cmd.exe", $"/c mklink {kind} \"{link}\" \"{target}\"")
            { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
            using (Process p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); }
            Assert.True(Directory.Exists(link), "Junction konnte nicht angelegt werden");
        }
    }

    internal sealed class SyncProgress<T> : IProgress<T>
    {
        private readonly Action<T> action;
        public SyncProgress(Action<T> action) { this.action = action; }
        public void Report(T value) { lock (this) action(value); }
    }
}
