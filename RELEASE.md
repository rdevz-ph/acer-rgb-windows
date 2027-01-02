## What's Changed

- Added a **Method** dropdown in `AcerRgbController.exe` to switch between **InsydeDCHU (Recommended)** and **CLEVO_GET (WMI)**, with the chosen method saved in `acer-rgb-config.json`.
- Embedded `clevomof.dll` in `AcerRgbController.exe` with a one-time setup prompt when selecting **CLEVO_GET (WMI)**, fixing the `Invalid class` WMI error on systems where `CLEVO_GET` is not registered yet (requires a Windows restart).
- Added startup conflict checks in `AcerRgbController.exe`, `AcerLedRunner.exe`, and `ControlCenterPatcher.exe` to prevent both lighting apps from running at the same time.

## Included Files

This release includes two ways to run RGB keyboard animations on supported Acer Aspire 7 laptops. You only need to use one of them.

### 1. `AcerRgbController.exe` (Standalone App)

- Runs on its own without Acer Control Center.
- Supports both **InsydeDCHU (Recommended)** and **CLEVO_GET (WMI)** connection methods, with built-in one-time `clevomof.dll` setup for `CLEVO_GET`.
- Lets you pick animation modes, adjust animation speed, choose a custom color, and optionally control brightness.
- Minimizes to the system tray for quick mode switching.
- Requires Administrator permission to run.
- Includes an option to start automatically when Windows boots.

Choose this if you want a single standalone app and do not use Acer Control Center.

### 2. `ControlCenterPatcher.exe` (Acer Control Center Patcher)

- Unlocks the LED animation tabs and the LED Speed slider inside a separate copy of Acer Control Center in `%LocalAppData%\AcerControlCenterMod\CC40`.
- Does not modify the original Windows Store package, and you can click **Disable Patch** at any time to undo it.
- Automatically extracts and starts the built-in background LED runner (`AcerLedRunner.exe`) in that folder when you click **Enable Patch**, keeping animations active without requiring Administrator permission.
- If `ControlCenterPatcher.exe` reports that your Control Center version is not supported, install [Acer Care Center / Control Center 7.039 (2025/08/12)](https://global-download.acer.com/GDFiles/Application/Application/Application_Acer_7.039_W11x64_A.zip?acerid=638905897436960498&Step1=&Step2=&Step3=ASPIRE%20A715-59G&OS=ALL&LC=en&BC=ACER&SC=AAP_5) and update it through the Microsoft Store if prompted, or use `AcerRgbController.exe` instead.

Choose this if you prefer controlling keyboard lighting inside Acer Control Center without Administrator prompts.

> [!TIP]
> If you find this tool helpful, you can support my work through the following platforms:
>
> - [GitHub Sponsors](https://github.com/sponsors/rdevz-ph)
> - [Buy Me a Coffee](https://buymeacoffee.com/rdevzph)
>
> [![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/romelbrosas)
