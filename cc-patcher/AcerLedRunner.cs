using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AcerLedRunner
{
    /// <summary>
    /// Lightweight, no-admin background LED animation runner for patched Acer Control Center.
    /// Watches InsydeDCHU AppSettings (Page 2, Offset 32 for Mode, Offset 34 for Speed):
    ///   0 = Random             -> Random vibrant colors (smooth transitions)
    ///   1 = Static (hardware)  -> idle
    ///   2 = Breathe            -> BreatheRainbow
    ///   3 = Cycle              -> Cycle (R -> G -> B)
    ///   4 = Wave               -> Rainbow
    ///   5 = Dance              -> Ocean
    ///   6 = Tempo              -> Sunset
    ///   7 = Blink              -> Strobe (uses Static Left color)
    /// Sends 1-zone RGB frames via InsydeDCHU.dll (SetDCHU_Data 103), requiring no UAC/Admin.
    /// </summary>
    internal static class Program
    {
        private const string MutexName = "AcerControlCenterLedRunnerSingleInstance";

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                    return;

                if (IsProcessRunningWithPrefix("AcerRgbController"))
                {
                    MessageBox.Show(
                        "Acer RGB Controller (AcerRgbController.exe) is currently running.\n\n" +
                        "Please exit Acer RGB Controller from the system tray before starting Acer Control Center LED Runner to avoid conflicting keyboard color updates.",
                        "Acer Control Center LED Runner",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new RunnerContext());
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

    internal static class InsydeDchu
    {
        private const uint Zone0Mask = 0xF0000000;
        private const uint CustomModeCommand = 0x00000000;

        [DllImport("InsydeDCHU.dll")]
        private static extern int SetDCHU_Data(int command, byte[] buffer, int length);

        [DllImport("InsydeDCHU.dll")]
        private static extern int ReadAppSettings(int page, int offset, int length, byte[] buffer);

        public static int ReadMode()
        {
            byte[] buf = new byte[1];
            try
            {
                ReadAppSettings(2, 32, 1, buf);
                return buf[0];
            }
            catch
            {
                return 1;
            }
        }

        public static int ReadSpeed()
        {
            byte[] buf = new byte[1];
            try
            {
                ReadAppSettings(2, 34, 1, buf);
                if (buf[0] >= 1 && buf[0] <= 3)
                    return buf[0];
                return 2;
            }
            catch
            {
                return 2;
            }
        }

        public static Color ReadLeftColor()
        {
            byte[] buf = new byte[3];
            try
            {
                ReadAppSettings(2, 85, 3, buf);
                if (buf[0] == 0 && buf[1] == 0 && buf[2] == 0)
                    return Color.FromArgb(0, 180, 255);
                return Color.FromArgb(buf[0], buf[1], buf[2]);
            }
            catch
            {
                return Color.FromArgb(0, 180, 255);
            }
        }

        public static void SetCustomMode()
        {
            try
            {
                byte[] bytes = BitConverter.GetBytes(CustomModeCommand);
                SetDCHU_Data(103, bytes, 4);
            }
            catch
            {
            }
        }

        public static void SetColor(byte red, byte green, byte blue)
        {
            try
            {
                // Same Clevo 1-zone color-balance scaling used by AcerRgbController
                byte r = (byte)((180 * red) / 255);
                byte b = (byte)((200 * blue) / 255);
                uint payload = Zone0Mask | ((uint)b << 16) | ((uint)r << 8) | green;
                byte[] bytes = BitConverter.GetBytes(payload);
                SetDCHU_Data(103, bytes, 4);
            }
            catch
            {
            }
        }
    }

    internal sealed class RunnerContext : ApplicationContext
    {
        private const int FrameIntervalMs = 40;
        private const int IdlePollMs = 200;

        private static readonly Color[] RainbowPalette =
        {
            Color.FromArgb(255, 0, 0),
            Color.FromArgb(255, 165, 0),
            Color.FromArgb(255, 255, 0),
            Color.FromArgb(0, 255, 0),
            Color.FromArgb(0, 160, 255),
            Color.FromArgb(148, 0, 211)
        };

        private static readonly Color[] CyclePalette =
        {
            Color.FromArgb(255, 0, 0),
            Color.FromArgb(0, 255, 0),
            Color.FromArgb(0, 0, 255)
        };

        private static readonly Color[] OceanPalette =
        {
            Color.FromArgb(0, 40, 180),
            Color.FromArgb(0, 160, 255),
            Color.FromArgb(0, 230, 180),
            Color.FromArgb(0, 110, 220)
        };

        private static readonly Color[] SunsetPalette =
        {
            Color.FromArgb(255, 80, 0),
            Color.FromArgb(255, 20, 60),
            Color.FromArgb(170, 0, 180),
            Color.FromArgb(255, 140, 20)
        };

        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _modeStatusItem;
        private readonly Thread _worker;
        private readonly Random _rng = new Random();
        private volatile bool _running = true;

        private int _randomStep = -1;
        private double _randomHue = 0.0;
        private Color _randomFrom = Color.FromArgb(0, 180, 255);
        private Color _randomTo = Color.FromArgb(255, 0, 128);

        public RunnerContext()
        {
            _modeStatusItem = new ToolStripMenuItem("Mode: Waiting...") { Enabled = false };

            var menu = new ContextMenuStrip();
            menu.Items.Add(_modeStatusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Open Control Center", null, (s, e) => OpenControlCenter());
            menu.Items.Add("Exit Runner", null, (s, e) => ExitApp());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(GetCopyrightText()) { Enabled = false });

            Icon icon = SystemIcons.Application;
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null)
                    icon = extracted;
            }
            catch
            {
            }

            _tray = new NotifyIcon
            {
                Icon = icon,
                Text = "Acer Control Center LED Runner",
                ContextMenuStrip = menu,
                Visible = true
            };
            _tray.DoubleClick += (s, e) => OpenControlCenter();

            _worker = new Thread(RunLoop)
            {
                IsBackground = true,
                Name = "AcerControlCenterLedRunner"
            };
            _worker.Start();
        }

        private void RunLoop()
        {
            Stopwatch clock = Stopwatch.StartNew();
            long lastMs = clock.ElapsedMilliseconds;
            double phase = 0.0;
            int lastMode = -1;
            int lastSpeed = 2;
            long lastModeReadMs = -1000;
            long cancelHardwareBreatheAtMs = -1;
            Color baseColor = Color.FromArgb(0, 180, 255);

            byte lastR = 0, lastG = 0, lastB = 0;
            bool hasLastColor = false;

            while (_running)
            {
                long nowMs = clock.ElapsedMilliseconds;
                double dt = Math.Min(0.25, (nowMs - lastMs) / 1000.0);
                lastMs = nowMs;

                int mode = lastMode;
                if (lastMode < 0 || nowMs - lastModeReadMs >= IdlePollMs)
                {
                    mode = InsydeDchu.ReadMode();
                    int speed = InsydeDchu.ReadSpeed();
                    lastModeReadMs = nowMs;

                    if (speed != lastSpeed)
                    {
                        lastSpeed = speed;
                        if (lastMode >= 0)
                            UpdateTrayText(lastMode, lastSpeed);
                    }

                    if (mode != lastMode)
                    {
                        bool wasSoftware = IsSoftwareMode(lastMode);
                        bool isSoftware = IsSoftwareMode(mode);
                        lastMode = mode;
                        hasLastColor = false;
                        UpdateTrayText(mode, lastSpeed);

                        if (isSoftware)
                        {
                            baseColor = InsydeDchu.ReadLeftColor();
                            if (!wasSoftware || mode == 2)
                                InsydeDchu.SetCustomMode();

                            // Control Center sends hardware Breathe (0x1002A000) right after saving mode 2;
                            // send CustomMode once more shortly after so hardware Breathe is cleanly cancelled.
                            cancelHardwareBreatheAtMs = (mode == 2) ? (nowMs + 150) : -1;
                        }
                        else
                        {
                            cancelHardwareBreatheAtMs = -1;
                        }
                    }
                    else if (mode == 2 || mode == 7)
                    {
                        baseColor = InsydeDchu.ReadLeftColor();
                    }
                }

                if (cancelHardwareBreatheAtMs > 0 && nowMs >= cancelHardwareBreatheAtMs)
                {
                    cancelHardwareBreatheAtMs = -1;
                    if (lastMode == 2)
                    {
                        InsydeDchu.SetCustomMode();
                        hasLastColor = false;
                    }
                }

                if (!IsSoftwareMode(mode))
                {
                    Thread.Sleep(IdlePollMs);
                    continue;
                }

                phase += dt * SpeedMultiplier(lastSpeed);
                Color frame = ComputeFrame(mode, phase, baseColor);

                if (!hasLastColor || frame.R != lastR || frame.G != lastG || frame.B != lastB)
                {
                    InsydeDchu.SetColor(frame.R, frame.G, frame.B);
                    lastR = frame.R;
                    lastG = frame.G;
                    lastB = frame.B;
                    hasLastColor = true;
                }

                Thread.Sleep(FrameIntervalMs);
            }
        }

        private static double SpeedMultiplier(int speed)
        {
            switch (speed)
            {
                case 1: return 0.55;
                case 3: return 2.0;
                default: return 1.0;
            }
        }

        private static bool IsSoftwareMode(int mode)
        {
            return mode == 0 || mode == 2 || mode == 3 || mode == 4 || mode == 5 || mode == 6 || mode == 7;
        }

        private static string ModeName(int mode)
        {
            switch (mode)
            {
                case 0: return "Random";
                case 1: return "Static (Hardware)";
                case 2: return "Breathe (Breathe Rainbow)";
                case 3: return "Cycle";
                case 4: return "Wave (Rainbow)";
                case 5: return "Dance (Ocean)";
                case 6: return "Tempo (Sunset)";
                case 7: return "Blink (Strobe)";
                default: return "Mode " + mode;
            }
        }

        private void UpdateTrayText(int mode, int speed)
        {
            string label = IsSoftwareMode(mode)
                ? string.Format("Mode: {0} (Speed {1})", ModeName(mode), speed)
                : "Mode: " + ModeName(mode);
            try
            {
                if (_tray != null && _tray.ContextMenuStrip != null && _tray.ContextMenuStrip.IsHandleCreated)
                {
                    _tray.ContextMenuStrip.BeginInvoke(new Action(() =>
                    {
                        _modeStatusItem.Text = label;
                    }));
                }
                else
                {
                    _modeStatusItem.Text = label;
                }
            }
            catch
            {
            }
        }

        private Color ComputeFrame(int mode, double phase, Color baseColor)
        {
            switch (mode)
            {
                case 0: // Random -> Random vibrant colors with smooth transitions
                    return ComputeRandomFrame(phase);

                case 2: // Breathe -> BreatheRainbow (each breath transitions to next rainbow color)
                {
                    double cyclePos = phase * 0.25;
                    int idx = (int)Math.Floor(cyclePos) % RainbowPalette.Length;
                    if (idx < 0) idx += RainbowPalette.Length;
                    double frac = cyclePos - Math.Floor(cyclePos);
                    double level = Math.Sin(frac * Math.PI);
                    return ScaleColor(RainbowPalette[idx], level);
                }

                case 3: // Cycle
                    return SamplePalette(CyclePalette, phase * 0.25);

                case 4: // Wave -> Rainbow
                    return SamplePalette(RainbowPalette, phase * 0.35);

                case 5: // Dance -> Ocean
                    return SamplePalette(OceanPalette, phase * 0.28);

                case 6: // Tempo -> Sunset
                    return SamplePalette(SunsetPalette, phase * 0.28);

                case 7: // Blink -> Strobe
                {
                    bool on = ((int)Math.Floor(phase * 4.0) % 2) == 0;
                    return on ? baseColor : Color.Black;
                }

                default:
                    return baseColor;
            }
        }

        private Color ComputeRandomFrame(double phase)
        {
            double stepPos = phase / 1.4;
            int step = (int)Math.Floor(stepPos);
            double frac = stepPos - step;

            if (step != _randomStep)
            {
                _randomStep = step;
                _randomFrom = _randomTo;
                // Pick a new hue at least 60 degrees away from the previous hue
                _randomHue = (_randomHue + 60.0 + _rng.NextDouble() * 240.0) % 360.0;
                _randomTo = HsvToRgb(_randomHue, 1.0, 1.0);
            }

            // Smoothly crossfade during the first 30% of each step, then hold the color
            double blend = Math.Min(1.0, frac / 0.30);
            return Color.FromArgb(
                Lerp(_randomFrom.R, _randomTo.R, blend),
                Lerp(_randomFrom.G, _randomTo.G, blend),
                Lerp(_randomFrom.B, _randomTo.B, blend));
        }

        private static Color HsvToRgb(double hue, double saturation, double value)
        {
            double c = value * saturation;
            double x = c * (1.0 - Math.Abs((hue / 60.0) % 2.0 - 1.0));
            double m = value - c;
            double r, g, b;

            if (hue < 60.0) { r = c; g = x; b = 0; }
            else if (hue < 120.0) { r = x; g = c; b = 0; }
            else if (hue < 180.0) { r = 0; g = c; b = x; }
            else if (hue < 240.0) { r = 0; g = x; b = c; }
            else if (hue < 300.0) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            return Color.FromArgb(
                ClampByte((r + m) * 255.0),
                ClampByte((g + m) * 255.0),
                ClampByte((b + m) * 255.0));
        }

        private static Color SamplePalette(Color[] palette, double t)
        {
            double wrapped = t - Math.Floor(t);
            double scaled = wrapped * palette.Length;
            int idx = (int)Math.Floor(scaled) % palette.Length;
            int next = (idx + 1) % palette.Length;
            double frac = scaled - Math.Floor(scaled);

            Color a = palette[idx];
            Color b = palette[next];
            return Color.FromArgb(
                Lerp(a.R, b.R, frac),
                Lerp(a.G, b.G, frac),
                Lerp(a.B, b.B, frac));
        }

        private static Color ScaleColor(Color c, double factor)
        {
            return Color.FromArgb(
                ClampByte(c.R * factor),
                ClampByte(c.G * factor),
                ClampByte(c.B * factor));
        }

        private static byte Lerp(byte a, byte b, double t)
        {
            return ClampByte(a + (b - a) * t);
        }

        private static byte ClampByte(double value)
        {
            if (value <= 0) return 0;
            if (value >= 255) return 255;
            return (byte)Math.Round(value);
        }

        private static string GetCopyrightText()
        {
            try
            {
                var attr = Attribute.GetCustomAttribute(
                    Assembly.GetExecutingAssembly(),
                    typeof(AssemblyCopyrightAttribute)) as AssemblyCopyrightAttribute;
                if (attr != null && !string.IsNullOrWhiteSpace(attr.Copyright))
                    return attr.Copyright;
            }
            catch
            {
            }
            return "Copyright (c) 2026 rdevz-ph";
        }

        private void OpenControlCenter()
        {
            string cc40 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "CC40.exe");
            if (!File.Exists(cc40))
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = cc40,
                    WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        private void ExitApp()
        {
            _running = false;
            try
            {
                if (_worker != null && _worker.IsAlive)
                    _worker.Join(500);
            }
            catch
            {
            }
            _tray.Visible = false;
            _tray.Dispose();
            ExitThread();
        }
    }
}
