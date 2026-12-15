using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace HubeSoft.FastDelete.Cli
{
    /// <summary>
    /// HS-fDel.exe: Löschen ohne Fenster, mit Fortschritt und Ergebnis in der Konsole.
    /// Exitcodes: 0 = fehlerfrei, 1 = Fehler, 2 = abgebrochen, 3 = Aufruf/Pfad/Löschart ungültig.
    /// </summary>
    internal static class Program
    {
        private const int ExitOk = 0, ExitError = 1, ExitCanceled = 2, ExitInvalid = 3;
        private const int MaxErrorsShown = 20;

        private static int Main(string[] args)
        {
            CliOptions o = CliOptions.Parse(args);
            if (o.Help)
            {
                Out($"{AppInfo.CliName} ({AppInfo.Name} {AppInfo.Version}) - {AppInfo.Description} ({AppInfo.ProjectPage})");
                Out("");
                Console.Out.Write(Plain(CliOptions.Usage));
                return ExitOk;
            }
            if (o.Error != null) return Invalid(o.Error);

            if (o.ContextMenu != null) return ContextMenu(o.ContextMenu.Value);

            // Vorgabe laden; Schalter der Befehlszeile haben Vorrang
            string jobPath = null;
            var job = new DeleteJob();
            if (o.JobArgument != null)
            {
                jobPath = DeleteJob.Resolve(o.JobArgument);
                if (jobPath == null) return Invalid($"Die Vorgabe \"{o.JobArgument}\" wurde nicht gefunden.");
                try { job = DeleteJob.Load(jobPath); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return Invalid($"{jobPath}: {ex.Message.Trim()}"); }
            }
            job.Paths.AddRange(o.Paths);
            if (o.ModeGiven || jobPath == null) job.Mode = o.Mode;
            if (o.ParallelGiven) job.Parallel = o.Parallel;
            if (o.RetriesGiven) job.Retries = o.Retries;
            if (job.Paths.Count == 0) return Invalid("Die Vorgabe enthält keine Pfade.");

            if (o.SavePath != null) return SaveJob(job, o.SavePath);

            // Direkt angegebene Pfade streng prüfen (Tippfehler sollen auffallen);
            // in einer Vorgabe sind fehlende Pfade normal und werden übersprungen.
            if (jobPath == null)
            {
                List<string> paths;
                try { paths = CliOptions.PreparePaths(o.Paths); }
                catch (ArgumentException ex) { return Invalid(ex.Message); }
                if (paths.Count == 0) return Invalid("Zu den Platzhaltern wurde nichts gefunden.");
                foreach (string p in paths)
                {
                    string reason = PathRules.ProtectedReason(p);
                    if (reason != null) return Invalid($"{p}: {reason}");
                    if (!PathRules.Exists(p)) return Invalid($"{p}: nicht gefunden.");
                }
                if (job.Mode == DeleteMode.Papierkorb)
                {
                    string noBin = paths.FirstOrDefault(p => !PathRules.CanRecycle(p));
                    if (noBin != null)
                        return Invalid($"{noBin}: Auf Netzlaufwerken und Wechseldatenträgern gibt es keinen Papierkorb. " +
                                       "Zum endgültigen Löschen /permanent angeben.");
                }
            }

            if (job.Mode == DeleteMode.Endgueltig && !o.Yes && !Confirm(job.Paths)) { Out("Abgebrochen - nichts gelöscht."); return ExitCanceled; }

            return Run(o, job, jobPath);
        }

        private static int SaveJob(DeleteJob job, string file)
        {
            try
            {
                job.Save(file);
                Out("Vorgabe gespeichert: " + Path.GetFullPath(file));
                Out($"Ausführen mit:      {AppInfo.CliName}.exe \"{Path.GetFullPath(file)}\" /yes");
                return ExitOk;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                Err("Fehler: Die Vorgabe kann nicht gespeichert werden: " + ex.Message.Trim());
                return ExitError;
            }
        }

        private static int Invalid(string message)
        {
            Err("Fehler: " + message);
            Err($"Hilfe:  {AppInfo.CliName}.exe /?");
            return ExitInvalid;
        }

        private static int ContextMenu(bool on)
        {
            try
            {
                if (on)
                {
                    string gui = ExplorerIntegration.GuiExeNextTo(Assembly.GetExecutingAssembly().Location);
                    ExplorerIntegration.Install(gui);
                    Out($"Eingetragen: \"{ExplorerIntegration.MenuText}\" im Kontextmenü des Explorers.");
                    Out("Windows 11: unter \"Weitere Optionen anzeigen\" (Umschalt+F10).");
                }
                else
                {
                    ExplorerIntegration.Uninstall();
                    Out("Der Eintrag im Kontextmenü des Explorers wurde entfernt.");
                }
                return ExitOk;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException
                                       || ex is InvalidOperationException)
            {
                Err("Fehler: " + ex.Message.Trim());
                return ExitError;
            }
        }

        private static bool Confirm(IList<string> paths)
        {
            if (Console.IsInputRedirected)
            {
                Err("Fehler: Endgültiges Löschen ohne Konsole braucht /yes.");
                return false;
            }
            Out(paths.Count == 1 ? "Endgültig löschen:" : $"Endgültig löschen ({paths.Count} Elemente):");
            foreach (string p in paths.Take(10)) Out("  " + p);
            if (paths.Count > 10) Out($"  ... und {paths.Count - 10} weitere");
            Console.Out.Write(Plain("Das lässt sich nicht rückgängig machen. Fortfahren? (j/n) "));
            string answer = Console.ReadLine()?.Trim().ToLowerInvariant();
            return answer == "j" || answer == "ja" || answer == "y" || answer == "yes";
        }

        private static int Run(CliOptions o, DeleteJob job, string jobPath)
        {
            bool showProgress = !o.Quiet && !Console.IsOutputRedirected;
            if (jobPath != null && !o.Quiet)
                Out($"Vorgabe: {jobPath} ({(job.Mode == DeleteMode.Endgueltig ? "endgültig löschen" : "in den Papierkorb")})");
            using (var cts = new CancellationTokenSource())
            {
                // Strg+C beendet das Programm nicht hart, sondern bricht sauber ab (Exitcode 2)
                ConsoleCancelEventHandler onCancel = (s, e) =>
                {
                    e.Cancel = true;
                    if (!cts.IsCancellationRequested) cts.Cancel();
                };
                Console.CancelKeyPress += onCancel;
                var line = new ProgressLine(showProgress);
                RunResult result;
                try
                {
                    var options = new RunOptions
                    {
                        Mode = job.Mode, Parallel = job.Parallel, Method = o.Method, BatchSize = o.BatchSize, Retries = job.Retries,
                        DeleteReadOnly = o.DeleteReadOnly,
                        PermanentWithoutBin = false   // ohne Rückfrage nie stillschweigend endgültig
                    };
                    result = JobRunner.Run(job.Paths, options, line, cts.Token);
                }
                finally
                {
                    Console.CancelKeyPress -= onCancel;
                    line.Clear();
                }
                string log = o.NoLog ? null : DeleteLog.Write(result, "Befehlszeile", jobPath);
                PrintResult(o, result, log);
                return result.ExitCode;
            }
        }

        private static void PrintResult(CliOptions o, RunResult r, string log)
        {
            if (!o.Quiet || r.ExitCode != 0)
                foreach (EntryResult e in r.Entries.Where(e => e.Status != EntryStatus.Erledigt || r.Entries.Count > 1))
                    (e.Status == EntryStatus.Fehler ? (Action<string>)Err : Out)($"  {e.Entry}: {e.Text}");
            if (r.Errors.Count > 0)
            {
                Err($"Fehler ({Format.N(r.ErrorCount)}):");
                foreach (DeleteError e in r.Errors.Take(MaxErrorsShown))
                {
                    Err("  " + e.Path);
                    Err("    " + e.Message.Trim());
                }
                if (r.ErrorCount > MaxErrorsShown) Err($"  ... und {Format.N(r.ErrorCount - MaxErrorsShown)} weitere, siehe Protokoll.");
                Err("");
            }
            Out(r.Summary());
            if (log != null && !o.Quiet) Out("Protokoll: " + log);
        }

        private static void Out(string text) => Console.Out.WriteLine(Plain(text));

        private static void Err(string text) => Console.Error.WriteLine(Plain(text));

        /// <summary>Die Konsole nutzt meist Codepage 850: typografische Zeichen durch einfache ersetzen.</summary>
        internal static string Plain(string text) => text
            .Replace('„', '"').Replace('“', '"').Replace('”', '"')
            .Replace('‚', '\'').Replace('‘', '\'').Replace('’', '\'')
            .Replace('–', '-').Replace('—', '-').Replace("…", "...").Replace('·', '-');

        /// <summary>
        /// Fortschritt in einer Zeile, die per \r überschrieben wird. Die Engine meldet gedrosselt aus
        /// einem Zeitgeber – daher kein Progress&lt;T&gt;, und Schreiben unter Sperre.
        /// </summary>
        private sealed class ProgressLine : IProgress<RunProgress>
        {
            private readonly bool enabled;
            private int lastLength;
            private bool cleared;

            public ProgressLine(bool enabled) { this.enabled = enabled; }

            public void Report(RunProgress p) =>
                Write((p.Pass > 1 ? $"Durchlauf {p.Pass}: " : "") + (p.Recycling
                    ? $"Papierkorb: {p.ItemsDone} von {p.ItemsTotal} - {p.Current}"
                    : $"{Format.N(p.Files)} Dateien, {Format.N(p.Folders)} Ordner gelöscht ({Format.Bytes(p.Bytes)}), " +
                      $"{Format.N(p.Errors)} Fehler - {Format.Rate(p.Done, p.Elapsed)}"));

            private void Write(string text)
            {
                if (!enabled) return;
                lock (this)
                {
                    if (cleared) return;
                    int width;
                    try { width = Math.Max(20, Console.WindowWidth - 1); } catch (IOException) { width = 79; }
                    text = Plain(text);
                    if (text.Length > width) text = text.Substring(0, width);
                    Console.Out.Write("\r" + text.PadRight(Math.Max(lastLength, text.Length)));
                    lastLength = text.Length;
                }
            }

            public void Clear()
            {
                lock (this)
                {
                    cleared = true;
                    if (!enabled || lastLength == 0) return;
                    Console.Out.Write("\r" + new string(' ', lastLength) + "\r");
                    lastLength = 0;
                }
            }
        }
    }
}
