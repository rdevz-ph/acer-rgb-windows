using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ControlCenterPatcher
{
    public sealed class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;

        private readonly PatchManager _manager;

        private Panel _statusBadge;
        private Label _statusValueLabel;
        private Label _storePathLabel;
        private Label _localPathLabel;
        private Button _toggleButton;
        private Button _launchButton;
        private Button _shortcutButton;
        private Button _openFolderButton;
        private Label _footerLabel;

        private PatchStatus _currentStatus;
        private bool _busy;

        public MainForm(PatchManager manager)
        {
            _manager = manager;
            InitializeWindow();
            RefreshStatus();
        }

        private void InitializeWindow()
        {
            Text = "Acer Control Center LED Patcher";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(470, 325);
            BackColor = Color.FromArgb(24, 24, 27);
            ForeColor = Color.FromArgb(240, 240, 245);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var titleLabel = new Label
            {
                Text = "Control Center LED Animation Patch",
                Location = new Point(20, 18),
                Size = new Size(430, 24),
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(244, 244, 248)
            };
            Controls.Add(titleLabel);

            var descLabel = new Label
            {
                Text = "Unlocks all LED animations and speed control in a standalone copy of Acer Control Center without modifying the Windows Store package.",
                Location = new Point(20, 46),
                Size = new Size(430, 44),
                ForeColor = Color.FromArgb(161, 161, 170)
            };
            Controls.Add(descLabel);

            var card = new Panel
            {
                Location = new Point(20, 96),
                Size = new Size(430, 96),
                BackColor = Color.FromArgb(32, 32, 37)
            };
            Controls.Add(card);

            _statusBadge = new Panel
            {
                Location = new Point(14, 15),
                Size = new Size(10, 10),
                BackColor = Color.FromArgb(113, 113, 122)
            };
            card.Controls.Add(_statusBadge);

            _statusValueLabel = new Label
            {
                Location = new Point(32, 10),
                Size = new Size(384, 20),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = ForeColor
            };
            card.Controls.Add(_statusValueLabel);

            _storePathLabel = new Label
            {
                Location = new Point(14, 40),
                Size = new Size(402, 20),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(161, 161, 170)
            };
            card.Controls.Add(_storePathLabel);

            _localPathLabel = new Label
            {
                Location = new Point(14, 62),
                Size = new Size(402, 20),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(161, 161, 170)
            };
            card.Controls.Add(_localPathLabel);

            _toggleButton = CreateButton("Enable Patch", 20, 208, 210, 36, Color.FromArgb(37, 99, 235));
            _toggleButton.Click += async (s, e) => await TogglePatchAsync();
            Controls.Add(_toggleButton);

            _launchButton = CreateButton("Launch Control Center", 240, 208, 210, 36, Color.FromArgb(39, 39, 42));
            _launchButton.Click += (s, e) => LaunchControlCenter();
            Controls.Add(_launchButton);

            _shortcutButton = CreateButton("Create Desktop Shortcut", 20, 254, 210, 32, Color.FromArgb(39, 39, 42));
            _shortcutButton.Click += (s, e) => CreateShortcut();
            Controls.Add(_shortcutButton);

            _openFolderButton = CreateButton("Open Copy Folder", 240, 254, 210, 32, Color.FromArgb(39, 39, 42));
            _openFolderButton.Click += (s, e) => OpenLocalFolder();
            Controls.Add(_openFolderButton);

            _footerLabel = new Label
            {
                Location = new Point(20, 297),
                Size = new Size(430, 20),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Text = "Ready."
            };
            Controls.Add(_footerLabel);
        }

        private Button CreateButton(string text, int x, int y, int width, int height, Color backColor)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = backColor,
                ForeColor = ForeColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
            btn.FlatAppearance.BorderSize = 1;
            return btn;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int useDark = 1;
            DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
            DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkModeBefore20H1, ref useDark, sizeof(int));
        }

        private void RefreshStatus()
        {
            _currentStatus = _manager.GetStatus();

            _storePathLabel.Text = "Store package: " + (_currentStatus.StoreCc40Dir ?? "Not found");
            _localPathLabel.Text = "Standalone copy: " + _currentStatus.LocalCc40Dir;

            switch (_currentStatus.State)
            {
                case InstallState.Patched:
                    _statusBadge.BackColor = Color.FromArgb(34, 197, 94);
                    _statusValueLabel.Text = "Patch ON (Multi-zone LED effects enabled)";
                    _toggleButton.Text = "Disable Patch";
                    _toggleButton.BackColor = Color.FromArgb(185, 28, 28);
                    _toggleButton.Enabled = !_busy;
                    _launchButton.Enabled = !_busy;
                    _shortcutButton.Enabled = !_busy;
                    _openFolderButton.Enabled = !_busy;
                    break;

                case InstallState.Unpatched:
                    _statusBadge.BackColor = Color.FromArgb(234, 179, 8);
                    _statusValueLabel.Text = "Patch OFF (Original 1-zone LED page)";
                    _toggleButton.Text = "Enable Patch";
                    _toggleButton.BackColor = Color.FromArgb(37, 99, 235);
                    _toggleButton.Enabled = !_busy;
                    _launchButton.Enabled = !_busy;
                    _shortcutButton.Enabled = !_busy;
                    _openFolderButton.Enabled = !_busy;
                    break;

                case InstallState.NotCopied:
                    _statusBadge.BackColor = Color.FromArgb(113, 113, 122);
                    _statusValueLabel.Text = "Not set up yet (click Enable Patch to copy & patch)";
                    _toggleButton.Text = "Enable Patch";
                    _toggleButton.BackColor = Color.FromArgb(37, 99, 235);
                    _toggleButton.Enabled = !_busy && !string.IsNullOrEmpty(_currentStatus.StoreCc40Dir);
                    _launchButton.Enabled = false;
                    _shortcutButton.Enabled = false;
                    _openFolderButton.Enabled = Directory.Exists(_currentStatus.LocalCc40Dir);
                    break;

                default:
                    _statusBadge.BackColor = Color.FromArgb(239, 68, 68);
                    _statusValueLabel.Text = "Unknown KBLED.dll version";
                    _toggleButton.Text = "Disable Patch";
                    _toggleButton.BackColor = Color.FromArgb(63, 63, 70);
                    _toggleButton.Enabled = !_busy && _currentStatus.HasBackup;
                    _launchButton.Enabled = !_busy;
                    _shortcutButton.Enabled = !_busy;
                    _openFolderButton.Enabled = !_busy;
                    break;
            }
        }

        private async Task TogglePatchAsync()
        {
            if (_busy)
                return;

            bool disable = _currentStatus != null && _currentStatus.State == InstallState.Patched;
            if (!disable && PatchManager.IsControllerRunning())
            {
                ShowControllerConflictWarning();
                return;
            }

            SetBusy(true, disable ? "Disabling patch..." : "Enabling patch...");

            try
            {
                await Task.Run(() =>
                {
                    Action<string> progress = msg => BeginInvoke(new Action(() => _footerLabel.Text = msg));
                    if (disable)
                        _manager.DisablePatch(progress);
                    else
                        _manager.EnablePatch(progress);
                });

                _footerLabel.Text = disable
                    ? "Patch disabled. Launch Control Center to verify."
                    : "Patch enabled. Launch Control Center to use the new effects.";
            }
            catch (Exception ex)
            {
                _footerLabel.Text = "Error: " + ex.Message;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false, null);
                RefreshStatus();
            }
        }

        private void LaunchControlCenter()
        {
            if (_currentStatus != null && _currentStatus.State == InstallState.Patched && PatchManager.IsControllerRunning())
            {
                ShowControllerConflictWarning();
                return;
            }

            try
            {
                _manager.LaunchControlCenter();
                _footerLabel.Text = "Launched standalone Control Center.";
            }
            catch (Exception ex)
            {
                _footerLabel.Text = "Launch failed: " + ex.Message;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowControllerConflictWarning()
        {
            _footerLabel.Text = "Please exit Acer RGB Controller from the system tray first.";
            MessageBox.Show(
                this,
                "Acer RGB Controller (AcerRgbController.exe) is currently running.\n\n" +
                "Please exit it from the system tray before starting Acer Control Center LED Runner to avoid conflicting keyboard color updates.",
                Text,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private void CreateShortcut()
        {
            try
            {
                string path = _manager.CreateDesktopShortcut();
                _footerLabel.Text = "Shortcut created on Desktop.";
                MessageBox.Show(this, "Created shortcut:\n" + path, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                _footerLabel.Text = "Shortcut failed: " + ex.Message;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenLocalFolder()
        {
            if (!Directory.Exists(_manager.LocalCc40Dir))
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _manager.LocalCc40Dir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _footerLabel.Text = "Could not open folder: " + ex.Message;
            }
        }

        private void SetBusy(bool busy, string message)
        {
            _busy = busy;
            _toggleButton.Enabled = !busy;
            _launchButton.Enabled = !busy;
            _shortcutButton.Enabled = !busy;
            _openFolderButton.Enabled = !busy;
            if (message != null)
                _footerLabel.Text = message;
        }
    }
}
