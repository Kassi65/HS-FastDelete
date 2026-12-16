using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>Wie die einzelnen Dateien gelöscht werden (für Vergleichsmessungen umschaltbar).</summary>
    public enum DeleteMethod
    {
        /// <summary>NtOpenFile relativ zum Ordner-Handle + FileDispositionInformationEx (POSIX). Standard, am schnellsten.</summary>
        NtRelativ,
        /// <summary>Wie NtRelativ, aber Löschen beim Schließen (FILE_DELETE_ON_CLOSE) – ein Systemaufruf weniger, ohne POSIX-Semantik.</summary>
        NtBeimSchliessen,
        /// <summary>DeleteFileW mit vollem Pfad – so arbeiten Explorer und „rd /s“. Nur zum Vergleich.</summary>
        Win32Pfad
    }

    /// <summary>Einstellungen eines Löschlaufs.</summary>
    public sealed class DeleteOptions
    {
        /// <summary>Anzahl Threads; 0 = automatisch (<see cref="PathRules.AutoParallel"/>).</summary>
        public int Parallel { get; set; }

        /// <summary>So viele Dateien eines Ordners bilden eine Arbeitseinheit (große Ordner werden aufgeteilt).</summary>
        public int BatchSize { get; set; } = 1024;

        public DeleteMethod Method { get; set; } = DeleteMethod.NtRelativ;

        /// <summary>Wartezeit vor dem einen erneuten Versuch bei gesperrten Dateien.</summary>
        public int RetryDelayMs { get; set; } = 150;

        /// <summary>
        /// Schreibgeschützte Dateien löschen (Schreibschutz aufheben). Standard: nein – sie bleiben
        /// samt ihren Ordnern stehen und werden in <see cref="DeleteResult.ReadOnlyFiles"/> gemeldet.
        /// </summary>
        public bool DeleteReadOnly { get; set; }
    }

    /// <summary>Schreibgeschützte Datei, auf die ein Lauf gestoßen ist.</summary>
    public sealed class ReadOnlyFile
    {
        public ReadOnlyFile(string path, bool deleted) { Path = path; Deleted = deleted; }
        public string Path { get; }
        /// <summary>true = Schreibschutz aufgehoben und gelöscht, false = stehen gelassen.</summary>
        public bool Deleted { get; }
    }

    /// <summary>Zwischenstand, gedrosselt etwa zehnmal je Sekunde.</summary>
    public sealed class DeleteProgress
    {
        public long Files { get; internal set; }
        public long Folders { get; internal set; }
        public long Bytes { get; internal set; }
        public long Errors { get; internal set; }
        /// <summary>Bisher gefundene Dateien und Ordner – wächst, solange noch Ordner gelesen werden.</summary>
        public long Found { get; internal set; }
        /// <summary>Gelöschte Dateien und Ordner.</summary>
        public long Done => Files + Folders;
        /// <summary>Zuletzt bearbeiteter Ordner (zur Anzeige).</summary>
        public string Current { get; internal set; }
        public TimeSpan Elapsed { get; internal set; }
        /// <summary>Anzahl der fertigen Elemente (Wurzeln), z. B. 2 von 5.</summary>
        public int ItemsDone { get; internal set; }
        public int ItemsTotal { get; internal set; }
    }

    public sealed class DeleteError
    {
        private readonly Func<string> message;
        public DeleteError(string path, string message) : this(path, () => message) { }
        /// <summary>Meldung, die einem Sprachwechsel folgt.</summary>
        public DeleteError(string path, Func<string> message) { Path = path; this.message = message; }
        public string Path { get; }
        public string Message => message();
        public override string ToString() => Path + ": " + Message;
    }

    /// <summary>Ergebnis je angegebenem Element.</summary>
    public sealed class ItemResult
    {
        public ItemResult(string path) { Path = path; }
        public string Path { get; }
        public bool Deleted { get; internal set; }
        /// <summary>Kurzer Fehlertext, falls das Element (ganz oder teilweise) nicht gelöscht wurde.</summary>
        public string Error => ErrorText?.Invoke();
        internal Func<string> ErrorText { get; set; }
        /// <summary>Wurde das Element wegen eines Abbruchs nicht (ganz) gelöscht?</summary>
        internal bool Aborted { get; set; }
        /// <summary>Darin stehen gelassene schreibgeschützte Dateien (ist das der einzige Grund, bleibt <see cref="Error"/> leer).</summary>
        public int ReadOnlyKept => readOnlyKept;
        internal int readOnlyKept;
    }

    public sealed class DeleteResult
    {
        public long Files { get; set; }
        public long Folders { get; set; }
        public long Bytes { get; set; }
        public TimeSpan Elapsed { get; set; }
        public bool Canceled { get; set; }
        /// <summary>Tatsächlich verwendete Anzahl Threads.</summary>
        public int Threads { get; set; }
        public List<DeleteError> Errors { get; } = new List<DeleteError>();
        public List<ItemResult> Items { get; } = new List<ItemResult>();
        /// <summary>Wie viele Fehler insgesamt (die Liste ist auf <see cref="DeleteEngine.MaxErrorsKept"/> begrenzt).</summary>
        public long ErrorCount { get; set; }

        /// <summary>Schreibgeschützte Dateien (gelöscht oder stehen gelassen), höchstens <see cref="DeleteEngine.MaxReadOnlyKept"/>.</summary>
        public List<ReadOnlyFile> ReadOnlyFiles { get; } = new List<ReadOnlyFile>();
        /// <summary>Wie viele schreibgeschützte Dateien insgesamt.</summary>
        public long ReadOnlyCount { get; set; }

        /// <summary>0 = fehlerfrei, 1 = mit Fehlern, 2 = abgebrochen.</summary>
        public int ExitCode => Canceled ? 2 : ErrorCount > 0 ? 1 : 0;
    }

    /// <summary>
    /// Endgültiges Löschen von Dateien und Ordnerbäumen – so schnell wie möglich:
    /// <list type="bullet">
    /// <item>Jeder Ordner wird genau einmal per NtOpenFile geöffnet und blockweise (64 KB) mit
    /// NtQueryDirectoryFile gelesen; das Handle bleibt offen, bis der Ordner selbst gelöscht wird.</item>
    /// <item>Dateien werden relativ zu diesem Handle geöffnet und mit POSIX-Semantik gelöscht
    /// (Name verschwindet sofort, Schreibschutz wird ignoriert) – keine Pfadauflösung je Datei.</item>
    /// <item>Mehrere Threads arbeiten parallel, bevorzugt in verschiedenen Ordnern (Stapel = Tiefe zuerst,
    /// damit wenige Ordner-Handles gleichzeitig offen sind). Ein Ordner wird gelöscht, sobald seine
    /// letzte Arbeitseinheit fertig ist (Referenzzählung, kein zweiter Durchlauf).</item>
    /// <item>Verknüpfungen (Junctions, symbolische Links) werden nur als Link gelöscht und nie betreten.</item>
    /// </list>
    /// </summary>
    public static class DeleteEngine
    {
        public const int MaxErrorsKept = 1000;
        public const int MaxReadOnlyKept = 5000;

        /// <summary>Löscht alle Pfade endgültig. Synchron – die Oberfläche ruft es per Task.Run.</summary>
        public static DeleteResult Run(IReadOnlyList<string> paths, DeleteOptions options, IProgress<DeleteProgress> progress,
            CancellationToken cancel)
        {
            options = options ?? new DeleteOptions();
            var run = new Runner(options, paths.Count, cancel);
            return run.Execute(paths, progress);
        }

        // ------------------------------------------------------------------ interne Typen

        /// <summary>Ein Ordner, dessen Handle offen ist, bis alle Arbeitseinheiten darin fertig sind.</summary>
        private sealed class DirNode
        {
            public IntPtr Handle;
            public DirNode Parent;
            public string Path;          // Win32-Pfad, nur für Anzeige und Fehlermeldungen
            public string Name;          // Name relativ zum Eltern-Handle (bzw. NT-Pfad bei Wurzeln)
            public int Pending;          // offene Arbeitseinheiten + Unterordner
            public volatile bool Failed; // etwas darin konnte nicht gelöscht werden → Ordner bleibt
            public ItemResult Item;      // Wurzel: zugehöriges Ergebnis
        }

        private struct FileEntry
        {
            public string Name;
            public long Size;
            public uint Attributes;
        }

        private sealed class WorkItem
        {
            public DirNode Node;          // Ordner, der gelesen werden soll (Files == null) …
            public FileEntry[] Files;     // … oder Dateien dieses Ordners, die gelöscht werden sollen
            public int Start, Count;
        }

        private sealed unsafe class Runner
        {
            private readonly DeleteOptions options;
            private readonly CancellationToken cancel;
            private readonly Stopwatch watch = Stopwatch.StartNew();
            private readonly Stack<WorkItem> stack = new Stack<WorkItem>();
            private readonly ConcurrentBag<DirNode> allNodes = new ConcurrentBag<DirNode>();
            private readonly List<DeleteError> errors = new List<DeleteError>();
            private readonly List<ReadOnlyFile> readOnlyFiles = new List<ReadOnlyFile>();
            private long readOnlyCount;
            private int active, itemsDone;
            private int limit = int.MaxValue;        // gleichzeitig arbeitende Threads; sinkt, wenn der Server überlastet ist
            private readonly int itemsTotal;
            private long files, folders, bytes, errorCount, found;
            private volatile bool posix = true;      // wird abgeschaltet, wenn das Dateisystem es nicht kann
            private volatile string current;

            public Runner(DeleteOptions options, int items, CancellationToken cancel)
            {
                this.options = options;
                this.cancel = cancel;
                itemsTotal = items;
            }

            public DeleteResult Execute(IReadOnlyList<string> paths, IProgress<DeleteProgress> progress)
            {
                var result = new DeleteResult();
                int degree = options.Parallel > 0 ? options.Parallel : PathRules.AutoParallel(paths);
                degree = Math.Max(1, Math.Min(64, degree));

                using (var reporter = new Timer(_ => Report(progress), null, 100, 100))
                {
                    try
                    {
                        // Wurzeln nacheinander anstoßen; parallel gearbeitet wird innerhalb und über die Wurzeln hinweg
                        foreach (string path in paths)
                        {
                            var item = new ItemResult(path);
                            result.Items.Add(item);
                            if (cancel.IsCancellationRequested) break;
                            StartRoot(path, item);
                        }
                        RunWorkers(degree);
                    }
                    finally
                    {
                        // nach Abbruch noch offene Ordner-Handles schließen
                        foreach (DirNode n in allNodes) CloseNode(n);
                    }
                    reporter.Change(Timeout.Infinite, Timeout.Infinite);
                }

                result.Files = files;
                result.Folders = folders;
                result.Bytes = bytes;
                result.ErrorCount = errorCount;
                result.Canceled = cancel.IsCancellationRequested;
                result.Elapsed = watch.Elapsed;
                result.Threads = degree;
                lock (errors) result.Errors.AddRange(errors);
                lock (readOnlyFiles) result.ReadOnlyFiles.AddRange(readOnlyFiles);
                result.ReadOnlyCount = readOnlyCount;
                foreach (ItemResult i in result.Items)
                    if (!i.Deleted && i.ErrorText == null)
                    {
                        // blieb nur wegen schreibgeschützter Dateien stehen? Dann kein Fehler.
                        if (!result.Canceled && i.ReadOnlyKept > 0 && !HasErrorsUnder(i.Path, result)) continue;
                        i.Aborted = result.Canceled;
                        if (result.Canceled) i.ErrorText = () => T("Job_Abgebrochen");
                        else i.ErrorText = () => T("Err_Unvollstaendig");
                    }
                Report(progress);
                return result;
            }

            private static bool HasErrorsUnder(string path, DeleteResult r)
            {
                if (r.ErrorCount > r.Errors.Count) return true;   // Liste gekürzt – vorsichtshalber ja
                string full;
                try { full = PathRules.Normalize(path); } catch { return true; }
                return r.Errors.Any(e => e.Path.Equals(full, StringComparison.OrdinalIgnoreCase)
                                         || e.Path.StartsWith(full.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
            }

            /// <summary>Merkt eine schreibgeschützte Datei fürs Protokoll.</summary>
            private void NoteReadOnly(string path, bool deleted)
            {
                Interlocked.Increment(ref readOnlyCount);
                lock (readOnlyFiles)
                    if (readOnlyFiles.Count < MaxReadOnlyKept) readOnlyFiles.Add(new ReadOnlyFile(path, deleted));
            }

            /// <summary>Schreibgeschützte Datei bleibt stehen: Ordner bleibt, Wurzel zählt mit – kein Fehler.</summary>
            private void KeepReadOnly(DirNode node, string path)
            {
                NoteReadOnly(path, false);
                node.Failed = true;
                DirNode root = node;
                while (root.Parent != null) root = root.Parent;
                if (root.Item != null) Interlocked.Increment(ref root.Item.readOnlyKept);
            }

            private void Report(IProgress<DeleteProgress> progress)
            {
                if (progress == null) return;
                progress.Report(new DeleteProgress
                {
                    Files = Interlocked.Read(ref files),
                    Folders = Interlocked.Read(ref folders),
                    Bytes = Interlocked.Read(ref bytes),
                    Errors = Interlocked.Read(ref errorCount),
                    Found = Interlocked.Read(ref found),
                    Current = current,
                    Elapsed = watch.Elapsed,
                    ItemsDone = Volatile.Read(ref itemsDone),
                    ItemsTotal = itemsTotal
                });
            }

            // ------------------------------------------------------------------ Wurzeln

            private void StartRoot(string path, ItemResult item)
            {
                string full;
                try { full = PathRules.Normalize(path); }
                catch (Exception ex) { RootError(item, path, ex.Message); return; }

                string nt = Nt.NtPath(full);
                Interlocked.Increment(ref found);

                // Erst als Ordner versuchen (Verknüpfungen werden dabei nicht verfolgt) …
                int st = Nt.Open(IntPtr.Zero, nt, Nt.FileListDirectory | Nt.Delete | Nt.Synchronize | Nt.FileReadAttributes,
                    Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out IntPtr h);
                for (int i = 0; Nt.IsServerBusy(st) && Wait(i); i++)
                    st = Nt.Open(IntPtr.Zero, nt, Nt.FileListDirectory | Nt.Delete | Nt.Synchronize | Nt.FileReadAttributes,
                        Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out h);
                if (st == Nt.StatusNotADirectory)
                {
                    // … sonst ist es eine Datei (Größe vorher merken – danach ist sie weg)
                    long size = 0;
                    try { size = new FileInfo(PathRules.LongPath(full)).Length; }
                    catch { /* Größe nur für die Anzeige */ }
                    uint attr = Kernel32.GetFileAttributes(PathRules.LongPath(full));
                    bool isReadOnly = attr != Kernel32.InvalidFileAttributes && (attr & Nt.AttrReadOnly) != 0;
                    if (isReadOnly && !options.DeleteReadOnly)
                    {
                        NoteReadOnly(full, false);
                        Interlocked.Increment(ref item.readOnlyKept);
                        Interlocked.Increment(ref itemsDone);
                        return;
                    }
                    st = DeleteByName(IntPtr.Zero, nt, false, isReadOnly);
                    if (st == 0)
                    {
                        if (isReadOnly) NoteReadOnly(full, true);
                        Interlocked.Increment(ref files);
                        Interlocked.Add(ref bytes, size);
                        item.Deleted = true;
                        Interlocked.Increment(ref itemsDone);
                    }
                    else RootError(item, full, Nt.Message(st));
                    return;
                }
                if (st != 0) { RootError(item, full, Nt.Message(st)); return; }

                // Ist die Wurzel selbst eine Verknüpfung (Junction/Symlink auf einen Ordner), nur den Link löschen
                if (IsLink(h))
                {
                    st = SetDisposition(h, isDirectory: true);
                    Nt.NtClose(h);
                    if (st == 0) { Interlocked.Increment(ref folders); item.Deleted = true; Interlocked.Increment(ref itemsDone); }
                    else RootError(item, full, Nt.Message(st));
                    return;
                }

                var node = new DirNode { Handle = h, Path = full, Name = nt, Pending = 1, Item = item };
                allNodes.Add(node);
                Push(new WorkItem { Node = node });
            }

            private void RootError(ItemResult item, string path, string message)
            {
                item.ErrorText = () => message;
                AddError(path, message);
                Interlocked.Increment(ref itemsDone);
            }

            /// <summary>Prüft am offenen Handle, ob es ein Reparse-Point mit fremdem Ziel ist (Junction, Symlink).</summary>
            private static bool IsLink(IntPtr handle)
            {
                // FILE_ATTRIBUTE_TAG_INFORMATION (Klasse 35): FileAttributes, ReparseTag
                uint* info = stackalloc uint[2];
                int st = NtQueryInformationFile(handle, out _, info, 8, 35);
                if (st != 0) return false;
                return (info[0] & Nt.AttrReparsePoint) != 0 && Nt.IsNameSurrogate(info[1]);
            }

            [DllImport("ntdll.dll")]
            private static extern int NtQueryInformationFile(IntPtr handle, out Nt.IoStatusBlock io, void* info, uint length, int infoClass);

            // ------------------------------------------------------------------ Arbeitsverteilung

            private void Push(WorkItem w)
            {
                lock (stack)
                {
                    stack.Push(w);
                    Monitor.Pulse(stack);
                }
            }

            private void RunWorkers(int degree)
            {
                var threads = new Thread[degree - 1];
                for (int i = 0; i < threads.Length; i++)
                {
                    threads[i] = new Thread(Work, 256 * 1024) { IsBackground = true, Name = "HS-FastDelete " + (i + 2) };
                    threads[i].Start();
                }
                Work();   // der aufrufende Thread arbeitet mit
                foreach (Thread t in threads) t.Join();
            }

            private void Work()
            {
                IntPtr buffer = Marshal.AllocHGlobal(BufferSize);
                try
                {
                    while (true)
                    {
                        WorkItem w;
                        lock (stack)
                        {
                            while ((stack.Count == 0 || active >= Volatile.Read(ref limit)) && active > 0
                                   && !cancel.IsCancellationRequested)
                                Monitor.Wait(stack, 200);
                            if (stack.Count == 0 || cancel.IsCancellationRequested)
                            {
                                Monitor.PulseAll(stack);
                                return;
                            }
                            w = stack.Pop();
                            active++;
                        }
                        try
                        {
                            if (w.Files == null) Enumerate(w.Node, buffer);
                            else DeleteFiles(w);
                        }
                        finally
                        {
                            lock (stack)
                            {
                                active--;
                                if (active == 0 && stack.Count == 0) Monitor.PulseAll(stack);
                                else if (stack.Count > 0) Monitor.Pulse(stack);   // ggf. gedrosselten Thread wecken
                            }
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }

            private const int BufferSize = 64 * 1024;

            // ------------------------------------------------------------------ Ordner lesen

            private void Enumerate(DirNode node, IntPtr buffer)
            {
                // Unterordner werden erst hier geöffnet, nicht schon beim Lesen des Elternordners: so sind
                // nur die gerade bearbeiteten Ordner offen (kleine Server lehnen viele offene Handles ab)
                if (node.Handle == IntPtr.Zero && !OpenDir(node)) return;
                current = node.Path;
                var subdirs = new List<DirNode>();
                var list = new List<FileEntry>();
                bool restart = true;
                int busy = 0;
                while (true)
                {
                    int st = Nt.NtQueryDirectoryFile(node.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out _, (void*)buffer,
                        BufferSize, Nt.FileFullDirectoryInformation, 0, null, (byte)(restart ? 1 : 0));
                    restart = false;
                    if (Nt.IsServerBusy(st) && Wait(busy++) && Reopen(node))
                    {
                        // Überlasteter Server (z. B. FRITZ!Box-NAS) verwirft das Handle: neu öffnen und von vorn lesen
                        subdirs.Clear();
                        list.Clear();
                        restart = true;
                        continue;
                    }
                    if (st == Nt.StatusNoMoreFiles) break;
                    if (st != 0)
                    {
                        AddError(node.Path, Nt.Message(st));
                        node.Failed = true;
                        break;
                    }
                    byte* p = (byte*)buffer;
                    while (true)
                    {
                        // FILE_FULL_DIR_INFORMATION
                        uint next = *(uint*)p;
                        long size = *(long*)(p + 40);
                        uint attr = *(uint*)(p + 56);
                        int nameLen = (int)(*(uint*)(p + 60) / 2);
                        uint tag = *(uint*)(p + 64);       // EaSize = Reparse-Tag bei Reparse-Points
                        char* name = (char*)(p + 68);
                        bool dot = name[0] == '.' && (nameLen == 1 || (nameLen == 2 && name[1] == '.'));
                        if (!dot)
                        {
                            string n = new string(name, 0, nameLen);
                            bool isDir = (attr & Nt.AttrDirectory) != 0;
                            bool isLink = (attr & Nt.AttrReparsePoint) != 0 && Nt.IsNameSurrogate(tag);
                            if (isDir && !isLink)
                                subdirs.Add(new DirNode { Parent = node, Name = n, Path = node.Path + "\\" + n });
                            else
                                list.Add(new FileEntry { Name = n, Size = isDir ? 0 : size, Attributes = attr });
                        }
                        if (next == 0) break;
                        p += next;
                    }
                    if (cancel.IsCancellationRequested) break;
                }
                if (node.Handle == IntPtr.Zero)
                {
                    // Neuöffnen gescheitert: ohne Handle nichts darin anfassen
                    subdirs.Clear();
                    list.Clear();
                }
                Interlocked.Add(ref found, subdirs.Count + list.Count);

                if (cancel.IsCancellationRequested) { node.Failed = true; Release(node); return; }

                // Arbeitseinheiten anmelden, bevor sie laufen (sonst könnte der Zähler zu früh 0 werden)
                FileEntry[] arr = list.ToArray();
                int batch = Math.Max(16, options.BatchSize);
                int batches = (arr.Length + batch - 1) / batch;
                Interlocked.Add(ref node.Pending, subdirs.Count + batches);

                foreach (DirNode sub in subdirs)
                {
                    sub.Pending = 1;
                    Push(new WorkItem { Node = sub });
                }
                // die erste Dateigruppe gleich selbst löschen, die übrigen für andere Threads einreihen
                for (int b = batches - 1; b >= 1; b--)
                    Push(new WorkItem { Node = node, Files = arr, Start = b * batch, Count = Math.Min(batch, arr.Length - b * batch) });
                if (batches > 0) DeleteFiles(new WorkItem { Node = node, Files = arr, Start = 0, Count = Math.Min(batch, arr.Length) });

                Release(node);   // eigenes Lesen fertig
            }

            /// <summary>Öffnet einen Unterordner relativ zum Eltern-Handle; false = Fehler (gemeldet, Eltern freigegeben).</summary>
            private bool OpenDir(DirNode sub)
            {
                if (cancel.IsCancellationRequested) { sub.Parent.Failed = true; Release(sub.Parent); return false; }
                int st = Nt.Open(sub.Parent.Handle, sub.Name, Nt.FileListDirectory | Nt.Delete | Nt.Synchronize | Nt.FileReadAttributes,
                    Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out IntPtr h);
                for (int i = 0; Nt.IsServerBusy(st) && Wait(i); i++)
                    st = Nt.Open(sub.Parent.Handle, sub.Name, Nt.FileListDirectory | Nt.Delete | Nt.Synchronize | Nt.FileReadAttributes,
                        Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out h);
                if (st == Nt.StatusAccessDenied)
                {
                    // ohne Löschrecht am Ordner wenigstens den Inhalt löschen
                    st = Nt.Open(sub.Parent.Handle, sub.Name, Nt.FileListDirectory | Nt.Synchronize,
                        Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out h);
                    if (st == 0)
                    {
                        AddError(sub.Path, Nt.Message(Nt.StatusAccessDenied));
                        sub.Failed = true;
                    }
                }
                if (st != 0)
                {
                    AddError(sub.Path, Nt.Message(st));
                    sub.Parent.Failed = true;
                    Release(sub.Parent);
                    return false;
                }
                sub.Handle = h;
                allNodes.Add(sub);
                return true;
            }

            /// <summary>Schließt das Ordner-Handle und öffnet den Ordner neu (nach Serverfehler beim Lesen).</summary>
            private bool Reopen(DirNode node)
            {
                CloseNode(node);
                int st = Nt.Open(node.Parent?.Handle ?? IntPtr.Zero, node.Name,
                    Nt.FileListDirectory | Nt.Delete | Nt.Synchronize | Nt.FileReadAttributes,
                    Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out IntPtr h);
                if (st != 0) return false;
                node.Handle = h;
                return true;
            }

            /// <summary>Eine Arbeitseinheit ist fertig; ist es die letzte des Ordners, wird er gelöscht.</summary>
            private void Release(DirNode node)
            {
                while (node != null)
                {
                    if (Interlocked.Decrement(ref node.Pending) != 0) return;
                    DirNode parent = node.Parent;
                    bool ok = false;
                    if (!node.Failed && !cancel.IsCancellationRequested)
                    {
                        int st = SetDisposition(node.Handle, isDirectory: true);
                        if (st == Nt.StatusDirectoryNotEmpty)
                        {
                            // z. B. hat ein anderes Programm gerade etwas angelegt
                            Thread.Sleep(options.RetryDelayMs);
                            st = SetDisposition(node.Handle, isDirectory: true);
                        }
                        for (int i = 0; Nt.IsServerBusy(st) && Wait(i); i++)
                            st = SetDisposition(node.Handle, isDirectory: true);
                        if (st == 0) { ok = true; Interlocked.Increment(ref folders); }
                        else AddError(node.Path, Nt.Message(st));
                    }
                    CloseNode(node);
                    if (node.Item != null)
                    {
                        node.Item.Deleted = ok;
                        Interlocked.Increment(ref itemsDone);
                    }
                    if (parent == null) return;
                    if (!ok) parent.Failed = true;
                    node = parent;   // Schleife statt Rekursion: tiefe Bäume sprengen nicht den Stapel
                }
            }

            private static void CloseNode(DirNode node)
            {
                IntPtr h = Interlocked.Exchange(ref node.Handle, IntPtr.Zero);
                if (h != IntPtr.Zero) Nt.NtClose(h);
            }

            // ------------------------------------------------------------------ Dateien löschen

            private void DeleteFiles(WorkItem w)
            {
                DirNode node = w.Node;
                try
                {
                    for (int i = w.Start; i < w.Start + w.Count; i++)
                    {
                        if (cancel.IsCancellationRequested) { node.Failed = true; return; }
                        FileEntry f = w.Files[i];
                        bool dirLink = (f.Attributes & Nt.AttrDirectory) != 0;
                        bool readOnly = (f.Attributes & Nt.AttrReadOnly) != 0 && !dirLink;
                        if (readOnly && !options.DeleteReadOnly)
                        {
                            KeepReadOnly(node, node.Path + "\\" + f.Name);
                            continue;
                        }
                        int st = options.Method == DeleteMethod.Win32Pfad
                            ? DeleteWin32(node.Path + "\\" + f.Name, dirLink)
                            : DeleteByName(node.Handle, f.Name, dirLink, readOnly);
                        if (st == Nt.StatusSharingViolation || st == Nt.StatusDeletePending)
                        {
                            Thread.Sleep(options.RetryDelayMs);   // z. B. Virenscanner prüft gerade die Datei
                            st = DeleteByName(node.Handle, f.Name, dirLink, readOnly);
                        }
                        for (int r = 0; Nt.IsServerBusy(st) && Wait(r); r++)
                            st = options.Method == DeleteMethod.Win32Pfad
                                ? DeleteWin32(node.Path + "\\" + f.Name, dirLink)
                                : DeleteByName(node.Handle, f.Name, dirLink, readOnly);
                        if (st == 0 || st == Nt.StatusObjectNameNotFound)
                        {
                            if (readOnly && st == 0) NoteReadOnly(node.Path + "\\" + f.Name, true);
                            if (dirLink) Interlocked.Increment(ref folders);
                            else
                            {
                                Interlocked.Increment(ref files);
                                Interlocked.Add(ref bytes, f.Size);
                            }
                        }
                        else
                        {
                            node.Failed = true;
                            AddError(node.Path + "\\" + f.Name, Nt.Message(st));
                        }
                    }
                }
                finally { Release(node); }
            }

            /// <summary>
            /// Öffnet ein Element relativ zum Ordner-Handle (bzw. per NT-Pfad bei root = 0) und löscht es.
            /// <paramref name="readOnly"/>: laut Ordnerliste schreibgeschützt.
            /// </summary>
            private int DeleteByName(IntPtr root, string name, bool isDirectoryLink, bool readOnly)
            {
                uint kind = isDirectoryLink ? 0 : Nt.FileNonDirectoryFile;
                if (options.Method == DeleteMethod.NtBeimSchliessen)
                {
                    int s = Nt.Open(root, name, Nt.Delete, kind | Nt.FileOpenReparsePoint | Nt.FileDeleteOnClose, out IntPtr hc);
                    if (s == 0) { Nt.NtClose(hc); return 0; }
                    if (s != Nt.StatusCannotDelete && !(s == Nt.StatusAccessDenied && readOnly)) return s;
                }

                int st = TryDelete(root, name, isDirectoryLink, kind);
                // Schreibschutz: lokal meldet NTFS STATUS_CANNOT_DELETE (falls IGNORE_READONLY nicht greift),
                // Samba-Server wie die FRITZ!Box-NAS dagegen „Zugriff verweigert“ – dann Schreibschutz aufheben
                // und erneut löschen. Bei „Zugriff verweigert“ nur, wenn die Datei wirklich schreibgeschützt ist.
                if (st == Nt.StatusCannotDelete || (st == Nt.StatusAccessDenied && readOnly))
                {
                    if (ClearReadOnly(root, name)) st = TryDelete(root, name, isDirectoryLink, kind);
                }
                return st;
            }

            private int TryDelete(IntPtr root, string name, bool isDirectoryLink, uint kind)
            {
                int st = Nt.Open(root, name, Nt.Delete | Nt.FileReadAttributes, kind | Nt.FileOpenReparsePoint, out IntPtr h);
                if (st == Nt.StatusFileIsADirectory && !isDirectoryLink)
                    st = Nt.Open(root, name, Nt.Delete | Nt.FileReadAttributes, Nt.FileOpenReparsePoint, out h);
                if (st != 0) return st;
                try { return SetDisposition(h, isDirectoryLink); }
                finally { Nt.NtClose(h); }
            }

            /// <summary>Hebt den Schreibschutz auf (Handle nur mit Attribut-Schreibrecht, ohne Löschrecht).</summary>
            private static bool ClearReadOnly(IntPtr root, string name)
            {
                int st = Nt.Open(root, name, Nt.FileReadAttributes | Nt.FileWriteAttributes, Nt.FileOpenReparsePoint, out IntPtr h);
                if (st != 0) return false;
                try { return Nt.SetAttributes(h, Nt.AttrNormal) == 0; }
                finally { Nt.NtClose(h); }
            }

            /// <summary>
            /// Pause vor dem erneuten Versuch Nr. <paramref name="attempt"/> bei überlastetem Server
            /// (wachsend 50 ms … 1,6 s, mit Zufallsanteil, damit nicht alle Threads gleichzeitig wiederkommen).
            /// false = keine weiteren Versuche (Abbruch oder Versuche erschöpft).
            /// </summary>
            private bool Wait(int attempt)
            {
                if (attempt >= BusyRetries || cancel.IsCancellationRequested) return false;
                if (attempt == 0) Throttle();
                int ms = 50 << attempt;
                lock (jitter) ms += jitter.Next(ms);
                return !cancel.WaitHandle.WaitOne(ms);
            }

            /// <summary>Halbiert die Zahl gleichzeitig arbeitender Threads (mindestens <see cref="MinThreads"/>).</summary>
            private void Throttle()
            {
                while (true)
                {
                    int l = Volatile.Read(ref limit);
                    int working = Math.Min(l, Math.Max(MinThreads, Volatile.Read(ref active)));
                    int next = Math.Max(MinThreads, working / 2);
                    if (next >= l || Interlocked.CompareExchange(ref limit, next, l) == l) return;
                }
            }

            private const int MinThreads = 4;
            private const int BusyRetries = 6;
            private readonly Random jitter = new Random();

            /// <summary>Setzt das Löschkennzeichen – bevorzugt mit POSIX-Semantik, sonst klassisch.</summary>
            private int SetDisposition(IntPtr h, bool isDirectory)
            {
                if (posix)
                {
                    int st = Nt.SetDeleteEx(h, Nt.DispositionDelete | Nt.DispositionPosixSemantics | Nt.DispositionIgnoreReadonly);
                    if (st != Nt.StatusInvalidParameter && st != Nt.StatusNotSupported && st != Nt.StatusInvalidInfoClass
                        && st != Nt.StatusNotImplemented)
                        return st;
                    posix = false;   // Dateisystem (FAT, manche Netzlaufwerke) kennt es nicht
                }
                return Nt.SetDelete(h);
            }

            private static int DeleteWin32(string path, bool isDirectoryLink)
            {
                string p = PathRules.LongPath(path);
                bool ok = isDirectoryLink ? RemoveDirectory(p) : Kernel32.DeleteFile(p);
                if (ok) return 0;
                int err = Marshal.GetLastWin32Error();
                return err == 2 ? Nt.StatusObjectNameNotFound : err == 32 ? Nt.StatusSharingViolation
                    : err == 5 ? Nt.StatusAccessDenied : unchecked((int)(0xC0070000 | (uint)err));
            }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "RemoveDirectoryW")]
            private static extern bool RemoveDirectory(string path);

            // ------------------------------------------------------------------ Fehler

            private void AddError(string path, string message)
            {
                Interlocked.Increment(ref errorCount);
                lock (errors)
                    if (errors.Count < MaxErrorsKept) errors.Add(new DeleteError(path, message));
            }
        }
    }
}
