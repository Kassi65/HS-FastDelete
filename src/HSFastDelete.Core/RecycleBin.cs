using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>Zwischenstand beim Verschieben in den Papierkorb.</summary>
    public sealed class RecycleProgress
    {
        public int ItemsDone { get; internal set; }
        public int ItemsTotal { get; internal set; }
        /// <summary>Aktuelles Element bzw. „Größe wird ermittelt …“.</summary>
        public string Current { get; internal set; }
    }

    /// <summary>
    /// In den Papierkorb verschieben – so schnell wie möglich:
    /// <list type="number">
    /// <item><b>Direkt</b> (lokale Laufwerke): Das Element wird innerhalb des Laufwerks in den Ordner
    /// <c>$Recycle.Bin\&lt;SID&gt;</c> umbenannt (<c>$R…</c>) und daneben die Beschreibungsdatei <c>$I…</c>
    /// (Format Version 2: Größe, Löschzeit, Originalpfad) geschrieben – genau so, wie Windows es selbst
    /// ablegt; „Wiederherstellen“ im Papierkorb funktioniert wie gewohnt. Die Größe wird vorher mit
    /// parallelem NT-Lesen ermittelt. Der Explorer zählt dagegen jede Datei einzeln und langsam.</item>
    /// <item><b>Über Windows</b> (IFileOperation, wie der Explorer), wenn der direkte Weg nicht passt:
    /// Papierkorb auf dem Laufwerk abgeschaltet oder noch nie benutzt, Element größer als der Papierkorb
    /// bzw. Papierkorb würde überlaufen (Windows fragt dann selbst, ob endgültig gelöscht werden soll).</item>
    /// </list>
    /// </summary>
    public static class RecycleBin
    {
        /// <summary>
        /// Verschiebt alle Pfade in den Papierkorb. <paramref name="ownerWindow"/> ist das Fenster für
        /// Rückfragen von Windows (0 = keins). Synchron; läuft intern in einem STA-Thread für COM.
        /// </summary>
        public static DeleteResult Run(IReadOnlyList<string> paths, int parallel, IntPtr ownerWindow,
            IProgress<RecycleProgress> progress, CancellationToken cancel)
        {
            var result = new DeleteResult();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var viaShell = new List<ItemResult>();
            int done = 0;
            int degree = parallel > 0 ? parallel : PathRules.AutoParallel(paths);

            foreach (string path in paths)
            {
                var item = new ItemResult(path);
                result.Items.Add(item);
                if (cancel.IsCancellationRequested) { Abort(item); continue; }
                progress?.Report(new RecycleProgress { ItemsDone = done, ItemsTotal = paths.Count, Current = path });
                try
                {
                    string full = PathRules.Normalize(path);
                    if (!PathRules.CanRecycle(full))
                    {
                        item.ErrorText = () => T("Err_KeinPapierkorbLaufwerk");
                        result.Errors.Add(new DeleteError(full, item.ErrorText));
                    }
                    else if (!PathRules.Exists(full))
                    {
                        item.ErrorText = () => T("Err_NichtGefunden");
                        result.Errors.Add(new DeleteError(full, item.ErrorText));
                    }
                    else if (TryDirect(full, degree, cancel, out string reason))
                    {
                        item.Deleted = true;
                        done++;
                    }
                    else if (cancel.IsCancellationRequested) Abort(item);
                    else if (reason != null)
                    {
                        item.ErrorText = () => reason;
                        result.Errors.Add(new DeleteError(full, reason));
                    }
                    else viaShell.Add(item);   // Windows soll es übernehmen
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    string message = ex.Message.Trim();
                    item.ErrorText = () => message;
                    result.Errors.Add(new DeleteError(path, message));
                }
            }

            if (viaShell.Count > 0 && !cancel.IsCancellationRequested)
            {
                progress?.Report(new RecycleProgress { ItemsDone = done, ItemsTotal = paths.Count, Current = T("Fortschritt_Windows") });
                ShellRecycle(viaShell, ownerWindow, cancel, result);
            }

            if (done > 0) UpdateIcon();
            result.Canceled = cancel.IsCancellationRequested;
            result.Folders = 0;
            result.Files = 0;
            foreach (ItemResult i in result.Items)
            {
                if (!i.Deleted && i.ErrorText == null)
                {
                    if (result.Canceled) Abort(i);
                    else i.ErrorText = () => T("Err_NichtVerschoben");
                }
                if (i.Deleted) result.Files++;   // beim Papierkorb zählen die Elemente, nicht deren Inhalt
            }
            result.ErrorCount = result.Errors.Count;
            result.Elapsed = watch.Elapsed;
            return result;
        }

        private static void Abort(ItemResult item)
        {
            item.Aborted = true;
            item.ErrorText = () => T("Job_Abgebrochen");
        }

        // ------------------------------------------------------------------ direkter Weg

        /// <summary>
        /// Versucht das direkte Verschieben. false mit <paramref name="error"/> = null heißt:
        /// nicht möglich, Windows soll es übernehmen. Mit Fehlertext: echter Fehler.
        /// </summary>
        internal static bool TryDirect(string full, int degree, CancellationToken cancel, out string error)
        {
            error = null;
            string parent = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(parent)) return false;

            string volume = VolumeRoot(parent);
            if (volume == null) return false;
            string bin = Path.Combine(volume, "$Recycle.Bin", CurrentSid());
            if (!Directory.Exists(PathRules.LongPath(bin))) return false;   // Windows legt den Ordner beim ersten Mal selbst an

            // Einstellungen des Papierkorbs für dieses Laufwerk
            if (!ReadBinSettings(volume, out bool nuke, out long maxBytes)) return false;
            if (nuke) return false;   // „Dateien sofort löschen“ eingestellt: Windows fragt nach

            long size = Measure(full, degree, cancel);
            if (cancel.IsCancellationRequested) return false;
            if (size > maxBytes || UsedBytes(volume) + size > maxBytes) return false;   // Windows räumt auf bzw. fragt

            // eindeutigen Namen wählen
            string ext = PathRules.IsDirectory(full) ? DirExtension(full) : Path.GetExtension(full);
            var rnd = new Random(Guid.NewGuid().GetHashCode());
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            string id, rPath, iPath;
            int tries = 0;
            do
            {
                var sb = new StringBuilder(6);
                for (int i = 0; i < 6; i++) sb.Append(chars[rnd.Next(chars.Length)]);
                id = sb.ToString();
                rPath = Path.Combine(bin, "$R" + id + ext);
                iPath = Path.Combine(bin, "$I" + id + ext);
            } while ((PathRules.Exists(rPath) || PathRules.Exists(iPath)) && ++tries < 100);

            // $I-Datei (Version 2) zuerst schreiben, dann das Element umbenennen
            byte[] info = InfoFile(full, size, DateTime.UtcNow);
            try { File.WriteAllBytes(PathRules.LongPath(iPath), info); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }

            if (!Kernel32.MoveFileEx(PathRules.LongPath(full), PathRules.LongPath(rPath), 0))
            {
                int err = Marshal.GetLastWin32Error();
                try { File.Delete(PathRules.LongPath(iPath)); } catch { /* bleibt sonst als leerer Eintrag */ }
                // Nur echte Fehler melden (z. B. Datei in Benutzung); alles andere probiert Windows selbst
                if (err == 32 || err == 5)
                {
                    error = new System.ComponentModel.Win32Exception(err).Message.Trim();
                    return false;
                }
                return false;
            }
            Notify(full, rPath);
            return true;
        }

        /// <summary>Windows hängt die „Erweiterung“ eines Ordnernamens ebenfalls an (z. B. „Bilder.2024“ → „$R….2024“).</summary>
        private static string DirExtension(string full)
        {
            string e = Path.GetExtension(full);
            return e.Length > 1 && e.Length <= 10 ? e : "";
        }

        /// <summary>$I-Datei Version 2: Version (8), Größe (8), Löschzeit FILETIME (8), Pfadlänge in Zeichen inkl. Null (4), Pfad.</summary>
        internal static byte[] InfoFile(string originalPath, long size, DateTime deletedUtc)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.Unicode))
            {
                w.Write(2L);
                w.Write(size);
                w.Write(deletedUtc.ToFileTimeUtc());
                w.Write(originalPath.Length + 1);
                w.Write(Encoding.Unicode.GetBytes(originalPath + "\0"));
                w.Flush();
                return ms.ToArray();
            }
        }

        private static string CurrentSid()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                return id.User.Value;
        }

        private static string VolumeRoot(string path)
        {
            var buf = new char[1024];
            if (!Kernel32.GetVolumePathName(path, buf, buf.Length)) return null;
            string root = new string(buf, 0, Array.IndexOf(buf, '\0'));
            return root.StartsWith(@"\\") ? null : root;   // Netzpfade haben keinen Papierkorb
        }

        /// <summary>Liest „Dateien sofort löschen“ und die Höchstgröße des Papierkorbs für das Laufwerk.</summary>
        private static bool ReadBinSettings(string volumeRoot, out bool nuke, out long maxBytes)
        {
            nuke = false;
            maxBytes = 0;
            var buf = new char[64];
            if (!Kernel32.GetVolumeNameForVolumeMountPoint(volumeRoot, buf, buf.Length)) return false;
            string vol = new string(buf, 0, Array.IndexOf(buf, '\0'));   // \\?\Volume{GUID}\
            int a = vol.IndexOf('{'), b = vol.IndexOf('}');
            if (a < 0 || b < a) return false;
            string guid = vol.Substring(a, b - a + 1);
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + guid))
            {
                if (k == null) return false;   // noch nie eingerichtet: Windows soll es machen
                nuke = Convert.ToInt32(k.GetValue("NukeOnDelete", 0)) != 0;
                object max = k.GetValue("MaxCapacity");
                if (max == null) return false;
                maxBytes = Convert.ToInt64(max) * 1024L * 1024L;
                return maxBytes > 0;
            }
        }

        private static long UsedBytes(string volumeRoot)
        {
            var info = new ShQueryRbInfo { Size = Marshal.SizeOf<ShQueryRbInfo>() };
            return SHQueryRecycleBin(volumeRoot, ref info) == 0 ? info.TotalSize : 0;
        }

        /// <summary>Gesamtgröße eines Elements (Ordner: parallel per NT-Lesen, Verknüpfungen werden nicht verfolgt).</summary>
        internal static long Measure(string full, int degree, CancellationToken cancel)
        {
            if (!PathRules.IsDirectory(full))
            {
                try { return new FileInfo(PathRules.LongPath(full)).Length; }
                catch { return 0; }
            }
            return TreeSize.Of(full, degree, cancel);
        }

        private static void Notify(string original, string recycled)
        {
            bool dir = PathRules.IsDirectory(recycled);
            SHChangeNotify(dir ? ShcneRmDir : ShcneDelete, ShcnfPath, original, null);
            SHChangeNotify(dir ? ShcneMkDir : ShcneCreate, ShcnfPath, recycled, null);
        }

        private static void UpdateIcon()
        {
            try { SHUpdateRecycleBinIcon(); } catch { /* nur Kosmetik */ }
        }

        // ------------------------------------------------------------------ über Windows (IFileOperation)

        private static void ShellRecycle(List<ItemResult> items, IntPtr owner, CancellationToken cancel, DeleteResult result)
        {
            Exception failure = null;
            var t = new Thread(() =>
            {
                try { ShellRecycleSta(items, owner, cancel, result); }
                catch (Exception ex) { failure = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            t.Join();
            if (failure != null)
                foreach (ItemResult i in items)
                    if (!i.Deleted)
                    {
                        string message = failure.Message.Trim();
                        i.ErrorText = () => message;
                        result.Errors.Add(new DeleteError(i.Path, message));
                    }
        }

        private static void ShellRecycleSta(List<ItemResult> items, IntPtr owner, CancellationToken cancel, DeleteResult result)
        {
            var op = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09")));
            try
            {
                // Wie der Explorer, aber ohne Fortschrittsfenster; FOF_WANTNUKEWARNING: passt etwas nicht
                // in den Papierkorb, fragt Windows, statt stillschweigend endgültig zu löschen.
                op.SetOperationFlags(FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi | FofWantNukeWarning | FofxRecycleOnDelete);
                if (owner != IntPtr.Zero) op.SetOwnerWindow(owner);
                var sink = new Sink(cancel);
                uint cookie = op.Advise(sink);
                var byPath = new Dictionary<string, ItemResult>(StringComparer.OrdinalIgnoreCase);
                foreach (ItemResult i in items)
                {
                    string full = PathRules.Normalize(i.Path);
                    Guid iid = typeof(IShellItem).GUID;
                    SHCreateItemFromParsingName(full, IntPtr.Zero, ref iid, out IShellItem si);
                    op.DeleteItem(si, null);
                    byPath[full] = i;
                }
                try { op.PerformOperations(); }
                catch (COMException) { /* abgebrochen oder Teilfehler – Ergebnis je Element unten */ }
                op.Unadvise(cookie);

                foreach (KeyValuePair<string, ItemResult> kv in byPath)
                {
                    if (sink.Results.TryGetValue(kv.Key, out int hr) && hr >= 0 && !PathRules.Exists(kv.Key))
                        kv.Value.Deleted = true;
                    else if (!PathRules.Exists(kv.Key))
                        kv.Value.Deleted = true;   // Windows hat es (ggf. nach Rückfrage) entfernt
                    else
                    {
                        if (cancel.IsCancellationRequested || op.GetAnyOperationsAborted()) Abort(kv.Value);
                        else
                        {
                            kv.Value.ErrorText = () => T("Err_NichtVerschoben");
                            result.Errors.Add(new DeleteError(kv.Key, kv.Value.ErrorText));
                        }
                    }
                }
            }
            finally { Marshal.ReleaseComObject(op); }
        }

        private const uint FofSilent = 0x4, FofNoConfirmation = 0x10, FofAllowUndo = 0x40, FofNoErrorUi = 0x400,
            FofWantNukeWarning = 0x4000, FofxRecycleOnDelete = 0x80000;

        [ComVisible(true)]
        private sealed class Sink : IFileOperationProgressSink
        {
            private const int Ok = 0;
            private const int Cancelled = unchecked((int)0x800704C7);   // HRESULT_FROM_WIN32(ERROR_CANCELLED)
            private readonly CancellationToken cancel;
            public readonly Dictionary<string, int> Results = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            public Sink(CancellationToken cancel) { this.cancel = cancel; }

            public int StartOperations() => Ok;
            public int FinishOperations(int hr) => Ok;
            public int PreRenameItem(uint f, IShellItem i, string n) => Ok;
            public int PostRenameItem(uint f, IShellItem i, string n, int hr, IShellItem c) => Ok;
            public int PreMoveItem(uint f, IShellItem i, IShellItem d, string n) => Ok;
            public int PostMoveItem(uint f, IShellItem i, IShellItem d, string n, int hr, IShellItem c) => Ok;
            public int PreCopyItem(uint f, IShellItem i, IShellItem d, string n) => Ok;
            public int PostCopyItem(uint f, IShellItem i, IShellItem d, string n, int hr, IShellItem c) => Ok;
            public int PreDeleteItem(uint f, IShellItem i) => cancel.IsCancellationRequested ? Cancelled : Ok;
            public int PostDeleteItem(uint f, IShellItem i, int hr, IShellItem c)
            {
                try
                {
                    i.GetDisplayName(SigdnFileSysPath, out string p);
                    if (p != null) Results[p.TrimEnd('\\')] = hr;
                }
                catch (COMException) { }
                return cancel.IsCancellationRequested ? Cancelled : Ok;
            }
            public int PreNewItem(uint f, IShellItem d, string n) => Ok;
            public int PostNewItem(uint f, IShellItem d, string n, string t, uint a, int hr, IShellItem c) => Ok;
            public int UpdateProgress(uint total, uint sofar) => cancel.IsCancellationRequested ? Cancelled : Ok;
            public int ResetTimer() => Ok;
            public int PauseTimer() => Ok;
            public int ResumeTimer() => Ok;
        }

        private const uint SigdnFileSysPath = 0x80058000;

        [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOperation
        {
            uint Advise(IFileOperationProgressSink sink);
            void Unadvise(uint cookie);
            void SetOperationFlags(uint flags);
            void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
            void SetProgressDialog([MarshalAs(UnmanagedType.IUnknown)] object dialog);
            void SetProperties([MarshalAs(UnmanagedType.IUnknown)] object properties);
            void SetOwnerWindow(IntPtr owner);
            void ApplyPropertiesToItem(IShellItem item);
            void ApplyPropertiesToItems([MarshalAs(UnmanagedType.IUnknown)] object items);
            void RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName, IFileOperationProgressSink sink);
            void RenameItems([MarshalAs(UnmanagedType.IUnknown)] object items, [MarshalAs(UnmanagedType.LPWStr)] string newName);
            void MoveItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName, IFileOperationProgressSink sink);
            void MoveItems([MarshalAs(UnmanagedType.IUnknown)] object items, IShellItem destination);
            void CopyItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName, IFileOperationProgressSink sink);
            void CopyItems([MarshalAs(UnmanagedType.IUnknown)] object items, IShellItem destination);
            void DeleteItem(IShellItem item, IFileOperationProgressSink sink);
            void DeleteItems([MarshalAs(UnmanagedType.IUnknown)] object items);
            uint NewItem(IShellItem destination, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name,
                [MarshalAs(UnmanagedType.LPWStr)] string template, IFileOperationProgressSink sink);
            void PerformOperations();
            [return: MarshalAs(UnmanagedType.Bool)] bool GetAnyOperationsAborted();
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr bindCtx, ref Guid handler, ref Guid iid, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem other, uint hint, out int order);
        }

        [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOperationProgressSink
        {
            [PreserveSig] int StartOperations();
            [PreserveSig] int FinishOperations(int hr);
            [PreserveSig] int PreRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName);
            [PreserveSig] int PostRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName, int hr, IShellItem created);
            [PreserveSig] int PreMoveItem(uint flags, IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName);
            [PreserveSig] int PostMoveItem(uint flags, IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName, int hr, IShellItem created);
            [PreserveSig] int PreCopyItem(uint flags, IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName);
            [PreserveSig] int PostCopyItem(uint flags, IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName, int hr, IShellItem created);
            [PreserveSig] int PreDeleteItem(uint flags, IShellItem item);
            [PreserveSig] int PostDeleteItem(uint flags, IShellItem item, int hr, IShellItem created);
            [PreserveSig] int PreNewItem(uint flags, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName);
            [PreserveSig] int PostNewItem(uint flags, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string newName,
                [MarshalAs(UnmanagedType.LPWStr)] string template, uint attributes, int hr, IShellItem created);
            [PreserveSig] int UpdateProgress(uint total, uint soFar);
            [PreserveSig] int ResetTimer();
            [PreserveSig] int PauseTimer();
            [PreserveSig] int ResumeTimer();
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr bindCtx, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        [StructLayout(LayoutKind.Sequential)]   // 64 Bit: 24 Bytes (natürliche Ausrichtung)
        private struct ShQueryRbInfo
        {
            public int Size;
            public long TotalSize;
            public long NumItems;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string rootPath, ref ShQueryRbInfo info);

        [DllImport("shell32.dll")]
        private static extern void SHUpdateRecycleBinIcon();

        private const int ShcneCreate = 0x2, ShcneDelete = 0x4, ShcneMkDir = 0x8, ShcneRmDir = 0x10;
        private const uint ShcnfPath = 0x5;   // SHCNF_PATHW

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(int eventId, uint flags, string item1, string item2);
    }
}
