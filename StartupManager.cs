using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace AcerRgbWindows
{
    /// <summary>
    /// Manages a Windows Task Scheduler logon task with highest privileges so
    /// the elevated app can start at login without a UAC prompt.
    /// </summary>
    public static class StartupManager
    {
        private const string TaskName = "AcerRgbController";

        public static bool IsEnabled()
        {
            try
            {
                int exitCode = RunSchtasks("/Query /TN \"" + TaskName + "\"");
                return exitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enable, out string error)
        {
            error = null;
            try
            {
                if (enable)
                {
                    string exePath = Application.ExecutablePath;
                    string args = string.Format(
                        "/Create /TN \"{0}\" /TR \"\\\"{1}\\\"\" /SC ONLOGON /RL HIGHEST /F",
                        TaskName,
                        exePath);
                    int code = RunSchtasks(args);
                    if (code != 0)
                    {
                        error = "schtasks create exited with code " + code;
                        return false;
                    }
                    return true;
                }
                else
                {
                    int code = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F");
                    if (code != 0 && IsEnabled())
                    {
                        error = "schtasks delete exited with code " + code;
                        return false;
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static int RunSchtasks(string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (var proc = Process.Start(psi))
            {
                proc.WaitForExit(5000);
                return proc.ExitCode;
            }
        }
    }
}
