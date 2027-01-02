# Acer RGB Controller for Windows

[![Download from GitHub Releases](https://img.shields.io/badge/Download-GitHub_Releases-2563EB?style=for-the-badge)](https://github.com/rdevz-ph/acer-rgb-windows/releases)

Built by **rdevz-ph** for **Acer Aspire 7**.

A lightweight Windows keyboard backlight controller for Clevo-based Acer laptops (such as the Acer Aspire A715-59G).

Because the keyboard firmware only supports static colors and basic hardware modes, this project renders smooth RGB animations in software and sends color updates using either the recommended `InsydeDCHU` driver (`InsydeDCHU.dll`, `SetDCHU_Data`) or the `CLEVO_GET` WMI interface (`root\WMI:CLEVO_GET`, `SetKBLED`).

> [!WARNING]
> This is an unofficial, independent project and is not affiliated with, endorsed by, or supported by Acer, Clevo, Insyde, or any other company. All product names and trademarks belong to their respective owners.
>
> All release `.exe` files are built automatically from this repository's source code through [GitHub Actions](https://github.com/rdevz-ph/acer-rgb-windows/actions). No executables are manually built or distributed outside of the workflow, and nothing hidden or suspicious is embedded in them.
>
> This software communicates directly with your laptop's keyboard backlight interface and patches a separate local copy of Acer Control Center. It is provided "as is" without any warranty. Use it at your own risk.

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
| **Files needed** | `AcerRgbController.exe` | `ControlCenterPatcher.exe` |
| **Best for** | Users who want a single lightweight app without Acer Control Center | Users who prefer using Acer Control Center without Administrator prompts |

## Features

- Smooth software-rendered animations: `Rainbow`, `Breathe`, `BreatheRainbow`, `Cycle`, `Ocean`, `Sunset`, `Strobe`, `Static`, and `Off`
- Connection method selector: **InsydeDCHU (Recommended)** or **CLEVO_GET (WMI)**, with built-in one-time `clevomof.dll` setup for systems where `CLEVO_GET` is not registered yet
- Animation speed slider (`0.2x` to `4.0x`)
- Base color picker and hex input (used by `Breathe`, `Strobe`, and `Static`)
- Optional `Brightness` checkbox and slider (leave unchecked to keep using your `Fn` brightness keys)
- System tray icon with quick mode switching and an option to start minimized
- Option to start automatically on Windows boot (via a highest-privilege Task Scheduler logon task, avoiding UAC prompts)
- Automatically saves settings to `acer-rgb-config.json`

## Requirements

- Windows 10 or Windows 11 (x64)
- Administrator privileges for `AcerRgbController.exe` (required for `CLEVO_GET` WMI, one-time `clevomof.dll` setup, and the boot startup task)
- .NET Framework 4.x (built into Windows)

## Build

Run the build script from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This compiles `AcerRgbController.exe` using the built-in .NET Framework C# compiler (`csc.exe`).

## Usage

1. Run `AcerRgbController.exe` and accept the Administrator prompt.
2. Keep **Method** set to **InsydeDCHU (Recommended)**, or switch to **CLEVO_GET (WMI)** if needed. If `CLEVO_GET` is not registered on your system yet, accept the one-time setup prompt and restart Windows.
3. Choose an animation mode and adjust the **Animation Speed** slider.
4. For `Breathe`, `Strobe`, or `Static`, choose a color using **Pick Color** or enter a 6-digit hex code.
5. Click **Minimize to Tray** (or close the window) to keep it running in the background. Right-click the tray icon and click **Exit** to quit.

## Troubleshooting

- Connection status is shown at the bottom of the window (`Connected to InsydeDCHU` or `Connected to CLEVO_GET`).
- If `CLEVO_GET (WMI)` shows an `Invalid class` error, accept the built-in `clevomof.dll` setup prompt and restart Windows.
- Connection events and errors are logged to `acer-rgb.log` in the same folder as `AcerRgbController.exe`.

## Acer Control Center LED Patcher

If you prefer controlling keyboard lighting from Acer Control Center instead of running `AcerRgbController.exe`, this repository also includes `ControlCenterPatcher.exe` (source files in `cc-patcher/`).

On single-zone keyboards, Acer Control Center only shows Static and Breathe modes. The patcher copies your installed Control Center to `%LocalAppData%\AcerControlCenterMod\CC40` without modifying the Windows Store package, unlocks all LED animation tabs and the LED Speed slider, and extracts its built-in background runner (`AcerLedRunner.exe`) into that folder so animations run without requiring Administrator privileges.

> [!NOTE]
> If the patcher reports that your Control Center version is not supported, install [Acer Care Center / Control Center 7.039 (2025/08/12)](https://global-download.acer.com/GDFiles/Application/Application/Application_Acer_7.039_W11x64_A.zip?acerid=638905897436960498&Step1=&Step2=&Step3=ASPIRE%20A715-59G&OS=ALL&LC=en&BC=ACER&SC=AAP_5) and update it through the Microsoft Store if prompted, or use `AcerRgbController.exe` instead.

### Control Center Mode Mapping

| Control Center Tab | Animation |
|---|---|
| Static | Hardware static color (Zone 1) |
| Random | Random colors with smooth transitions |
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

This compiles a single standalone `ControlCenterPatcher.exe` (with `AcerLedRunner.exe` embedded inside it) in the repository root.

### Use the Patcher

1. Run `ControlCenterPatcher.exe`.
2. Click **Enable Patch** to copy your installed Control Center, apply the patch, and start `AcerLedRunner.exe` in the background.
3. Click **Launch Control Center** to open the patched copy, or click **Create Desktop Shortcut** for quick access.
4. Pick any animation and adjust the **Brightness** and **LED Speed** sliders in the LED Keyboard tab. Animations keep running after you close Control Center and resume automatically when you sign in to Windows.
5. Click **Disable Patch** at any time to stop the background runner, remove its startup entry, and restore the original unpatched file from backup.

Command-line flags are also supported: `--status`, `--enable`, `--disable`, `--toggle`, and `--launch`.

> [!TIP]
> If you find this tool helpful, you can support my work through the following platforms:
>
> - [GitHub Sponsors](https://github.com/sponsors/rdevz-ph)
> - [Buy Me a Coffee](https://buymeacoffee.com/rdevzph)
>
> [![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/romelbrosas)

## License

This project is licensed under the [MIT License](LICENSE).
