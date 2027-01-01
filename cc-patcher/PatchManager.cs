using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace ControlCenterPatcher
{
    public enum InstallState
    {
        NotCopied,
        Unpatched,
        Patched,
        Unknown
    }

    public sealed class PatchStatus
    {
        public string StoreCc40Dir { get; set; }
        public string LocalCc40Dir { get; set; }
        public InstallState State { get; set; }
        public bool HasBackup { get; set; }
    }

    public sealed class PatchManager
    {
        private const string PackagesRegPath =
            @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupApprovedRunRegPath =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string RunnerRunValueName = "AcerControlCenterLedRunner";

        public string LocalCc40Dir { get; private set; }
        public string LocalCc40Exe { get { return Path.Combine(LocalCc40Dir, "CC40.exe"); } }
        public string LocalKbledDll { get { return Path.Combine(LocalCc40Dir, "KBLED.dll"); } }
        public string BackupKbledDll { get { return Path.Combine(LocalCc40Dir, "KBLED.dll.orig"); } }
        public string LocalRunnerExe { get { return Path.Combine(LocalCc40Dir, "AcerLedRunner.exe"); } }

        public PatchManager(string customLocalDir = null)
        {
            if (!string.IsNullOrWhiteSpace(customLocalDir))
            {
                LocalCc40Dir = customLocalDir;
            }
            else
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                LocalCc40Dir = Path.Combine(localAppData, "AcerControlCenterMod", "CC40");
            }
        }

        public string FindStoreCc40Dir()
        {
            try
            {
                using (RegistryKey packages = Registry.CurrentUser.OpenSubKey(PackagesRegPath))
                {
                    if (packages == null)
                        return null;

                    string[] names = packages.GetSubKeyNames()
                        .Where(n => n.IndexOf("CLEVO", StringComparison.OrdinalIgnoreCase) >= 0)
                        .OrderByDescending(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToArray();

                    foreach (string name in names)
                    {
                        using (RegistryKey pkg = packages.OpenSubKey(name))
                        {
                            if (pkg == null)
                                continue;
                            string root = pkg.GetValue("PackageRootFolder") as string;
                            if (string.IsNullOrEmpty(root))
                                continue;

                            string cc40Dir = Path.Combine(root, "FnKey", "CC40");
                            if (File.Exists(Path.Combine(cc40Dir, "CC40.exe")) &&
                                File.Exists(Path.Combine(cc40Dir, "KBLED.dll")))
                            {
                                return cc40Dir;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public PatchStatus GetStatus()
        {
            var status = new PatchStatus
            {
                StoreCc40Dir = FindStoreCc40Dir(),
                LocalCc40Dir = LocalCc40Dir,
                HasBackup = File.Exists(BackupKbledDll),
                State = InstallState.NotCopied
            };

            if (File.Exists(LocalCc40Exe) && File.Exists(LocalKbledDll))
            {
                byte[] dll = File.ReadAllBytes(LocalKbledDll);
                KbledPatch.State state = KbledPatch.Detect(dll);
                if (state == KbledPatch.State.Patched)
                    status.State = InstallState.Patched;
                else if (state == KbledPatch.State.Unpatched)
                    status.State = InstallState.Unpatched;
                else
                    status.State = InstallState.Unknown;
            }

            return status;
        }

        public void EnablePatch(Action<string> onProgress = null)
        {
            StopRunningControlCenter();
            StopRunningRunner();
            EnsureLocalCopy(onProgress);

            byte[] dll = File.ReadAllBytes(LocalKbledDll);
            KbledPatch.State state = KbledPatch.Detect(dll);

            if (state != KbledPatch.State.Patched)
            {
                if (state == KbledPatch.State.Unpatched && !File.Exists(BackupKbledDll))
                {
                    File.Copy(LocalKbledDll, BackupKbledDll, true);
                }

                Report(onProgress, "Patching KBLED.dll...");
                string error;
                if (!KbledPatch.TryApply(dll, out error))
                    throw new InvalidOperationException(error);

                File.WriteAllBytes(LocalKbledDll, dll);
            }

            InstallAndStartRunner(onProgress);
            Report(onProgress, "Patch enabled and LED runner started.");
        }

        public void DisablePatch(Action<string> onProgress = null)
        {
            StopRunningControlCenter();
            StopRunningRunner();
            SetRunnerAutostart(false);

            if (!File.Exists(LocalKbledDll))
                throw new InvalidOperationException("Local Control Center copy does not exist yet.");

            if (File.Exists(BackupKbledDll))
            {
                Report(onProgress, "Restoring original KBLED.dll from backup...");
                File.Copy(BackupKbledDll, LocalKbledDll, true);
                Report(onProgress, "Patch disabled.");
                return;
            }

            string storeDir = FindStoreCc40Dir();
            if (!string.IsNullOrEmpty(storeDir))
            {
                string storeDll = Path.Combine(storeDir, "KBLED.dll");
                if (File.Exists(storeDll))
                {
                    Report(onProgress, "Restoring original KBLED.dll from installed package...");
                    File.Copy(storeDll, LocalKbledDll, true);
                    Report(onProgress, "Patch disabled.");
                    return;
                }
            }

            throw new InvalidOperationException("Could not find KBLED.dll.orig backup or original package.");
        }

        public void EnsureLocalCopy(Action<string> onProgress = null)
        {
            if (File.Exists(LocalCc40Exe) && File.Exists(LocalKbledDll))
                return;

            string storeDir = FindStoreCc40Dir();
            if (string.IsNullOrEmpty(storeDir))
                throw new DirectoryNotFoundException("Installed Acer/Clevo Control Center package was not found.");

            Report(onProgress, "Copying Control Center files...");
            CopyDirectory(storeDir, LocalCc40Dir);
        }

        public void LaunchControlCenter()
        {
            if (!File.Exists(LocalCc40Exe))
                throw new FileNotFoundException("Local Control Center copy not found. Enable or copy it first.", LocalCc40Exe);

            if (GetStatus().State == InstallState.Patched && File.Exists(LocalRunnerExe))
            {
                EnsureRunnerStarted();
            }

            StopRunningControlCenter();

            var psi = new ProcessStartInfo
            {
                FileName = LocalCc40Exe,
                WorkingDirectory = LocalCc40Dir,
                UseShellExecute = true
            };
            Process.Start(psi);
        }

        private void InstallAndStartRunner(Action<string> onProgress)
        {
            Report(onProgress, "Installing background LED runner...");

            using (Stream embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream("AcerLedRunner.exe"))
            {
                if (embedded != null)
                {
                    using (FileStream fs = File.Create(LocalRunnerExe))
                    {
                        embedded.CopyTo(fs);
                    }
                }
                else
                {
                    string sourceRunner = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AcerLedRunner.exe");
                    if (File.Exists(sourceRunner))
                    {
                        File.Copy(sourceRunner, LocalRunnerExe, true);
                    }
                    else
                    {
                        throw new FileNotFoundException("Embedded AcerLedRunner.exe resource was not found.");
                    }
                }
            }

            SetRunnerAutostart(true);
            EnsureRunnerStarted();
        }

        public static bool IsControllerRunning()
        {
            return IsProcessRunningWithPrefix("AcerRgbController");
        }

        private void EnsureRunnerStarted()
        {
            if (Process.GetProcessesByName("AcerLedRunner").Length > 0)
                return;

            if (IsControllerRunning())
            {
                throw new InvalidOperationException(
                    "Acer RGB Controller (AcerRgbController.exe) is currently running. " +
                    "Please exit it from the system tray before starting Acer Control Center LED Runner.");
            }

            var psi = new ProcessStartInfo
            {
                FileName = LocalRunnerExe,
                WorkingDirectory = LocalCc40Dir,
                UseShellExecute = true
            };
            Process.Start(psi);
        }

        private void SetRunnerAutostart(bool enable)
        {
            PurgeRunnerAutostartEntries();

            if (!enable)
                return;

            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (runKey != null)
                        runKey.SetValue(RunnerRunValueName, "\"" + LocalRunnerExe + "\"");
                }
            }
            catch
            {
            }
        }

        private static void PurgeRunnerAutostartEntries()
        {
            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                using (RegistryKey approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunRegPath, true))
                {
                    if (runKey != null)
                    {
                        foreach (string valueName in runKey.GetValueNames())
                        {
                            string data = runKey.GetValue(valueName) as string ?? string.Empty;
                            bool matchesRunner =
                                string.Equals(valueName, RunnerRunValueName, StringComparison.OrdinalIgnoreCase) ||
                                valueName.IndexOf("AcerLedRunner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                data.IndexOf("AcerLedRunner.exe", StringComparison.OrdinalIgnoreCase) >= 0;

                            if (matchesRunner)
                            {
                                runKey.DeleteValue(valueName, false);
                                if (approvedKey != null)
                                    approvedKey.DeleteValue(valueName, false);
                            }
                        }
                    }

                    if (approvedKey != null)
                    {
                        approvedKey.DeleteValue(RunnerRunValueName, false);
                        foreach (string valueName in approvedKey.GetValueNames())
                        {
                            if (valueName.IndexOf("AcerLedRunner", StringComparison.OrdinalIgnoreCase) >= 0)
                                approvedKey.DeleteValue(valueName, false);
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                string startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                if (Directory.Exists(startupDir))
                {
                    foreach (string file in Directory.GetFiles(startupDir, "*AcerLedRunner*"))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch
            {
            }
        }

        public static void StopRunningRunner()
        {
            Process[] procs = Process.GetProcessesByName("AcerLedRunner");
            foreach (Process proc in procs)
            {
                try
                {
                    proc.Kill();
                    proc.WaitForExit(3000);
                }
                catch
                {
                }
                finally
                {
                    proc.Dispose();
                }
            }
            if (procs.Length > 0)
                Thread.Sleep(200);
        }

        public string CreateDesktopShortcut()
        {
            if (!File.Exists(LocalCc40Exe))
                throw new FileNotFoundException("Local Control Center copy not found. Enable the patch first.", LocalCc40Exe);

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string shortcutPath = Path.Combine(desktop, "Acer Control Center (Patched).lnk");

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });

                try
                {
                    Type scType = shortcut.GetType();
                    scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { LocalCc40Exe });
                    scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { LocalCc40Dir });
                    scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "Acer Control Center with unlocked LED animations" });
                    scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { LocalCc40Exe + ",0" });
                    scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
                }
                finally
                {
                    Marshal.ReleaseComObject(shortcut);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(shell);
            }

            return shortcutPath;
        }

        public static void StopRunningControlCenter()
        {
            Process[] procs = Process.GetProcessesByName("CC40");
            foreach (Process proc in procs)
            {
                try
                {
                    proc.Kill();
                    proc.WaitForExit(3000);
                }
                catch
                {
                }
                finally
                {
                    proc.Dispose();
                }
            }

            if (procs.Length > 0)
                Thread.Sleep(250);
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string destSubDir = Path.Combine(destDir, Path.GetFileName(subDir));
                CopyDirectory(subDir, destSubDir);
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

        private static void Report(Action<string> onProgress, string message)
        {
            if (onProgress != null)
                onProgress(message);
        }
    }
}
