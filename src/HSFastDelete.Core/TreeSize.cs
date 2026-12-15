using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Ermittelt die Größe eines Ordnerbaums parallel per NtQueryDirectoryFile (für die $I-Datei des
    /// Papierkorbs). Verknüpfungen (Junctions, Symlinks) werden nicht betreten.
    /// </summary>
    internal static unsafe class TreeSize
    {
        private const int BufferSize = 64 * 1024;

        public static long Of(string fullPath, int degree, CancellationToken cancel)
        {
            var stack = new Stack<string>();
            stack.Push(Nt.NtPath(fullPath));
            long total = 0;
            int active = 0;

            void Work()
            {
                IntPtr buffer = Marshal.AllocHGlobal(BufferSize);
                var found = new List<string>();
                try
                {
                    while (true)
                    {
                        string dir;
                        lock (stack)
                        {
                            while (stack.Count == 0 && active > 0 && !cancel.IsCancellationRequested) Monitor.Wait(stack, 200);
                            if (stack.Count == 0 || cancel.IsCancellationRequested) { Monitor.PulseAll(stack); return; }
                            dir = stack.Pop();
                            active++;
                        }
                        found.Clear();
                        long sum = ReadDir(dir, buffer, found);
                        Interlocked.Add(ref total, sum);
                        lock (stack)
                        {
                            foreach (string f in found) stack.Push(f);
                            active--;
                            Monitor.PulseAll(stack);
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }

            degree = Math.Max(1, Math.Min(64, degree));
            var threads = new Thread[degree - 1];
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new Thread(Work, 256 * 1024) { IsBackground = true, Name = "HS-FastDelete Größe " + (i + 2) };
                threads[i].Start();
            }
            Work();
            foreach (Thread t in threads) t.Join();
            return total;
        }

        private static long ReadDir(string ntDir, IntPtr buffer, List<string> subdirs)
        {
            int st = Nt.Open(IntPtr.Zero, ntDir, Nt.FileListDirectory | Nt.Synchronize,
                Nt.FileDirectoryFile | Nt.FileSynchronousIoNonAlert | Nt.FileOpenReparsePoint, out IntPtr h);
            if (st != 0) return 0;
            long sum = 0;
            try
            {
                bool restart = true;
                while (true)
                {
                    st = Nt.NtQueryDirectoryFile(h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out _, (void*)buffer, BufferSize,
                        Nt.FileFullDirectoryInformation, 0, null, (byte)(restart ? 1 : 0));
                    restart = false;
                    if (st != 0) break;
                    byte* p = (byte*)buffer;
                    while (true)
                    {
                        uint next = *(uint*)p;
                        uint attr = *(uint*)(p + 56);
                        int nameLen = (int)(*(uint*)(p + 60) / 2);
                        uint tag = *(uint*)(p + 64);
                        char* name = (char*)(p + 68);
                        bool dot = name[0] == '.' && (nameLen == 1 || (nameLen == 2 && name[1] == '.'));
                        if (!dot)
                        {
                            bool isDir = (attr & Nt.AttrDirectory) != 0;
                            bool isLink = (attr & Nt.AttrReparsePoint) != 0 && Nt.IsNameSurrogate(tag);
                            if (isDir && !isLink) subdirs.Add(ntDir + "\\" + new string(name, 0, nameLen));
                            else if (!isDir) sum += *(long*)(p + 40);
                        }
                        if (next == 0) break;
                        p += next;
                    }
                }
            }
            finally { Nt.NtClose(h); }
            return sum;
        }
    }
}
