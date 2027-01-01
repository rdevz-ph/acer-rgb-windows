using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace AcerRgbWindows
{
    /// <summary>
    /// Software animation engine that renders smooth RGB frames (~25 fps / 40 ms)
    /// and sends them to ClevoWmi.SetColor.
    /// </summary>
    public sealed class AnimationEngine : IDisposable
    {
        private const int FrameIntervalMs = 40;

        private readonly ClevoWmi _wmi;
        private readonly object _stateLock = new object();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private Thread _worker;
        private volatile bool _running;

        private RgbMode _mode = RgbMode.Rainbow;
        private double _speedMultiplier = 1.0;
        private Color _staticColor = Color.FromArgb(0, 180, 255);
        private bool _forceImmediateUpdate = true;

        private byte _lastR = 255, _lastG = 255, _lastB = 255;
        private bool _hasLastColor = false;

        public event Action<Color> FrameRendered;
        public event Action<string> StatusChanged;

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

        public AnimationEngine(ClevoWmi wmi)
        {
            _wmi = wmi;
        }

        public void Configure(RgbMode mode, int speedPercent, Color staticColor)
        {
            lock (_stateLock)
            {
                _mode = mode;
                _speedMultiplier = Math.Max(0.1, Math.Min(5.0, speedPercent / 100.0));
                _staticColor = staticColor;
                _forceImmediateUpdate = true;
            }
        }

        public void Start()
        {
            if (_running)
                return;

            _running = true;
            _wmi.SetCustomMode();

            _worker = new Thread(RunLoop)
            {
                IsBackground = true,
                Name = "AcerRgbAnimationLoop"
            };
            _worker.Start();
        }

        public void Stop()
        {
            _running = false;
            if (_worker != null && _worker.IsAlive)
            {
                _worker.Join(500);
            }
        }

        private void RunLoop()
        {
            double phase = 0.0;
            long lastMs = _clock.ElapsedMilliseconds;
            bool lastConnected = _wmi.IsConnected;

            while (_running)
            {
                long nowMs = _clock.ElapsedMilliseconds;
                double dt = (nowMs - lastMs) / 1000.0;
                lastMs = nowMs;

                RgbMode mode;
                double speed;
                Color baseColor;
                bool force;

                lock (_stateLock)
                {
                    mode = _mode;
                    speed = _speedMultiplier;
                    baseColor = _staticColor;
                    force = _forceImmediateUpdate;
                    _forceImmediateUpdate = false;
                }

                phase += dt * speed;
                Color target = EvaluateFrame(mode, phase, baseColor);

                if (force || !_hasLastColor || target.R != _lastR || target.G != _lastG || target.B != _lastB)
                {
                    bool ok = _wmi.SetColor(target.R, target.G, target.B, true);
                    if (ok)
                    {
                        _lastR = target.R;
                        _lastG = target.G;
                        _lastB = target.B;
                        _hasLastColor = true;
                        if (!lastConnected)
                        {
                            lastConnected = true;
                            RaiseStatus("Connected to " + (_wmi.BackendName ?? "keyboard controller"));
                        }
                    }
                    else
                    {
                        if (lastConnected)
                        {
                            lastConnected = false;
                            RaiseStatus("Connection error: " + (_wmi.LastError ?? "Unknown"));
                        }
                    }
                }

                var handler = FrameRendered;
                if (handler != null)
                    handler(target);

                Thread.Sleep(FrameIntervalMs);
            }
        }

        private static Color EvaluateFrame(RgbMode mode, double phase, Color baseColor)
        {
            switch (mode)
            {
                case RgbMode.Off:
                    return Color.Black;

                case RgbMode.Static:
                    return baseColor;

                case RgbMode.Breathe:
                {
                    // Smooth sine wave between 5% and 100% intensity (4.0s default period)
                    double s = 0.5 - 0.5 * Math.Cos(phase * Math.PI * 0.5);
                    double level = 0.04 + 0.96 * s;
                    return ScaleColor(baseColor, level);
                }

                case RgbMode.BreatheRainbow:
                {
                    // Each breath cycle transitions to the next rainbow color
                    double cyclePos = phase * 0.25; // 4s per breath
                    int idx = (int)Math.Floor(cyclePos) % RainbowPalette.Length;
                    if (idx < 0) idx += RainbowPalette.Length;
                    double frac = cyclePos - Math.Floor(cyclePos);
                    double level = Math.Sin(frac * Math.PI);
                    return ScaleColor(RainbowPalette[idx], level);
                }

                case RgbMode.Rainbow:
                    return InterpolatePalette(RainbowPalette, phase * 0.35);

                case RgbMode.Cycle:
                    return InterpolatePalette(CyclePalette, phase * 0.25);

                case RgbMode.Ocean:
                    return InterpolatePalette(OceanPalette, phase * 0.28);

                case RgbMode.Sunset:
                    return InterpolatePalette(SunsetPalette, phase * 0.28);

                case RgbMode.Strobe:
                {
                    double step = phase * 4.0;
                    bool on = ((int)Math.Floor(step) % 2) == 0;
                    return on ? baseColor : Color.Black;
                }

                default:
                    return baseColor;
            }
        }

        private static Color ScaleColor(Color c, double factor)
        {
            factor = Math.Max(0.0, Math.Min(1.0, factor));
            return Color.FromArgb(
                (int)Math.Round(c.R * factor),
                (int)Math.Round(c.G * factor),
                (int)Math.Round(c.B * factor));
        }

        private static Color InterpolatePalette(Color[] palette, double pos)
        {
            int count = palette.Length;
            double wrapped = pos % count;
            if (wrapped < 0) wrapped += count;

            int i0 = (int)Math.Floor(wrapped) % count;
            int i1 = (i0 + 1) % count;
            double t = wrapped - Math.Floor(wrapped);

            Color a = palette[i0];
            Color b = palette[i1];

            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        private void RaiseStatus(string message)
        {
            var handler = StatusChanged;
            if (handler != null)
                handler(message);
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
