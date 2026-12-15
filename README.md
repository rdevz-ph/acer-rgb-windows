# Acer RGB Controller for Windows

Built by **rdevz-ph** for **Acer Aspire 7**.

A lightweight Windows keyboard backlight controller for Clevo-based Acer laptops (such as the Acer Aspire A715-59G) that expose the `CLEVO_GET` WMI interface.

Because the keyboard firmware only supports static colors and basic hardware modes, this app renders smooth RGB animations in software and sends color updates to `root\WMI:CLEVO_GET` (`SetKBLED`).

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
