using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using HubeSoft.Design;
using static HubeSoft.FastDelete.Texte;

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
            // im Programm gewählte Sprache bzw. Windows-Sprache; /lang:de|en|es|fr hat Vorrang
            args = Sprache.Start(args, AppInfo.SavedLanguage());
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
                if (jobPath == null) return Invalid(F("Vorgabe_NichtGefunden", o.JobArgument));
                try { job = DeleteJob.Load(jobPath); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return Invalid($"{jobPath}: {ex.Message.Trim()}"); }
            }
            job.Paths.AddRange(o.Paths);
            if (o.ModeGiven || jobPath == null) job.Mode = o.Mode;
            if (o.ParallelGiven) job.Parallel = o.Parallel;
            if (o.RetriesGiven) job.Retries = o.Retries;
            if (job.Paths.Count == 0) return Invalid(T("Con_KeinePfade"));

            if (o.SavePath != null) return SaveJob(job, o.SavePath);

            // Direkt angegebene Pfade streng prüfen (Tippfehler sollen auffallen);
            // in einer Vorgabe sind fehlende Pfade normal und werden übersprungen.
            if (jobPath == null)
            {
                List<string> paths;
                try { paths = CliOptions.PreparePaths(o.Paths); }
                catch (ArgumentException ex) { return Invalid(ex.Message); }
                if (paths.Count == 0) return Invalid(T("Con_PlatzhalterLeer"));
                foreach (string p in paths)
                {
                    string reason = PathRules.ProtectedReason(p);
                    if (reason != null) return Invalid($"{p}: {reason}");
                    if (!PathRules.Exists(p)) return Invalid(F("Con_NichtGefunden", p));
                }
                if (job.Mode == DeleteMode.Papierkorb)
                {
                    string noBin = paths.FirstOrDefault(p => !PathRules.CanRecycle(p));
                    if (noBin != null) return Invalid(F("Con_KeinPapierkorb", noBin));
                }
            }

            if (job.Mode == DeleteMode.Endgueltig && !o.Yes && !Confirm(job.Paths)) { Out(T("Con_Abgebrochen")); return ExitCanceled; }

            return Run(o, job, jobPath);
        }

        private static int SaveJob(DeleteJob job, string file)
        {
            try
            {
                job.Save(file);
                Out(F("Con_Gespeichert", Path.GetFullPath(file)));
                Out(F("Con_AusfuehrenMit", $"{AppInfo.CliName}.exe \"{Path.GetFullPath(file)}\" /yes"));
                return ExitOk;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                Err(F("Fehler_Zeile", F("Con_NichtSpeichern", ex.Message.Trim())));
                return ExitError;
            }
        }

        private static int Invalid(string message)
        {
            Err(F("Fehler_Zeile", message));
            Err(F("Con_Hilfe", AppInfo.CliName));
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
                    Out(F("Con_Eingetragen", ExplorerIntegration.MenuText));
                    Out(T("Con_Win11"));
                }
                else
                {
                    ExplorerIntegration.Uninstall();
                    Out(T("Status_KontextEntfernt"));
                }
                return ExitOk;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException
                                       || ex is InvalidOperationException)
            {
                Err(F("Fehler_Zeile", ex.Message.Trim()));
                return ExitError;
            }
        }

        private static bool Confirm(IList<string> paths)
        {
            if (Console.IsInputRedirected)
            {
                Err(F("Fehler_Zeile", T("Con_BrauchtJa")));
                return false;
            }
            Out(paths.Count == 1 ? T("Con_Endgueltig") : F("Con_EndgueltigMehrere", paths.Count));
            foreach (string p in paths.Take(10)) Out("  " + p);
            if (paths.Count > 10) Out("  " + F("Frage_Weitere", paths.Count - 10));
            Console.Out.Write(Plain(T("Con_Frage")));
            string answer = Console.ReadLine()?.Trim().ToLowerInvariant();
            // Ja-Wörter der aktiven Sprache; „y“/„yes“ gelten immer
            return answer != null && (T("Con_Ja").Split('|').Contains(answer) || answer == "y" || answer == "yes");
        }

        private static int Run(CliOptions o, DeleteJob job, string jobPath)
        {
            bool showProgress = !o.Quiet && !Console.IsOutputRedirected;
            if (jobPath != null && !o.Quiet)
                Out(F("Con_VorgabeZeile", jobPath, T(job.Mode == DeleteMode.Endgueltig ? "Modus_Endgueltig" : "Modus_Papierkorb")));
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
                string log = o.NoLog ? null : DeleteLog.Write(result, T("Aufruf_Befehlszeile"), jobPath);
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
                Err(F("Log_Fehler", Format.N(r.ErrorCount)));
                foreach (DeleteError e in r.Errors.Take(MaxErrorsShown))
                {
                    Err("  " + e.Path);
                    Err("    " + e.Message.Trim());
                }
                if (r.ErrorCount > MaxErrorsShown) Err("  " + F("Con_WeitereFehler", Format.N(r.ErrorCount - MaxErrorsShown)));
                Err("");
            }
            Out(r.Summary());
            if (log != null && !o.Quiet) Out(F("Con_Protokoll", log));
        }

        private static void Out(string text) => Console.Out.WriteLine(Plain(text));

        private static void Err(string text) => Console.Error.WriteLine(Plain(text));

        /// <summary>Die Konsole nutzt meist Codepage 850: typografische Zeichen durch einfache ersetzen.</summary>
        internal static string Plain(string text) => text
            .Replace('„', '"').Replace('“', '"').Replace('”', '"').Replace('›', '>')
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
                Write((p.Pass > 1 ? F("Durchlauf", p.Pass) : "") + (p.Recycling
                    ? F("Con_Papierkorb", p.ItemsDone, p.ItemsTotal, p.Current)
                    : F("Con_Fortschritt", Format.N(p.Files), Format.N(p.Folders), Format.Bytes(p.Bytes),
                        Format.N(p.Errors), Format.Rate(p.Done, p.Elapsed))));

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
