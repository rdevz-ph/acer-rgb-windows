## Included Files

This pre-release includes two ways to run RGB keyboard animations on supported Acer Aspire 7 laptops. You only need to use one of them.

### 1. `AcerRgbController.exe` (Standalone App)

- Runs on its own without Acer Control Center.
- Lets you pick animation modes, adjust animation speed, choose a custom color, and optionally control brightness.
- Minimizes to the system tray for quick mode switching.
- Requires Administrator permission to run.
- Includes an option to start automatically when Windows boots.

Choose this if you want a single standalone app and do not use Acer Control Center.

### 2. `ControlCenterPatcher.exe` (Acer Control Center Patcher)

- Unlocks the LED animation tabs and the LED Speed slider inside a separate copy of Acer Control Center in `%LocalAppData%\AcerControlCenterMod\CC40`.
- Does not modify the original Windows Store package, and you can click **Disable Patch** at any time to undo it.
- Automatically extracts and starts the built-in background LED runner (`AcerLedRunner.exe`) in that folder when you click **Enable Patch**, keeping animations active without requiring Administrator permission.

Choose this if you prefer controlling keyboard lighting inside Acer Control Center without Administrator prompts.

> [!TIP]
> If you find this tool helpful, you can support my work through the following platforms:
>
> - [GitHub Sponsors](https://github.com/sponsors/rdevz-ph)
> - [Buy Me a Coffee](https://buymeacoffee.com/rdevzph)
>
> [![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/romelbrosas)
