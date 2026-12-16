using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Windows.Forms;
using HubeSoft.Design;
using static HubeSoft.FastDelete.Texte;

namespace HubeSoft.FastDelete
{
    internal static class Program
    {
        /// <summary>Hilfe zur Befehlszeile der Oberfläche in der aktiven Sprache.</summary>
        public static string HelpText => T("Hilfe_Text");

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // gespeicherte bzw. Windows-Sprache; /lang:de|en|es|fr hat Vorrang
            args = Sprache.Start(args, Settings.LoadLanguage());

            bool fromExplorer = args.Any(a => IsSwitch(a, "explorer"));
            if (args.Any(a => a == "?" || IsSwitch(a, "?") || IsSwitch(a, "h")))
            {
                MessageBox.Show(HelpText, F("Hilfe_Titel", AppInfo.Name), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                            MessageBox.Show(F("Vorgabe_NichtGefunden", jobArg), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return 3;
                    }
                    paths = paths.Where(p => !ReferenceEquals(p, jobArg)).ToArray();
                }
                else if (auto)
                {
                    MessageBox.Show(T("Auto_BrauchtVorgabe") + "\n\n" + HelpText, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
