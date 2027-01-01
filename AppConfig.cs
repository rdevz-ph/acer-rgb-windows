using System;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;

namespace AcerRgbWindows
{
    public enum RgbMode
    {
        Rainbow,
        Breathe,
        BreatheRainbow,
        Cycle,
        Ocean,
        Sunset,
        Strobe,
        Static,
        Off
    }

    public enum ConnectionMethod
    {
        InsydeDchu,
        ClevoWmi
    }

    public sealed class AppConfig
    {
        public string Mode { get; set; }
        public string Method { get; set; }
        public int SpeedPercent { get; set; }
        public int Brightness { get; set; }
        public bool ManageBrightness { get; set; }
        public string ColorHex { get; set; }
        public bool StartMinimized { get; set; }

        public AppConfig()
        {
            Mode = RgbMode.Rainbow.ToString();
            Method = ConnectionMethod.InsydeDchu.ToString();
            SpeedPercent = 100;
            Brightness = 255;
            ManageBrightness = false;
            ColorHex = "00B4FF";
            StartMinimized = false;
        }

        private static string ConfigPath
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "acer-rgb-config.json");
            }
        }

        [ScriptIgnore]
        public RgbMode ParsedMode
        {
            get
            {
                RgbMode m;
                return Enum.TryParse(Mode, true, out m) ? m : RgbMode.Rainbow;
            }
            set { Mode = value.ToString(); }
        }

        [ScriptIgnore]
        public ConnectionMethod ParsedMethod
        {
            get
            {
                ConnectionMethod m;
                return Enum.TryParse(Method, true, out m) ? m : ConnectionMethod.InsydeDchu;
            }
            set { Method = value.ToString(); }
        }

        [ScriptIgnore]
        public Color ParsedColor
        {
            get
            {
                try
                {
                    string hex = (ColorHex ?? "00B4FF").Trim().TrimStart('#');
                    if (hex.Length == 6)
                    {
                        int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                        int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                        int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                        return Color.FromArgb(r, g, b);
                    }
                }
                catch { }
                return Color.FromArgb(0, 180, 255);
            }
            set
            {
                ColorHex = string.Format("{0:X2}{1:X2}{2:X2}", value.R, value.G, value.B);
            }
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var serializer = new JavaScriptSerializer();
                    var cfg = serializer.Deserialize<AppConfig>(json);
                    if (cfg != null)
                        return cfg;
                }
            }
            catch { }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                var serializer = new JavaScriptSerializer();
                File.WriteAllText(ConfigPath, serializer.Serialize(this));
            }
            catch { }
        }
    }
}
