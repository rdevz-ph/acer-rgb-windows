using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AcerRgbWindows
{
    public sealed class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;

        private readonly ClevoWmi _wmi;
        private readonly AnimationEngine _engine;
        private readonly AppConfig _config;

        private Panel _previewBar;
        private ComboBox _modeCombo;
        private ComboBox _methodCombo;
        private TrackBar _speedSlider;
        private Label _speedValueLabel;
        private CheckBox _brightnessCheck;
        private TrackBar _brightnessSlider;
        private Label _brightnessValueLabel;
        private Button _colorButton;
        private TextBox _hexInput;
        private Label _statusLabel;
        private CheckBox _startMinimizedCheck;
        private CheckBox _startWithWindowsCheck;

        private NotifyIcon _trayIcon;
        private bool _allowClose;
        private bool _updatingUi;

        public MainForm()
        {
            _config = AppConfig.Load();
            _wmi = new ClevoWmi();
            _wmi.PreferredMethod = _config.ParsedMethod;
            _engine = new AnimationEngine(_wmi);

            InitializeWindow();
            InitializeTray();
            LoadConfigToUi();

            _engine.FrameRendered += OnFrameRendered;
            _engine.StatusChanged += OnStatusChanged;

            ReconnectBackend();

            ApplyCurrentSettings();
            _engine.Start();
        }

        private void ReconnectBackend()
        {
            _wmi.PreferredMethod = _config.ParsedMethod;
            if (_wmi.Connect())
            {
                _statusLabel.Text = "Connected to " + (_wmi.BackendName ?? "keyboard controller");
                _wmi.SetCustomMode();
                if (_config.ManageBrightness)
                    _wmi.SetBrightness((byte)_config.Brightness);
            }
            else
            {
                _statusLabel.Text = "Connection error: " + (_wmi.LastError ?? "Driver not found");
            }
        }

        private void InitializeWindow()
        {
            Text = "Acer RGB Controller (Clevo WMI)";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(430, 448);
            BackColor = Color.FromArgb(24, 24, 27);
            ForeColor = Color.FromArgb(240, 240, 245);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _previewBar = new Panel
            {
                Location = new Point(20, 18),
                Size = new Size(390, 14),
                BackColor = _config.ParsedColor
            };
            Controls.Add(_previewBar);

            int y = 48;
            AddLabel("Animation Mode", 20, y);
            _modeCombo = new ComboBox
            {
                Location = new Point(160, y - 3),
                Size = new Size(250, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = ForeColor,
                FlatStyle = FlatStyle.Flat
            };
            _modeCombo.Items.AddRange(new object[]
            {
                "Rainbow",
                "Breathe",
                "BreatheRainbow",
                "Cycle",
                "Ocean",
                "Sunset",
                "Strobe",
                "Static",
                "Off"
            });
            _modeCombo.SelectedIndexChanged += (s, e) => OnSettingChanged();
            Controls.Add(_modeCombo);

            y += 44;
            AddLabel("Animation Speed", 20, y);
            _speedValueLabel = new Label
            {
                Location = new Point(355, y),
                Size = new Size(55, 22),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(161, 161, 170)
            };
            Controls.Add(_speedValueLabel);

            _speedSlider = new TrackBar
            {
                Location = new Point(156, y - 4),
                Size = new Size(195, 32),
                Minimum = 20,
                Maximum = 400,
                TickFrequency = 40,
                SmallChange = 10,
                LargeChange = 25
            };
            _speedSlider.ValueChanged += (s, e) =>
            {
                _speedValueLabel.Text = (_speedSlider.Value / 100.0).ToString("0.0") + "x";
                OnSettingChanged();
            };
            Controls.Add(_speedSlider);

            y += 46;
            AddLabel("Base Color", 20, y);
            _colorButton = new Button
            {
                Location = new Point(160, y - 3),
                Size = new Size(90, 28),
                FlatStyle = FlatStyle.Flat,
                Text = "Pick Color",
                BackColor = _config.ParsedColor,
                ForeColor = Color.White
            };
            _colorButton.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
            _colorButton.Click += OnPickColorClick;
            Controls.Add(_colorButton);

            _hexInput = new TextBox
            {
                Location = new Point(260, y - 1),
                Size = new Size(90, 26),
                MaxLength = 7,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = ForeColor,
                BorderStyle = BorderStyle.FixedSingle
            };
            _hexInput.Leave += (s, e) => ApplyHexInput();
            _hexInput.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ApplyHexInput();
                }
            };
            Controls.Add(_hexInput);

            y += 46;
            _brightnessCheck = new CheckBox
            {
                Location = new Point(20, y),
                Size = new Size(135, 24),
                Text = "Brightness",
                ForeColor = ForeColor
            };
            _brightnessCheck.CheckedChanged += (s, e) =>
            {
                _brightnessSlider.Enabled = _brightnessCheck.Checked;
                OnSettingChanged();
            };
            Controls.Add(_brightnessCheck);

            _brightnessValueLabel = new Label
            {
                Location = new Point(355, y),
                Size = new Size(55, 22),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(161, 161, 170)
            };
            Controls.Add(_brightnessValueLabel);

            _brightnessSlider = new TrackBar
            {
                Location = new Point(156, y - 4),
                Size = new Size(195, 32),
                Minimum = 0,
                Maximum = 255,
                TickFrequency = 32
            };
            _brightnessSlider.ValueChanged += (s, e) =>
            {
                int pct = (int)Math.Round(_brightnessSlider.Value * 100.0 / 255.0);
                _brightnessValueLabel.Text = pct + "%";
                OnSettingChanged();
            };
            Controls.Add(_brightnessSlider);

            y += 48;
            AddLabel("Method", 20, y);
            _methodCombo = new ComboBox
            {
                Location = new Point(160, y - 3),
                Size = new Size(250, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = ForeColor,
                FlatStyle = FlatStyle.Flat
            };
            _methodCombo.Items.AddRange(new object[]
            {
                "InsydeDCHU (Recommended)",
                "CLEVO_GET (WMI)"
            });
            _methodCombo.SelectedIndexChanged += (s, e) => OnMethodChanged();
            Controls.Add(_methodCombo);

            y += 44;
            _startMinimizedCheck = new CheckBox
            {
                Location = new Point(20, y),
                Size = new Size(220, 24),
                Text = "Start minimized to tray",
                ForeColor = Color.FromArgb(200, 200, 210)
            };
            _startMinimizedCheck.CheckedChanged += (s, e) => OnSettingChanged();
            Controls.Add(_startMinimizedCheck);

            _startWithWindowsCheck = new CheckBox
            {
                Location = new Point(20, y + 28),
                Size = new Size(220, 24),
                Text = "Start on Windows boot",
                ForeColor = Color.FromArgb(200, 200, 210)
            };
            _startWithWindowsCheck.CheckedChanged += OnStartWithWindowsChanged;
            Controls.Add(_startWithWindowsCheck);

            var hideBtn = new Button
            {
                Location = new Point(280, y + 4),
                Size = new Size(130, 30),
                Text = "Minimize to Tray",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = ForeColor
            };
            hideBtn.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
            hideBtn.Click += (s, e) => HideToTray();
            Controls.Add(hideBtn);

            _statusLabel = new Label
            {
                Location = new Point(20, 393),
                Size = new Size(390, 22),
                ForeColor = Color.FromArgb(161, 161, 170),
                Text = "Initializing..."
            };
            Controls.Add(_statusLabel);

            var creditLabel = new Label
            {
                Location = new Point(20, 417),
                Size = new Size(390, 20),
                ForeColor = Color.FromArgb(113, 113, 122),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                Text = "Built by rdevz-ph for Acer Aspire 7"
            };
            Controls.Add(creditLabel);
        }

        private void AddLabel(string text, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(130, 22),
                ForeColor = Color.FromArgb(228, 228, 231)
            });
        }

        private void InitializeTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open Controls", null, (s, e) => ShowFromTray());
            menu.Items.Add(new ToolStripSeparator());

            foreach (string modeName in new[] { "Rainbow", "Breathe", "BreatheRainbow", "Cycle", "Ocean", "Sunset", "Strobe", "Static", "Off" })
            {
                string captured = modeName;
                menu.Items.Add(captured, null, (s, e) =>
                {
                    _modeCombo.SelectedItem = captured;
                });
            }

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) =>
            {
                _allowClose = true;
                Close();
            });

            Icon appIcon = SystemIcons.Application;
            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application; } catch { }

            _trayIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "Acer RGB Controller",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ShowFromTray();
        }

        private void LoadConfigToUi()
        {
            _updatingUi = true;
            _modeCombo.SelectedItem = _config.ParsedMode.ToString();
            if (_modeCombo.SelectedIndex < 0)
                _modeCombo.SelectedIndex = 0;

            _methodCombo.SelectedIndex = (_config.ParsedMethod == ConnectionMethod.ClevoWmi) ? 1 : 0;

            _speedSlider.Value = Math.Max(_speedSlider.Minimum, Math.Min(_speedSlider.Maximum, _config.SpeedPercent));
            _speedValueLabel.Text = (_speedSlider.Value / 100.0).ToString("0.0") + "x";

            _brightnessCheck.Checked = _config.ManageBrightness;
            _brightnessSlider.Enabled = _config.ManageBrightness;
            _brightnessSlider.Value = Math.Max(0, Math.Min(255, _config.Brightness));
            _brightnessValueLabel.Text = (int)Math.Round(_brightnessSlider.Value * 100.0 / 255.0) + "%";

            _startMinimizedCheck.Checked = _config.StartMinimized;
            _startWithWindowsCheck.Checked = StartupManager.IsEnabled();
            UpdateColorUi(_config.ParsedColor);
            _updatingUi = false;
        }

        private void OnStartWithWindowsChanged(object sender, EventArgs e)
        {
            if (_updatingUi)
                return;

            string err;
            if (!StartupManager.SetEnabled(_startWithWindowsCheck.Checked, out err))
            {
                _updatingUi = true;
                _startWithWindowsCheck.Checked = StartupManager.IsEnabled();
                _updatingUi = false;
                _statusLabel.Text = "Startup task error: " + (err ?? "Unknown");
            }
            else
            {
                _statusLabel.Text = _startWithWindowsCheck.Checked
                    ? "Enabled start on Windows boot"
                    : "Disabled start on Windows boot";
            }
        }

        private void OnMethodChanged()
        {
            if (_updatingUi)
                return;

            ConnectionMethod selected = (_methodCombo.SelectedIndex == 1)
                ? ConnectionMethod.ClevoWmi
                : ConnectionMethod.InsydeDchu;

            _config.ParsedMethod = selected;
            _config.Save();

            ReconnectBackend();

            if (selected == ConnectionMethod.ClevoWmi && !_wmi.IsConnected)
            {
                if (ClevoMofInstaller.IsInstalled())
                {
                    _statusLabel.Text = "clevomof.dll installed. Restart Windows to use CLEVO_GET.";
                    MessageBox.Show(
                        this,
                        "clevomof.dll is already registered in Windows WMI.\n\nPlease restart Windows for CLEVO_GET (WMI) to become available, or switch back to InsydeDCHU (Recommended).",
                        "Restart Required",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    DialogResult choice = MessageBox.Show(
                        this,
                        "CLEVO_GET (WMI) is not registered on this system yet.\n\n" +
                        "Run one-time setup to install clevomof.dll and register it with Windows WMI?\n" +
                        "(A Windows restart is required afterward.)",
                        "CLEVO_GET One-Time Setup",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);

                    if (choice == DialogResult.Yes)
                    {
                        string installErr;
                        if (ClevoMofInstaller.TryInstall(out installErr))
                        {
                            _statusLabel.Text = "clevomof.dll installed. Restart Windows to use CLEVO_GET.";
                            MessageBox.Show(
                                this,
                                "clevomof.dll was installed to:\n" + ClevoMofInstaller.InstallPath + "\n\n" +
                                "Please restart Windows for CLEVO_GET (WMI) to take effect.",
                                "Setup Complete",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        }
                        else
                        {
                            _statusLabel.Text = "clevomof.dll setup failed: " + (installErr ?? "Unknown error");
                            MessageBox.Show(
                                this,
                                "Failed to install clevomof.dll:\n" + (installErr ?? "Unknown error"),
                                "Setup Failed",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);
                        }
                    }
                    else
                    {
                        _updatingUi = true;
                        _methodCombo.SelectedIndex = 0;
                        _updatingUi = false;
                        _config.ParsedMethod = ConnectionMethod.InsydeDchu;
                        _config.Save();
                        ReconnectBackend();
                    }
                }
            }

            ApplyCurrentSettings();
        }

        private void OnSettingChanged()
        {
            if (_updatingUi)
                return;

            RgbMode mode;
            if (!Enum.TryParse(_modeCombo.SelectedItem as string ?? "Rainbow", out mode))
                mode = RgbMode.Rainbow;

            _config.ParsedMode = mode;
            _config.SpeedPercent = _speedSlider.Value;
            _config.ManageBrightness = _brightnessCheck.Checked;
            _config.Brightness = _brightnessSlider.Value;
            _config.StartMinimized = _startMinimizedCheck.Checked;
            _config.Save();

            ApplyCurrentSettings();
        }

        private void ApplyCurrentSettings()
        {
            _engine.Configure(_config.ParsedMode, _config.SpeedPercent, _config.ParsedColor);
            if (_config.ManageBrightness)
                _wmi.SetBrightness((byte)_config.Brightness);
        }

        private void OnPickColorClick(object sender, EventArgs e)
        {
            using (var dlg = new ColorDialog { Color = _config.ParsedColor, FullOpen = true })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _config.ParsedColor = dlg.Color;
                    _config.Save();
                    UpdateColorUi(dlg.Color);
                    ApplyCurrentSettings();
                }
            }
        }

        private void ApplyHexInput()
        {
            string raw = (_hexInput.Text ?? "").Trim().TrimStart('#');
            if (raw.Length == 6)
            {
                try
                {
                    int r = Convert.ToInt32(raw.Substring(0, 2), 16);
                    int g = Convert.ToInt32(raw.Substring(2, 2), 16);
                    int b = Convert.ToInt32(raw.Substring(4, 2), 16);
                    var c = Color.FromArgb(r, g, b);
                    _config.ParsedColor = c;
                    _config.Save();
                    UpdateColorUi(c);
                    ApplyCurrentSettings();
                    return;
                }
                catch { }
            }
            UpdateColorUi(_config.ParsedColor);
        }

        private void UpdateColorUi(Color c)
        {
            _colorButton.BackColor = c;
            _colorButton.ForeColor = (c.R * 0.299 + c.G * 0.587 + c.B * 0.114) > 150 ? Color.Black : Color.White;
            _hexInput.Text = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private void OnFrameRendered(Color c)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (!IsDisposed)
                        _previewBar.BackColor = c;
                }));
            }
            catch { }
        }

        private void OnStatusChanged(string msg)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (!IsDisposed)
                        _statusLabel.Text = msg;
                }));
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int useDark = 1;
            if (DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkModeBefore20H1, ref useDark, sizeof(int));
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_config != null && _config.StartMinimized && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        private void HideToTray()
        {
            Hide();
            ShowInTaskbar = false;
        }

        private void ShowFromTray()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            _engine.Stop();
            _engine.Dispose();
            _wmi.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            base.OnFormClosing(e);
        }
    }
}
