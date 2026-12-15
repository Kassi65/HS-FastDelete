using System;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;

namespace HubeSoft.FastDelete.Tests
{
    public sealed class PathAndCliTests
    {
        [Theory]
        [InlineData(@"C:\")]
        [InlineData(@"C:")]
        [InlineData(@"\\server\freigabe")]
        [InlineData(@"\\server\freigabe\")]
        public void Wurzeln_sind_geschuetzt(string path) => Assert.NotNull(PathRules.ProtectedReason(path));

        [Fact]
        public void Systemordner_sind_geschuetzt()
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Assert.NotNull(PathRules.ProtectedReason(win));
            Assert.NotNull(PathRules.ProtectedReason(Path.Combine(win, "System32")));
            Assert.NotNull(PathRules.ProtectedReason(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            Assert.NotNull(PathRules.ProtectedReason(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));
            Assert.NotNull(PathRules.ProtectedReason(@"D:\$RECYCLE.BIN"));
        }

        [Fact]
        public void Normale_Ordner_sind_erlaubt()
        {
            Assert.Null(PathRules.ProtectedReason(Path.Combine(Path.GetTempPath(), "irgendwas")));
            Assert.Null(PathRules.ProtectedReason(@"D:\Projekte\alt"));
        }

        [Fact]
        public void Laufwerksart()
        {
            Assert.Equal(DriveKind.Netz, PathRules.KindOf(@"\\server\freigabe\ordner"));
            Assert.Equal(DriveKind.Lokal, PathRules.KindOf(Path.GetTempPath()));
            Assert.False(PathRules.CanRecycle(@"\\server\freigabe\ordner"));
            Assert.True(PathRules.CanRecycle(Path.GetTempPath()));
        }

        [Fact]
        public void NtPfade()
        {
            Assert.Equal(@"\??\C:\a", Nt.NtPath(@"C:\a"));
            Assert.Equal(@"\??\UNC\srv\f\a", Nt.NtPath(@"\\srv\f\a"));
            Assert.Equal(@"\??\C:\a", Nt.NtPath(@"\\?\C:\a"));
            Assert.Equal(@"\??\UNC\srv\f", Nt.NtPath(@"\\?\UNC\srv\f"));
        }

        [Fact]
        public void Befehlszeile_Standard_ist_Papierkorb()
        {
            CliOptions o = CliOptions.Parse(new[] { @"C:\x" });
            Assert.Null(o.Error);
            Assert.Equal(DeleteMode.Papierkorb, o.Mode);
            Assert.False(o.Yes);
            Assert.Equal(@"C:\x", o.Paths.Single());
        }

        [Fact]
        public void Befehlszeile_Schalter()
        {
            CliOptions o = CliOptions.Parse(new[] { @"C:\x", "/permanent", "-yes", "/parallel:12", "/SILENT", @"D:\y z" });
            Assert.Null(o.Error);
            Assert.Equal(DeleteMode.Endgueltig, o.Mode);
            Assert.True(o.Yes && o.Quiet);
            Assert.Equal(12, o.Parallel);
            Assert.Equal(2, o.Paths.Count);
        }

        [Fact]
        public void Befehlszeile_deutsche_Schalter_gelten_weiter()
        {
            CliOptions o = CliOptions.Parse(new[] { @"C:\x", "/endgueltig", "/ja", "/ruhig", "/wiederholen:2", "/keinprotokoll", "/schreibschutz" });
            Assert.Null(o.Error);
            Assert.Equal(DeleteMode.Endgueltig, o.Mode);
            Assert.True(o.Yes && o.Quiet && o.NoLog && o.DeleteReadOnly);
            Assert.Equal(2, o.Retries);
            Assert.Equal(DeleteMode.Papierkorb, CliOptions.Parse(new[] { @"C:\x", "/papierkorb" }).Mode);
            Assert.Equal(DeleteMode.Papierkorb, CliOptions.Parse(new[] { @"C:\x", "/recycle" }).Mode);
            Assert.Equal(true, CliOptions.Parse(new[] { "/contextmenu:on" }).ContextMenu);
            Assert.Equal(true, CliOptions.Parse(new[] { "/kontextmenue:ein" }).ContextMenu);
        }

        [Theory]
        [InlineData("/parallel:0")]
        [InlineData("/parallel:abc")]
        [InlineData("/unbekannt")]
        [InlineData("/contextmenu:vielleicht")]
        public void Befehlszeile_Fehler(string sw) => Assert.NotNull(CliOptions.Parse(new[] { @"C:\x", sw }).Error);

        [Fact]
        public void Befehlszeile_ohne_Pfad_ist_Fehler_ausser_Hilfe_und_Kontextmenue()
        {
            Assert.NotNull(CliOptions.Parse(new string[0]).Error);
            Assert.True(CliOptions.Parse(new[] { "/?" }).Help);
            Assert.Equal(false, CliOptions.Parse(new[] { "/contextmenu:off" }).ContextMenu);
            Assert.Equal(false, CliOptions.Parse(new[] { "/kontextmenue:aus" }).ContextMenu);
        }

        [Fact]
        public void Verschachtelte_und_doppelte_Pfade_werden_zusammengefasst()
        {
            var list = CliOptions.PreparePaths(new[] { @"C:\a\b", @"C:\a", @"c:\A\", @"C:\ab" });
            Assert.Equal(new[] { @"C:\a", @"C:\ab" }, list);
        }

        [Fact]
        public void Platzhalter()
        {
            string dir = Path.Combine(Path.GetTempPath(), "hsfdel_test_wild_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, "a.tmp"), "");
                File.WriteAllText(Path.Combine(dir, "b.tmp"), "");
                File.WriteAllText(Path.Combine(dir, "c.txt"), "");
                var list = CliOptions.PreparePaths(new[] { Path.Combine(dir, "*.tmp") });
                Assert.Equal(2, list.Count);
                Assert.All(list, p => Assert.EndsWith(".tmp", p));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void InfoDatei_Version2()
        {
            byte[] b = RecycleBin.InfoFile(@"C:\Daten\x.txt", 1234, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            Assert.Equal(2L, BitConverter.ToInt64(b, 0));
            Assert.Equal(1234L, BitConverter.ToInt64(b, 8));
            Assert.Equal(15, BitConverter.ToInt32(b, 24));   // 14 Zeichen + Null
            Assert.Equal(28 + 15 * 2, b.Length);
            Assert.Equal(@"C:\Daten\x.txt", System.Text.Encoding.Unicode.GetString(b, 28, 28));
        }

        [Fact]
        public void Groesse_eines_Baums()
        {
            string dir = Path.Combine(Path.GetTempPath(), "hsfdel_test_size_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(Path.Combine(dir, "a", "b"));
            try
            {
                File.WriteAllBytes(Path.Combine(dir, "x"), new byte[100]);
                File.WriteAllBytes(Path.Combine(dir, "a", "y"), new byte[200]);
                File.WriteAllBytes(Path.Combine(dir, "a", "b", "z"), new byte[300]);
                Assert.Equal(600, RecycleBin.Measure(dir, 4, CancellationToken.None));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
