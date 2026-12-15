using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Windows.Forms;

namespace HubeSoft.FastDelete
{
    internal static class Program
    {
        public const string HelpText =
            "Aufruf:  HS-FastDelete.exe [Pfad ...]\n" +
            "         HS-FastDelete.exe Vorgabe.fdel [/auto]\n\n" +
            "ohne Parameter\töffnet die zuletzt verwendete Vorgabe (falls vorhanden).\n" +
            "Pfad ...\t\töffnet das Fenster mit diesen Dateien und Ordnern;\n" +
            "\t\tgelöscht wird erst nach Klick auf „Löschen“.\n" +
            "Vorgabe.fdel\töffnet eine gespeicherte Vorgabe.\n" +
            "Vorgabe.fdel /auto\tführt die Vorgabe sofort ohne Rückfrage aus und schließt\n" +
            "\t\tdas Fenster danach – z. B. für die Windows-Aufgabenplanung.\n\n" +
            "Exitcodes: 0 = fehlerfrei, 1 = mit Fehlern, 2 = abgebrochen, 3 = Vorgabe ungültig.\n\n" +
            "Ohne Fenster (für Skripte) gibt es die Befehlszeile:\n" +
            "HS-fDel.exe <Pfad> [/permanent] [/yes] … (Hilfe: HS-fDel.exe /?)";

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool fromExplorer = args.Any(a => IsSwitch(a, "explorer"));
            if (args.Any(a => a == "?" || IsSwitch(a, "?") || IsSwitch(a, "h")))
            {
                MessageBox.Show(HelpText, AppInfo.Name + " – Hilfe", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            bool auto = args.Any(a => IsSwitch(a, "auto"));
            string[] paths = args.Where(a => !(a.StartsWith("/") && a.Length > 1)).Select(a => a.Trim('"')).Where(a => a.Length > 0).ToArray();

            if (!fromExplorer)
            {
                // Vorgabe als Parameter (auch per Doppelklick auf eine .fdel-Datei)
                string jobArg = paths.FirstOrDefault(DeleteJob.IsJobFile);
                string job = null;
                if (jobArg != null)
                {
                    job = DeleteJob.Resolve(jobArg);
                    if (job == null)
                    {
                        if (!auto)
                            MessageBox.Show($"Die Vorgabe „{jobArg}“ wurde nicht gefunden.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return 3;
                    }
                    paths = paths.Where(p => !ReferenceEquals(p, jobArg)).ToArray();
                }
                else if (auto)
                {
                    MessageBox.Show("/auto braucht eine Vorgabe (*.fdel).\n\n" + HelpText, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 3;
                }
                else if (paths.Length == 0)
                    job = Settings.LoadLastJob();   // manueller Start: zuletzt verwendete Vorgabe wieder öffnen
                return RunForm(paths, false, null, job, auto);
            }

            // Explorer: alle gleichzeitig gestarteten Aufrufe in einem Fenster sammeln
            using (SingleInstance instance = SingleInstance.Claim(paths))
            {
                if (instance == null) return 0;   // Pfade wurden an das offene Fenster übergeben
                var received = new ConcurrentQueue<string>(paths);
                Action<string[]> collect = p => { foreach (string x in p) received.Enqueue(x); };
                instance.PathsReceived += collect;
                instance.WaitForQuiet(quietMs: 350, maxMs: 4000);
                instance.PathsReceived -= collect;
                return RunForm(received.ToArray(), true, instance, null, false);   // nie eine Vorgabe
            }
        }

        private static int RunForm(string[] paths, bool fromExplorer, SingleInstance instance, string job, bool auto)
        {
            using (var form = new MainForm(paths, fromExplorer, job, auto))
            {
                if (instance != null)
                    instance.PathsReceived += p =>
                    {
                        // später ausgewählte Elemente kommen in das offene Fenster
                        if (form.IsHandleCreated) form.BeginInvoke(new Action(() => form.AddFromExplorer(p)));
                    };
                Application.Run(form);
                return form.ExitCode;
            }
        }

        private static bool IsSwitch(string arg, string name) =>
            arg != null && (arg.StartsWith("/") || arg.StartsWith("-")) &&
            arg.Substring(1).Equals(name, StringComparison.OrdinalIgnoreCase);
    }
}
