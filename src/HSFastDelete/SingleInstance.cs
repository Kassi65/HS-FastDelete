using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Bei Mehrfachauswahl im Explorer startet Windows das Programm einmal je Element. Die erste
    /// Instanz wird „Sammler“: Sie öffnet eine Named Pipe, die weiteren schicken ihre Pfade dorthin
    /// und beenden sich sofort. So erscheint ein einziges Fenster mit allen Elementen.
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        private static readonly string Id = $"HubeSoft.{AppInfo.Name}.Explorer.{System.Diagnostics.Process.GetCurrentProcess().SessionId}";
        private readonly Mutex mutex;
        private readonly Thread server;
        private volatile bool stopped;
        private long lastReceived = DateTime.UtcNow.Ticks;

        /// <summary>Wird im Pipe-Thread aufgerufen, wenn eine weitere Instanz Pfade schickt.</summary>
        public event Action<string[]> PathsReceived;

        private SingleInstance(Mutex mutex)
        {
            this.mutex = mutex;
            server = new Thread(Serve) { IsBackground = true, Name = "HS-FastDelete Sammler" };
            server.Start();
        }

        /// <summary>
        /// Wird diese Instanz Sammler, kommt ein Objekt zurück; sonst wurden die Pfade an den Sammler
        /// übergeben (dann null zurück, das Programm soll sich beenden).
        /// </summary>
        public static SingleInstance Claim(string[] paths)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var m = new Mutex(true, Id, out bool created);
                if (created) return new SingleInstance(m);
                m.Dispose();
                if (Send(paths)) return null;
                Thread.Sleep(100);   // Sammler beendet sich gerade → erneut versuchen
            }
            return null;
        }

        private static bool Send(string[] paths)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", Id, PipeDirection.Out))
                {
                    c.Connect(3000);
                    byte[] data = Encoding.UTF8.GetBytes(string.Join("\n", paths));
                    c.Write(data, 0, data.Length);
                    c.Flush();
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is TimeoutException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private void Serve()
        {
            while (!stopped)
            {
                try
                {
                    using (var s = new NamedPipeServerStream(Id, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.None))
                    {
                        s.WaitForConnection();
                        if (stopped) return;
                        using (var r = new StreamReader(s, Encoding.UTF8))
                        {
                            var list = new List<string>();
                            string line;
                            while ((line = r.ReadLine()) != null)
                                if (line.Trim().Length > 0) list.Add(line.Trim());
                            Interlocked.Exchange(ref lastReceived, DateTime.UtcNow.Ticks);
                            if (list.Count > 0) PathsReceived?.Invoke(list.ToArray());
                        }
                    }
                }
                catch (IOException) { /* Verbindung abgebrochen – weiter warten */ }
            }
        }

        /// <summary>Wartet, bis eine kurze Zeit lang keine weiteren Pfade mehr kommen (höchstens <paramref name="maxMs"/>).</summary>
        public void WaitForQuiet(int quietMs, int maxMs)
        {
            var start = DateTime.UtcNow;
            Interlocked.Exchange(ref lastReceived, DateTime.UtcNow.Ticks);
            while ((DateTime.UtcNow - start).TotalMilliseconds < maxMs
                   && (DateTime.UtcNow - new DateTime(Interlocked.Read(ref lastReceived))).TotalMilliseconds < quietMs)
                Thread.Sleep(30);
        }

        public void Dispose()
        {
            stopped = true;
            try { using (var c = new NamedPipeClientStream(".", Id, PipeDirection.Out)) c.Connect(200); }   // Serve aufwecken
            catch (Exception ex) when (ex is IOException || ex is TimeoutException) { }
            try { mutex.ReleaseMutex(); } catch (ApplicationException) { }
            mutex.Dispose();
        }
    }
}
