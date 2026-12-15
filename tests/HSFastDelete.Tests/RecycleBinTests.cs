using System;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Xunit;

namespace HubeSoft.FastDelete.Tests
{
    /// <summary>Papierkorb: legt echte Einträge an und entfernt sie danach wieder (nur die eigenen).</summary>
    public sealed class RecycleBinTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "hsfdel_test_rb_" + Guid.NewGuid().ToString("N").Substring(0, 8));

        public RecycleBinTests() => Directory.CreateDirectory(root);

        public void Dispose()
        {
            string bin = Path.Combine(Path.GetPathRoot(root), "$Recycle.Bin", WindowsIdentity.GetCurrent().User.Value);
            if (Directory.Exists(bin))
                foreach (string i in Directory.GetFiles(bin, "$I*"))
                {
                    byte[] b = File.ReadAllBytes(i);
                    if (b.Length < 30 || !Encoding.Unicode.GetString(b, 28, b.Length - 30).StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    string r = Path.Combine(bin, "$R" + Path.GetFileName(i).Substring(2));
                    DeleteEngine.Run(new[] { r }, new DeleteOptions { DeleteReadOnly = true }, null, CancellationToken.None);
                    File.Delete(i);
                }
            if (Directory.Exists(root)) DeleteEngine.Run(new[] { root }, new DeleteOptions { DeleteReadOnly = true }, null, CancellationToken.None);
        }

        [Fact]
        public void Ordner_und_Datei_landen_im_Papierkorb()
        {
            string dir = Path.Combine(root, "ordner.mit.punkt");
            Directory.CreateDirectory(Path.Combine(dir, "unter"));
            File.WriteAllBytes(Path.Combine(dir, "unter", "a.bin"), new byte[1000]);
            string file = Path.Combine(root, "einzeln.txt");
            File.WriteAllText(file, "x");

            DeleteResult r = RecycleBin.Run(new[] { dir, file }, 4, IntPtr.Zero, null, CancellationToken.None);

            Assert.Equal(0, r.ExitCode);
            Assert.All(r.Items, i => Assert.True(i.Deleted, i.Error));
            Assert.False(Directory.Exists(dir));
            Assert.False(File.Exists(file));

            // $I-Dateien nennen Originalpfad und Größe
            string bin = Path.Combine(Path.GetPathRoot(root), "$Recycle.Bin", WindowsIdentity.GetCurrent().User.Value);
            var infos = Directory.GetFiles(bin, "$I*").Select(File.ReadAllBytes)
                .Where(b => b.Length > 30 && Encoding.Unicode.GetString(b, 28, b.Length - 30).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                .ToList();
            Assert.Equal(2, infos.Count);
            Assert.Contains(infos, b => BitConverter.ToInt64(b, 8) == 1000);
        }

        [Fact]
        public void Netzpfad_hat_keinen_Papierkorb()
        {
            DeleteResult r = RecycleBin.Run(new[] { @"\\localhost\C$\gibtsnicht_hsfdel" }, 1, IntPtr.Zero, null, CancellationToken.None);
            Assert.Equal(1, r.ExitCode);
            Assert.False(r.Items.Single().Deleted);
        }
    }
}
