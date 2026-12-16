using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using System.Windows.Forms;

namespace AcerRgbWindows
{
    /// <summary>
    /// Manages a Windows Task Scheduler logon task with highest privileges so
    /// the elevated app can start at login (on AC or battery) without a UAC prompt.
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
                    string workDir = Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory;
                    string xml = BuildTaskXml(exePath, workDir);
                    string tempXml = Path.Combine(Path.GetTempPath(), "AcerRgbController_task.xml");

                    try
                    {
                        File.WriteAllText(tempXml, xml, Encoding.Unicode);
                        string args = string.Format("/Create /TN \"{0}\" /XML \"{1}\" /F", TaskName, tempXml);
                        int code = RunSchtasks(args);
                        if (code != 0)
                        {
                            error = "schtasks create exited with code " + code;
                            return false;
                        }
                        return true;
                    }
                    finally
                    {
                        try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
                    }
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

        private static string BuildTaskXml(string exePath, string workDir)
        {
            string escapedExe = SecurityElement.Escape(exePath);
            string escapedDir = SecurityElement.Escape(workDir);

            return
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "    </LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <WakeToRun>false</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>7</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>\"" + escapedExe + "\"</Command>\r\n" +
                "      <WorkingDirectory>" + escapedDir + "</WorkingDirectory>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>\r\n";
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
