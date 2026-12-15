using System;
using System.IO;
using System.Management;

namespace AcerRgbWindows
{
    /// <summary>
    /// Communicates with the Clevo/Acer WMI interface (root\WMI:CLEVO_GET)
    /// to control single-zone keyboard RGB color and brightness.
    /// </summary>
    public sealed class ClevoWmi : IDisposable
    {
        private const uint Zone0Mask = 0xF0000000;
        private const uint BrightnessMask = 0xF4000000;
        private const uint CustomModeCommand = 0x00000000;

        private ManagementObject _clevoGet;
        private readonly object _sync = new object();
        private bool _loggedFirstSuccess;

        public bool IsConnected
        {
            get { return _clevoGet != null; }
        }

        public string LastError { get; private set; }

        public bool Connect()
        {
            lock (_sync)
            {
                Disconnect();
                try
                {
                    var scope = new ManagementScope(@"\\.\root\WMI");
                    scope.Connect();

                    using (var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM CLEVO_GET")))
                    {
                        foreach (ManagementObject obj in searcher.Get())
                        {
                            _clevoGet = obj;
                            LastError = null;
                            Log("Connected to CLEVO_GET: " + obj.Path.RelativePath);
                            return true;
                        }
                    }

                    LastError = "CLEVO_GET WMI instance not found.";
                    Log("Connect failed: " + LastError);
                    return false;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    Log("Connect exception: " + ex);
                    return false;
                }
            }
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
            return InvokeMethod("SetKBLED", data);
        }

        private bool InvokeMethod(string methodName, uint data)
        {
            lock (_sync)
            {
                if (_clevoGet == null && !Connect())
                    return false;

                try
                {
                    var inParams = _clevoGet.GetMethodParameters(methodName);
                    inParams["Data"] = data;
                    var outParams = _clevoGet.InvokeMethod(methodName, inParams, null);
                    LastError = null;

                    if (!_loggedFirstSuccess)
                    {
                        _loggedFirstSuccess = true;
                        object retVal = outParams != null ? outParams["Data1"] : null;
                        Log(string.Format("{0}(0x{1:X8}) succeeded, Data1={2}", methodName, data, retVal));
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    Log(string.Format("{0}(0x{1:X8}) failed: {2}", methodName, data, ex.Message));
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
            }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
