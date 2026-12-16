using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    /// <summary>Ergebnisart je Eintrag (passt zu den Statusfarben der Oberfläche).</summary>
    /// <remarks>Teilweise = gelöscht bis auf schreibgeschützte Dateien (gewollt, kein Fehler).</remarks>
    public enum EntryStatus { Erledigt, Uebersprungen, Fehler, Abgebrochen, Teilweise }

    /// <summary>Ergebnis eines Eintrags, so wie er im Fenster bzw. in der Vorgabe steht (ggf. mit Platzhaltern).</summary>
    public sealed class EntryResult
    {
        public EntryResult(string entry) { Entry = entry; }
        public string Entry { get; }
        public EntryStatus Status { get; set; }
        /// <summary>Ergebnistext in der aktiven Sprache (wird bei jedem Zugriff neu erzeugt).</summary>
        public string Text => TextSource?.Invoke();
        internal Func<string> TextSource { get; set; }
        /// <summary>Tatsächlich bearbeitete Pfade (nach dem Auflösen der Platzhalter).</summary>
        public List<string> Paths { get; } = new List<string>();
        /// <summary>Fehler beim Löschen selbst (ein weiterer Durchlauf kann helfen) – nicht z. B. „geschützt“.</summary>
        public bool Retryable { get; internal set; }
        /// <summary>Stehen gelassene schreibgeschützte Dateien (Status <see cref="EntryStatus.Teilweise"/>).</summary>
        public int ReadOnlyKept { get; internal set; }
    }

    public sealed class RunOptions
    {
        public DeleteMode Mode { get; set; } = DeleteMode.Papierkorb;
        public int Parallel { get; set; }
        /// <summary>Fenster für Rückfragen von Windows beim Papierkorb (0 = keins).</summary>
        public IntPtr Owner { get; set; }
        /// <summary>Elemente ohne Papierkorb (Netz, Wechseldatenträger) endgültig löschen – nur nach Rückfrage setzen.</summary>
        public bool PermanentWithoutBin { get; set; }
        public DeleteMethod Method { get; set; } = DeleteMethod.NtRelativ;
        public int BatchSize { get; set; } = 1024;
        /// <summary>Weitere Durchläufe nach Fehlern (0 bis <see cref="JobRunner.MaxRetries"/>), bis keine Fehler mehr auftreten.</summary>
        public int Retries { get; set; }
        /// <summary>Pause vor jedem weiteren Durchlauf.</summary>
        public int RetryPauseMs { get; set; } = 1000;
        /// <summary>Schreibgeschützte Dateien endgültig löschen (Schreibschutz aufheben); Standard: stehen lassen.</summary>
        public bool DeleteReadOnly { get; set; }
    }

    /// <summary>Zwischenstand eines Laufs (Papierkorb- und Löschphase zusammengefasst).</summary>
    public sealed class RunProgress
    {
        public bool Recycling { get; internal set; }
        public long Files { get; internal set; }
        public long Folders { get; internal set; }
        public long Bytes { get; internal set; }
        public long Errors { get; internal set; }
        public long Found { get; internal set; }
        public long Done => Files + Folders;
        public int ItemsDone { get; internal set; }
        public int ItemsTotal { get; internal set; }
        public string Current { get; internal set; }
        public TimeSpan Elapsed { get; internal set; }
        /// <summary>Nummer des Durchlaufs (1 = Erstlauf).</summary>
        public int Pass { get; internal set; } = 1;
    }

    public sealed class RunResult
    {
        public List<EntryResult> Entries { get; } = new List<EntryResult>();
        public DeleteMode Mode { get; set; }
        public long Files { get; set; }
        public long Folders { get; set; }
        public long Bytes { get; set; }
        /// <summary>In den Papierkorb verschobene Elemente.</summary>
        public long Recycled { get; set; }
        /// <summary>Endgültig gelöschte Elemente (Wurzeln), auch wenn die Löschart „Papierkorb“ war.</summary>
        public bool AnyPermanent { get; set; }
        public int Threads { get; set; }
        public List<DeleteError> Errors { get; } = new List<DeleteError>();
        public long ErrorCount { get; set; }
        /// <summary>Schreibgeschützte Dateien beim endgültigen Löschen (gelöscht oder stehen gelassen).</summary>
        public List<ReadOnlyFile> ReadOnlyFiles { get; } = new List<ReadOnlyFile>();
        public long ReadOnlyCount { get; set; }
        /// <summary>Stehen gelassene schreibgeschützte Dateien (nach dem letzten Durchlauf).</summary>
        public long ReadOnlyKeptCount { get; set; }
        /// <summary>War „schreibgeschützte Dateien löschen“ eingeschaltet?</summary>
        public bool DeleteReadOnly { get; set; }
        public bool Canceled { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        /// <summary>Anzahl Durchläufe (1 = nur der Erstlauf).</summary>
        public int Passes { get; set; } = 1;
        /// <summary>Fehler im Erstlauf (nur aussagekräftig bei <see cref="Passes"/> &gt; 1).</summary>
        public long FirstPassErrors { get; set; }
        public TimeSpan Elapsed => End - Start;

        /// <summary>0 = fehlerfrei (Übersprungenes zählt nicht), 1 = mit Fehlern, 2 = abgebrochen.</summary>
        public int ExitCode => Canceled ? 2 : (ErrorCount > 0 || Entries.Any(e => e.Status == EntryStatus.Fehler)) ? 1 : 0;

        public string Summary()
        {
            var parts = new List<string>();
            if (Recycled > 0) parts.Add(F(Recycled == 1 ? "Sum_EinElement" : "Sum_Elemente", Format.N(Recycled)));
            if (AnyPermanent)
                parts.Add(F("Sum_Endgueltig", Format.N(Files), T(Files == 1 ? "Wort_Datei" : "Wort_Dateien"),
                    Format.N(Folders), T(Folders == 1 ? "Wort_EinOrdner" : "Wort_Ordner"), Format.Bytes(Bytes)));
            if (ReadOnlyKeptCount > 0)
                parts.Add(F(ReadOnlyKeptCount == 1 ? "Sum_EineGeschuetzte" : "Sum_Geschuetzte", Format.N(ReadOnlyKeptCount)));
            int skipped = Entries.Count(e => e.Status == EntryStatus.Uebersprungen);
            if (skipped > 0) parts.Add(F(skipped == 1 ? "Sum_EinFehlend" : "Sum_Fehlend", skipped));
            long errors = Math.Max(ErrorCount, Entries.Count(e => e.Status == EntryStatus.Fehler));
            if (errors > 0) parts.Add(F(errors == 1 ? "Sum_EinFehler" : "Sum_Fehler", Format.N(errors)));
            string what = parts.Count > 0 ? string.Join(", ", parts) : T("Sum_Nichts");
            string text = Passes > 1
                ? F("Sum_InDurchlaeufen", what, Format.Duration(Elapsed), Passes)
                : F("Sum_In", what, Format.Duration(Elapsed));
            return Canceled ? F("Sum_Abgebrochen", text) : text;
        }
    }

    /// <summary>
    /// Führt einen Löschlauf über Einträge aus (Oberfläche, Befehlszeile, Vorgaben): Platzhalter auflösen,
    /// nicht Vorhandenes überspringen, Geschütztes ablehnen, verschachtelte Pfade zusammenfassen,
    /// aufteilen in Papierkorb und endgültig, Ergebnisse je Eintrag zurückmelden.
    /// </summary>
    public static class JobRunner
    {
        /// <summary>Höchstzahl weiterer Durchläufe nach Fehlern.</summary>
        public const int MaxRetries = 100;

        /// <summary>
        /// Erstlauf und – falls <see cref="RunOptions.Retries"/> &gt; 0 – weitere Durchläufe für die Einträge,
        /// bei denen das Löschen Fehler hatte, bis keine mehr auftreten. Die Summen zählen alle Durchläufe,
        /// die Fehlerliste zeigt den letzten.
        /// </summary>
        public static RunResult Run(IReadOnlyList<string> entries, RunOptions o, IProgress<RunProgress> progress, CancellationToken cancel)
        {
            int retries = Math.Max(0, Math.Min(MaxRetries, o.Retries));
            RunResult total = RunPass(entries, o, ForPass(progress, 1), cancel);
            total.FirstPassErrors = ErrorsOf(total);
            for (int pass = 2; pass <= retries + 1; pass++)
            {
                List<EntryResult> retry = total.Entries.Where(e => e.Status == EntryStatus.Fehler && e.Retryable).ToList();
                if (retry.Count == 0 || total.Canceled) break;
                if (o.RetryPauseMs > 0 && cancel.WaitHandle.WaitOne(o.RetryPauseMs)) { total.Canceled = true; break; }
                if (cancel.IsCancellationRequested) { total.Canceled = true; break; }

                RunResult next = RunPass(retry.Select(e => e.Entry).ToList(), o, ForPass(progress, pass), cancel);
                total.Passes = pass;
                total.Files += next.Files;
                total.Folders += next.Folders;
                total.Bytes += next.Bytes;
                total.Recycled += next.Recycled;
                total.AnyPermanent |= next.AnyPermanent;
                total.Threads = Math.Max(total.Threads, next.Threads);
                total.Errors.Clear();
                total.Errors.AddRange(next.Errors);
                total.ErrorCount = next.ErrorCount;
                MergeReadOnly(total, next, o.DeleteReadOnly);
                total.Canceled = next.Canceled;
                for (int i = 0; i < retry.Count; i++)
                {
                    EntryResult e = retry[i], n = next.Entries[i];
                    if (n.Status == EntryStatus.Uebersprungen)
                    {
                        // inzwischen ganz verschwunden (z. B. von anderer Seite gelöscht)
                        e.Status = EntryStatus.Erledigt;
                        e.TextSource = () => T("Job_NichtMehr");
                        e.Retryable = false;
                        continue;
                    }
                    e.Status = n.Status;
                    int durchlauf = pass;
                    e.TextSource = n.Status == EntryStatus.Erledigt ? () => F("Job_ImDurchlauf", n.Text, durchlauf) : n.TextSource;
                    e.Retryable = n.Retryable;
                }
            }
            total.End = DateTime.Now;
            return total;
        }

        /// <summary>Schreibgeschützte Dateien zweier Durchläufe zusammenführen (gleicher Pfad: letzter Stand zählt).</summary>
        private static void MergeReadOnly(RunResult total, RunResult next, bool deleteReadOnly)
        {
            var byPath = new Dictionary<string, ReadOnlyFile>(StringComparer.OrdinalIgnoreCase);
            foreach (ReadOnlyFile f in total.ReadOnlyFiles.Concat(next.ReadOnlyFiles)) byPath[f.Path] = f;
            total.ReadOnlyFiles.Clear();
            total.ReadOnlyFiles.AddRange(byPath.Values);
            total.ReadOnlyCount = Math.Max(byPath.Count, Math.Max(total.ReadOnlyCount, next.ReadOnlyCount));
            // ohne Option bleiben alle schreibgeschützten Dateien stehen, mit Option keine
            total.ReadOnlyKeptCount = deleteReadOnly ? 0 : total.ReadOnlyCount;
        }

        private static long ErrorsOf(RunResult r) => Math.Max(r.ErrorCount, r.Entries.Count(e => e.Status == EntryStatus.Fehler));

        private static IProgress<RunProgress> ForPass(IProgress<RunProgress> progress, int pass) =>
            progress == null ? null : new Relay<RunProgress>(x => { x.Pass = pass; progress.Report(x); });

        private static RunResult RunPass(IReadOnlyList<string> entries, RunOptions o, IProgress<RunProgress> progress, CancellationToken cancel)
        {
            var result = new RunResult { Mode = o.Mode, Start = DateTime.Now, DeleteReadOnly = o.DeleteReadOnly };
            var owners = new Dictionary<string, EntryResult>(StringComparer.OrdinalIgnoreCase);   // Pfad → Eintrag

            // 1. Einträge auflösen und prüfen
            foreach (string entry in entries)
            {
                var er = new EntryResult(entry);
                result.Entries.Add(er);
                List<string> expanded;
                try { expanded = PathRules.ExpandWildcards(entry).Select(PathRules.Normalize).ToList(); }
                catch (Exception ex) when (ex is ArgumentException || ex is System.IO.IOException || ex is UnauthorizedAccessException
                                           || ex is NotSupportedException || ex is System.Security.SecurityException)
                {
                    string message = ex.Message.Trim();
                    Fail(er, () => message);
                    continue;
                }
                var existing = expanded.Where(PathRules.Exists).ToList();
                if (existing.Count == 0) { er.Status = EntryStatus.Uebersprungen; er.TextSource = () => T("Job_NichtVorhanden"); continue; }
                foreach (string p in existing)
                {
                    string reason = PathRules.ProtectedReason(p);
                    if (reason != null) { Fail(er, () => F("Job_Geschuetzt", PathRules.ProtectedReason(p))); continue; }
                    if (!owners.ContainsKey(p)) { owners[p] = er; er.Paths.Add(p); }
                }
            }

            // 2. Verschachtelte Pfade: liegt ein Pfad in einem anderen, genügt der äußere
            List<string> all = owners.Keys.ToList();
            var covered = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string p in all)
            {
                string outer = all.FirstOrDefault(q => !q.Equals(p, StringComparison.OrdinalIgnoreCase)
                    && p.StartsWith(q.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
                if (outer != null) covered[p] = outer;
            }
            List<string> roots = all.Where(p => !covered.ContainsKey(p)).ToList();

            // 3. Aufteilen
            var recycle = new List<string>();
            var permanent = new List<string>();
            foreach (string p in roots)
            {
                if (o.Mode == DeleteMode.Endgueltig) permanent.Add(p);
                else if (PathRules.CanRecycle(p)) recycle.Add(p);
                else if (o.PermanentWithoutBin) permanent.Add(p);
                else Fail(owners[p], () => T("Job_KeinPapierkorb"));
            }

            // 4. Ausführen
            var itemResults = new Dictionary<string, ItemResult>(StringComparer.OrdinalIgnoreCase);
            var recycledPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            DateTime t0 = DateTime.Now;
            if (recycle.Count > 0 && !cancel.IsCancellationRequested)
            {
                var p = progress == null ? null : new Relay<RecycleProgress>(x => progress.Report(new RunProgress
                {
                    Recycling = true, ItemsDone = x.ItemsDone, ItemsTotal = x.ItemsTotal, Current = x.Current, Elapsed = DateTime.Now - t0
                }));
                DeleteResult r = RecycleBin.Run(recycle, o.Parallel, o.Owner, p, cancel);
                Take(result, r, itemResults);
                foreach (ItemResult i in r.Items) if (i.Deleted) { result.Recycled++; recycledPaths.Add(i.Path); }
            }
            if (permanent.Count > 0 && !cancel.IsCancellationRequested)
            {
                var p = progress == null ? null : new Relay<DeleteProgress>(x => progress.Report(new RunProgress
                {
                    Files = x.Files, Folders = x.Folders, Bytes = x.Bytes, Errors = x.Errors, Found = x.Found,
                    ItemsDone = x.ItemsDone, ItemsTotal = x.ItemsTotal, Current = x.Current, Elapsed = x.Elapsed
                }));
                var options = new DeleteOptions { Parallel = o.Parallel, Method = o.Method, BatchSize = o.BatchSize, DeleteReadOnly = o.DeleteReadOnly };
                DeleteResult r = DeleteEngine.Run(permanent, options, p, cancel);
                Take(result, r, itemResults);
                result.Files = r.Files;
                result.Folders = r.Folders;
                result.Bytes = r.Bytes;
                result.Threads = r.Threads;
                result.AnyPermanent = true;
                result.ReadOnlyFiles.AddRange(r.ReadOnlyFiles);
                result.ReadOnlyCount = r.ReadOnlyCount;
                result.ReadOnlyKeptCount = o.DeleteReadOnly ? 0 : r.ReadOnlyCount;
            }
            result.Canceled = cancel.IsCancellationRequested;

            // 5. Ergebnis je Eintrag
            foreach (EntryResult er in result.Entries)
            {
                if (er.Status == EntryStatus.Uebersprungen || er.Paths.Count == 0) { if (er.TextSource == null) Fail(er, () => T("Job_Nichts")); continue; }
                int ok = 0, bin = 0, kept = 0;
                Func<string> error = null;
                bool canceled = false;
                foreach (string p in er.Paths)
                {
                    string root = covered.TryGetValue(p, out string outer) ? outer : p;
                    if (itemResults.TryGetValue(root, out ItemResult ir))
                    {
                        if (ir.Deleted) { ok++; if (recycledPaths.Contains(root)) bin++; }
                        else if (ir.Aborted) canceled = true;
                        else if (ir.ErrorText == null && ir.ReadOnlyKept > 0) kept += ir.ReadOnlyKept;
                        else error = error ?? ir.ErrorText;
                    }
                    else if (result.Canceled) canceled = true;
                    else if (er.Status != EntryStatus.Fehler) error = error ?? (() => T("Job_NichtBearbeitet"));
                }
                if (er.Status == EntryStatus.Fehler && ok == 0) continue;   // z. B. kein Papierkorb, geschützt
                if (error != null) { Fail(er, error); er.Retryable = true; }
                else if (canceled) { er.Status = EntryStatus.Abgebrochen; er.TextSource = () => T("Job_Abgebrochen"); }
                else if (kept > 0)
                {
                    er.Status = EntryStatus.Teilweise;
                    er.ReadOnlyKept = kept;
                    int stehen = kept;
                    er.TextSource = () => F(stehen == 1 ? "Sum_EineGeschuetzte" : "Sum_Geschuetzte", Format.N(stehen));
                }
                else
                {
                    er.Status = EntryStatus.Erledigt;
                    string what = bin == ok ? "Job_Papierkorb" : bin == 0 ? "Job_Endgueltig" : "Job_Gemischt";
                    int anzahl = ok;
                    er.TextSource = () => anzahl == 1 ? T(what) : F("Job_Elemente", anzahl, T(what));
                }
            }
            result.End = DateTime.Now;
            return result;
        }

        private static void Fail(EntryResult er, Func<string> text)
        {
            if (er.Status == EntryStatus.Fehler && er.TextSource != null) return;   // erster Fehler bleibt stehen
            er.Status = EntryStatus.Fehler;
            er.TextSource = text;
        }

        private static void Take(RunResult total, DeleteResult r, Dictionary<string, ItemResult> items)
        {
            total.Errors.AddRange(r.Errors);
            total.ErrorCount += r.ErrorCount;
            foreach (ItemResult i in r.Items)
            {
                string key;
                try { key = PathRules.Normalize(i.Path); } catch { key = i.Path; }
                items[key] = i;
            }
        }

        /// <summary>Leitet Fortschritt synchron weiter (der Empfänger entscheidet über den Thread).</summary>
        private sealed class Relay<T> : IProgress<T>
        {
            private readonly Action<T> action;
            public Relay(Action<T> action) { this.action = action; }
            public void Report(T value) => action(value);
        }
    }
}
