using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace AcerRgbWindows
{
    /// <summary>
    /// One-time setup helper that installs the embedded clevomof.dll and registers
    /// MofImagePath under HKLM\SYSTEM\CurrentControlSet\Services\WmiAcpi so Windows WMI
    /// exposes the CLEVO_GET class after a reboot.
    /// </summary>
    public static class ClevoMofInstaller
    {
        private const string WmiAcpiKeyPath = @"SYSTEM\CurrentControlSet\Services\WmiAcpi";
        private const string ResourceName = "clevomof.dll";

        public static string InstallDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "AcerRgbController");
            }
        }

        public static string InstallPath
        {
            get { return Path.Combine(InstallDirectory, "clevomof.dll"); }
        }

        public static bool IsInstalled()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(WmiAcpiKeyPath, false))
                {
                    if (key == null)
                        return false;

                    string mofPath = key.GetValue("MofImagePath") as string;
                    if (string.IsNullOrWhiteSpace(mofPath))
                        return false;

                    if (File.Exists(mofPath))
                        return true;

                    string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    return File.Exists(Path.Combine(winDir, mofPath));
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool TryInstall(out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(InstallDirectory);

                using (Stream embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
                {
                    if (embedded == null)
                    {
                        error = "Embedded clevomof.dll resource was not found.";
                        return false;
                    }

                    using (FileStream fs = File.Create(InstallPath))
                    {
                        embedded.CopyTo(fs);
                    }
                }

                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(WmiAcpiKeyPath, true))
                {
                    if (key == null)
                    {
                        error = "WmiAcpi service registry key was not found.";
                        return false;
                    }

                    key.SetValue("MofImagePath", InstallPath, RegistryValueKind.String);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
