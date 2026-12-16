using System;
using System.IO;
using System.Threading;
using HubeSoft.Design;
using Xunit;

// Die Sprache gilt programmweit – Tests nacheinander, damit sie sich nicht gegenseitig umstellen
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HubeSoft.FastDelete.Tests
{
    /// <summary>Texte in mehreren Sprachen: Befehlszeile, Ergebnisse und Sprachschalter.</summary>
    public sealed class SprachTests : IDisposable
    {
        public void Dispose() => Sprache.Setzen("de");

        [Fact]
        public void Englisch_Hilfe_Fehler_und_Ergebnis()
        {
            Sprache.Setzen("en");
            Assert.StartsWith("Usage:", CliOptions.Usage);
            Assert.Contains("/permanent", CliOptions.Usage);
            Assert.Equal("Unknown switch “/nope”.", CliOptions.Parse(new[] { @"C:\x", "/nope" }).Error);

            string missing = Path.Combine(Path.GetTempPath(), "hsfdel_test_fehlt_" + Guid.NewGuid().ToString("N"));
            RunResult r = JobRunner.Run(new[] { missing }, new RunOptions { Mode = DeleteMode.Endgueltig }, null, CancellationToken.None);
            Assert.Equal("not present", r.Entries[0].Text);
            Assert.StartsWith("1 entry not present in ", r.Summary());

            // ein vorhandenes Ergebnis folgt einem Sprachwechsel
            Sprache.Setzen("de");
            Assert.Equal("nicht vorhanden", r.Entries[0].Text);
            Assert.StartsWith("1 Eintrag nicht vorhanden in ", r.Summary());
        }

        [Fact]
        public void Schalter_lang_hat_Vorrang_und_wird_entfernt()
        {
            string[] rest = Sprache.Start(new[] { "/lang:fr", @"C:\x", "/permanent" }, "es");
            Assert.Equal("fr", Sprache.Aktiv);
            Assert.Equal(new[] { @"C:\x", "/permanent" }, rest);
            Assert.Null(CliOptions.Parse(rest).Error);
        }

        [Theory]
        [InlineData("de", "Aufruf:")]
        [InlineData("en", "Usage:")]
        [InlineData("es", "Uso:")]
        [InlineData("fr", "Syntaxe :")]
        public void Hilfe_je_Sprache(string sprache, string anfang)
        {
            Sprache.Setzen(sprache);
            Assert.StartsWith(anfang, CliOptions.Usage);
            Assert.Contains("/contextmenu:on", CliOptions.Usage);
        }
    }
}
