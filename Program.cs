using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace AcerRgbWindows
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "AcerRgbWindowsSingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "Acer RGB Controller is already running (check the system tray).",
                        "Acer RGB Controller",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                if (IsProcessRunningWithPrefix("AcerLedRunner"))
                {
                    MessageBox.Show(
                        "Acer Control Center LED Runner (AcerLedRunner.exe) is currently running.\n\n" +
                        "Please exit it from the system tray (or click Disable Patch in ControlCenterPatcher.exe) before running Acer RGB Controller to avoid conflicting keyboard color updates.",
                        "Acer RGB Controller",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }

        private static bool IsProcessRunningWithPrefix(string prefix)
        {
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.ProcessName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch { }
                finally { p.Dispose(); }
            }
            return false;
        }
    }
}
