# Acer RGB Controller for Windows

Built by **rdevz-ph** for **Acer Aspire 7**.

A lightweight Windows keyboard backlight controller for Clevo-based Acer laptops (such as the Acer Aspire A715-59G) that expose the `CLEVO_GET` WMI interface.

Because the keyboard firmware only supports static colors and basic hardware modes, this project renders smooth RGB animations in software and sends color updates to `root\WMI:CLEVO_GET` (`SetKBLED`).

## Preview and Comparison

This repository provides two ways to run RGB keyboard animations. You only need to use one of them.

| `AcerRgbController.exe` (Standalone App) | `ControlCenterPatcher.exe` (Acer Control Center Patcher) |
| :---: | :---: |
| <img src="preview/acer_rgb_controller.gif" alt="Acer RGB Controller Preview" width="260" /> | <img src="preview/cc_patched.gif" alt="Acer Control Center Patcher Preview" width="260" /> |

| | `AcerRgbController.exe` | `ControlCenterPatcher.exe` |
|---|---|---|
| **How it works** | Runs as its own standalone desktop app | Patches a separate copy of Acer Control Center and runs `AcerLedRunner.exe` in the background |
| **Needs Acer Control Center** | No | Yes (uses a local copy without changing the Windows Store package) |
| **Administrator permission** | Required | Not required |
| **Where you change lighting** | Standalone window or system tray icon | Inside the patched Acer Control Center |
| **Files needed** | `AcerRgbController.exe` | `ControlCenterPatcher.exe` and `AcerLedRunner.exe` in the same folder |
| **Best for** | Users who want a single lightweight app without Acer Control Center | Users who prefer using Acer Control Center without Administrator prompts |

## Features

- Smooth software-rendered animations: `Rainbow`, `Breathe`, `BreatheRainbow`, `Cycle`, `Ocean`, `Sunset`, `Strobe`, `Static`, and `Off`
- Animation speed slider (`0.2x` to `4.0x`)
- Base color picker and hex input (used by `Breathe`, `Strobe`, and `Static`)
- Optional `Brightness` checkbox and slider (leave unchecked to keep using your `Fn` brightness keys)
- System tray icon with quick mode switching and an option to start minimized
- Option to start automatically on Windows boot (via a highest-privilege Task Scheduler logon task, avoiding UAC prompts)
- Automatically saves settings to `acer-rgb-config.json`

## Requirements

- Windows 10 or Windows 11 (x64)
- Administrator privileges (required by Windows to call `root\WMI:CLEVO_GET`)
- .NET Framework 4.x (built into Windows)

## Build

Run the build script from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This compiles `AcerRgbController.exe` using the built-in .NET Framework C# compiler (`csc.exe`).

## Usage

1. Run `AcerRgbController.exe` and accept the Administrator prompt.
2. Choose an animation mode and adjust the **Animation Speed** slider.
3. For `Breathe`, `Strobe`, or `Static`, choose a color using **Pick Color** or enter a 6-digit hex code.
4. Click **Minimize to Tray** (or close the window) to keep it running in the background. Right-click the tray icon and click **Exit** to quit.

## Troubleshooting

- WMI connection status is shown at the bottom of the window (`Connected to CLEVO_GET`).
- Connection events and WMI errors are logged to `acer-rgb.log` in the same folder as `AcerRgbController.exe`.

## Acer Control Center LED Patcher

If you prefer controlling keyboard lighting from Acer Control Center instead of running `AcerRgbController.exe`, this repository also includes `ControlCenterPatcher.exe` and `AcerLedRunner.exe` (source files in `cc-patcher/`).

On single-zone keyboards, Acer Control Center only shows Static and Breathe modes. The patcher copies your installed Control Center to `%LocalAppData%\AcerControlCenterMod\CC40` without modifying the Windows Store package, unlocks all LED animation tabs and the LED Speed slider, and installs `AcerLedRunner.exe` to run the animations in the background without requiring Administrator privileges.

### Control Center Mode Mapping

| Control Center Tab | Animation |
|---|---|
| Static | Hardware static color (Zone 1) |
| Random | Smooth single-color breathe (Zone 1 color) |
| Breathe | Rainbow breathe |
| Cycle | Red, green, and blue cycle |
| Wave | Smooth rainbow |
| Dance | Ocean |
| Tempo | Sunset |
| Blink | Strobe (Zone 1 color) |

### Build the Patcher

Run the patcher build script from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\cc-patcher\build-patcher.ps1
```

This compiles `ControlCenterPatcher.exe` and `AcerLedRunner.exe` in the repository root. Keep both files in the same folder when enabling the patch.

### Use the Patcher

1. Run `ControlCenterPatcher.exe`.
2. Click **Enable Patch** to copy your installed Control Center, apply the patch, and start `AcerLedRunner.exe` in the background.
3. Click **Launch Control Center** to open the patched copy, or click **Create Desktop Shortcut** for quick access.
4. Pick any animation and adjust the **Brightness** and **LED Speed** sliders in the LED Keyboard tab. Animations keep running after you close Control Center and resume automatically when you sign in to Windows.
5. Click **Disable Patch** at any time to stop the background runner, remove its startup entry, and restore the original unpatched file from backup.

Command-line flags are also supported: `--status`, `--enable`, `--disable`, `--toggle`, and `--launch`.

## License

This project is licensed under the [MIT License](LICENSE).
