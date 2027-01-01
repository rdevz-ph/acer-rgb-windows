using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AcerRgbWindows
{
    /// <summary>
    /// Communicates with the Clevo/Acer keyboard backlight interface using the built-in
    /// InsydeDCHU.dll driver (preferred, works on stock Acer Aspire 7 laptops) with
    /// automatic fallback to root\WMI:CLEVO_GET.
    /// </summary>
    public sealed class ClevoWmi : IDisposable
    {
        private const uint Zone0Mask = 0xF0000000;
        private const uint BrightnessMask = 0xF4000000;
        private const uint CustomModeCommand = 0x00000000;
        private const int DchuKbLedCommand = 103;
        private const uint LoadWithAlteredSearchPath = 0x00000008;

        private const string PackagesRegPath =
            @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string lpFileName, IntPtr hFile, uint dwFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr hModule);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int SetDchuDataDelegate(int command, byte[] buffer, int length);

        private IntPtr _dchuModule = IntPtr.Zero;
        private SetDchuDataDelegate _setDchuData;
        private ManagementObject _clevoGet;
        private readonly object _sync = new object();
        private bool _loggedFirstSuccess;

        public bool IsConnected
        {
            get { return _setDchuData != null || _clevoGet != null; }
        }

        public ConnectionMethod PreferredMethod { get; set; }
        public string BackendName { get; private set; }
        public string LastError { get; private set; }

        public ClevoWmi()
        {
            PreferredMethod = ConnectionMethod.InsydeDchu;
        }

        public bool Connect()
        {
            lock (_sync)
            {
                Disconnect();

                string err;
                if (PreferredMethod == ConnectionMethod.ClevoWmi)
                {
                    if (TryConnectWmi(out err))
                        return true;
                    LastError = err;
                    Log("Connect (CLEVO_GET) failed: " + LastError);
                    return false;
                }

                if (TryConnectInsydeDchu(out err))
                    return true;

                LastError = err;
                Log("Connect (InsydeDCHU) failed: " + LastError);
                return false;
            }
        }

        private bool TryConnectInsydeDchu(out string error)
        {
            error = "InsydeDCHU.dll not found.";
            foreach (string dllPath in FindInsydeDchuPaths())
            {
                IntPtr mod = LoadLibraryEx(dllPath, IntPtr.Zero, LoadWithAlteredSearchPath);
                if (mod == IntPtr.Zero)
                {
                    int winErr = Marshal.GetLastWin32Error();
                    error = string.Format("LoadLibraryEx failed ({0}) for {1}", winErr, dllPath);
                    Log(error);
                    continue;
                }

                IntPtr proc = GetProcAddress(mod, "SetDCHU_Data");
                if (proc == IntPtr.Zero)
                {
                    FreeLibrary(mod);
                    error = "SetDCHU_Data export not found in " + dllPath;
                    Log(error);
                    continue;
                }

                _dchuModule = mod;
                _setDchuData = (SetDchuDataDelegate)Marshal.GetDelegateForFunctionPointer(proc, typeof(SetDchuDataDelegate));
                BackendName = "InsydeDCHU";
                LastError = null;
                Log("Connected to InsydeDCHU: " + dllPath);
                return true;
            }

            return false;
        }

        private bool TryConnectWmi(out string error)
        {
            try
            {
                var scope = new ManagementScope(@"\\.\root\WMI");
                scope.Connect();

                using (var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM CLEVO_GET")))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        _clevoGet = obj;
                        BackendName = "CLEVO_GET";
                        LastError = null;
                        Log("Connected to CLEVO_GET: " + obj.Path.RelativePath);
                        error = null;
                        return true;
                    }
                }

                error = "CLEVO_GET WMI instance not found.";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static IEnumerable<string> FindInsydeDchuPaths()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Same directory as AcerRgbController.exe
            string localDll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "InsydeDCHU.dll");
            if (File.Exists(localDll) && seen.Add(localDll))
                yield return localDll;

            // 2. Installed Acer/Clevo Control Center Store package (preferred version matching CC40)
            foreach (string storeDll in FindStoreInsydeDchuPaths())
            {
                if (File.Exists(storeDll) && seen.Add(storeDll))
                    yield return storeDll;
            }

            // 3. Built-in Windows DriverStore (acpibridge driver - works even without Control Center)
            foreach (string driverDll in FindDriverStoreInsydeDchuPaths())
            {
                if (File.Exists(driverDll) && seen.Add(driverDll))
                    yield return driverDll;
            }

            // 4. Standalone patched Control Center folder in LocalAppData
            string modDll = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AcerControlCenterMod", "CC40", "InsydeDCHU.dll");
            if (File.Exists(modDll) && seen.Add(modDll))
                yield return modDll;
        }

        private static IEnumerable<string> FindStoreInsydeDchuPaths()
        {
            var results = new List<string>();
            try
            {
                using (RegistryKey packages = Registry.CurrentUser.OpenSubKey(PackagesRegPath))
                {
                    if (packages == null)
                        return results;

                    string[] names = packages.GetSubKeyNames()
                        .Where(n => n.IndexOf("CLEVO", StringComparison.OrdinalIgnoreCase) >= 0)
                        .OrderByDescending(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToArray();

                    foreach (string name in names)
                    {
                        using (RegistryKey pkg = packages.OpenSubKey(name))
                        {
                            string root = pkg != null ? pkg.GetValue("PackageRootFolder") as string : null;
                            if (string.IsNullOrEmpty(root))
                                continue;

                            results.Add(Path.Combine(root, "FnKey", "CC40", "InsydeDCHU.dll"));
                            results.Add(Path.Combine(root, "FnKey", "InsydeDCHU.dll"));
                        }
                    }
                }
            }
            catch
            {
            }
            return results;
        }

        private static IEnumerable<string> FindDriverStoreInsydeDchuPaths()
        {
            var results = new List<string>();
            try
            {
                string repoDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "DriverStore", "FileRepository");
                if (!Directory.Exists(repoDir))
                    return results;

                var dirs = Directory.GetDirectories(repoDir, "acpibridge*")
                    .Select(d => Path.Combine(d, "InsydeDCHU.dll"))
                    .Where(File.Exists)
                    .OrderByDescending(f => File.GetLastWriteTimeUtc(f));

                results.AddRange(dirs);
            }
            catch
            {
            }
            return results;
        }

        /// <summary>
        /// Switches firmware out of built-in Breathe/auto mode into static/custom mode.
        /// </summary>
        public bool SetCustomMode()
        {
            return InvokeSetKbLed(CustomModeCommand);
        }

        /// <summary>
        /// Sets the 1-zone keyboard RGB color with Clevo 1-zone color-balance scaling.
        /// </summary>
        public bool SetColor(byte red, byte green, byte blue, bool applyColorBalance = true)
        {
            if (applyColorBalance)
            {
                red = (byte)((180 * red) / 255);
                blue = (byte)((200 * blue) / 255);
            }

            // Clevo SetKBLED format: 0xF0000000 | (Blue << 16) | (Red << 8) | Green
            uint payload = Zone0Mask | ((uint)blue << 16) | ((uint)red << 8) | green;
            return InvokeSetKbLed(payload);
        }

        /// <summary>
        /// Sets keyboard backlight brightness (0..255).
        /// </summary>
        public bool SetBrightness(byte brightness)
        {
            uint payload = BrightnessMask | brightness;
            return InvokeSetKbLed(payload);
        }

        private bool InvokeSetKbLed(uint data)
        {
            lock (_sync)
            {
                if (!IsConnected && !Connect())
                    return false;

                if (_setDchuData != null)
                {
                    try
                    {
                        byte[] bytes = BitConverter.GetBytes(data);
                        int ret = _setDchuData(DchuKbLedCommand, bytes, bytes.Length);
                        LastError = null;

                        if (!_loggedFirstSuccess)
                        {
                            _loggedFirstSuccess = true;
                            Log(string.Format("InsydeDCHU SetDCHU_Data(103, 0x{0:X8}) succeeded, ret={1}", data, ret));
                        }
                        return true;
                    }
                    catch (Exception ex)
                    {
                        LastError = ex.Message;
                        Log(string.Format("InsydeDCHU SetDCHU_Data(103, 0x{0:X8}) failed: {1}", data, ex.Message));
                        Disconnect();
                        return false;
                    }
                }

                try
                {
                    var inParams = _clevoGet.GetMethodParameters("SetKBLED");
                    inParams["Data"] = data;
                    var outParams = _clevoGet.InvokeMethod("SetKBLED", inParams, null);
                    LastError = null;

                    if (!_loggedFirstSuccess)
                    {
                        _loggedFirstSuccess = true;
                        object retVal = outParams != null ? outParams["Data1"] : null;
                        Log(string.Format("SetKBLED(0x{0:X8}) succeeded, Data1={1}", data, retVal));
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    Log(string.Format("SetKBLED(0x{0:X8}) failed: {1}", data, ex.Message));
                    Disconnect();
                    return false;
                }
            }
        }

        private static void Log(string message)
        {
            try
            {
                string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "acer-rgb.log");
                File.AppendAllText(logPath, string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, message, Environment.NewLine));
            }
            catch { }
        }

        public void Disconnect()
        {
            lock (_sync)
            {
                if (_clevoGet != null)
                {
                    _clevoGet.Dispose();
                    _clevoGet = null;
                }

                _setDchuData = null;
                if (_dchuModule != IntPtr.Zero)
                {
                    FreeLibrary(_dchuModule);
                    _dchuModule = IntPtr.Zero;
                }

                BackendName = null;
                _loggedFirstSuccess = false;
            }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
