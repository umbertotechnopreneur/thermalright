# Use Thermalright VibeWare

See the [Quick Start](docs/quick-start.md) for the current studio.

## Windows

On Windows, install the shared Microsoft .NET Runtime 10, Windows App Runtime
matching Windows App SDK 2.6.4, and CPython 3.14.10 or a later 3.14 patch for the package's architecture,
x64 or ARM64, if missing. The package includes the pinned theme modules separately
from Python; no additional pip installation is needed. [Microsoft .NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) · [Windows App Runtime](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/downloads) · [Python.org](https://www.python.org/downloads/windows/)

1. Unzip the file. Keep its files together.
2. Open `ThermalrightVibeWare.exe`.
3. Choose **Music**, **Codex** or **System**.
4. Choose a theme. Look at the preview.
5. In **Display**, choose your connected panel. Press **Show on display**. Press **Stop** to stop.

The first launch opens the main window. Later Windows launches start by the clock, in the tray. Use the tray icon's **Open** command to bring the window back to the center. Opening the app while it is already running also restores that same window.

On Windows, a separate guard checks the app and its child processes every 500 ms. If their private committed memory goes above 1 GB (1,000,000,000 bytes), it shows an alert and forces them to stop after two seconds, or sooner if you dismiss it. The alert stays open until dismissed. The app refuses to open if the guard cannot start. [Current limits](cave.md).

**Close app** stops it. **Cancel** keeps it open. **Minimize to tray** keeps it running by the clock. Right-click its icon for Open, About, manifesto, website, GitHub and Exit.

## Install and start with Windows

Open the supplied MSI for your architecture. For installation from a portable ZIP, open PowerShell in the extracted folder and run

```powershell
.\Install-ThermalrightVibeWare.ps1
```

Find **TermalRight VibeWare** in Start. The portable-install script uses a stable launcher at `%LOCALAPPDATA%\Umberto Giacobbi.biz\Apps\ThermalrightVibeWare\ThermalrightVibeWare.cmd`.

Closing the app saves the current theme and settings. Each Windows launch restores the saved screen and theme, like **Show on display**. The first launch shows the studio. Later launches, including Windows sign-in, keep it in the tray.

If the saved screen appears late, startup waits and checks every ten seconds. It never chooses a different screen or theme. **Stop** cancels the wait or current output for this run. To stop future Windows startup too, disable startup below.

The device list refreshes every ten seconds without sending panel commands. A missing screen closes its session, including when the picture is still. Reconnect it and press **Show on display** again. **Stop** closes the session too. A preview error alone does not stop USB output.

To turn off startup, run `.\Install-ThermalrightVibeWare.ps1 -DisableStartup`.

To uninstall, first quit from the tray menu. Use Windows **Installed apps** or run `.\Uninstall-ThermalrightVibeWare.ps1`. App files move to a backup. Your settings, user themes and Codex plugin stay in place.

Windows startup keeps the `--start-minimized --restore-last-session` arguments. First-launch visibility takes priority over those flags. Once the studio has loaded and saved that completion, later Windows launches start in the tray. If settings cannot be saved, the main window opens again next time.

## Make it yours

Under **Display**, choose which screens may appear on the panel. Each keeps its own chosen theme. Auto-cycle switches between enabled screens every twenty seconds. With only one enabled screen, it cycles that screen's themes.

You can preview a disabled screen. Codex is off by default on a fresh setup and is skipped on the display when its process is closed. If no enabled screen is available, the active display receives a black frame.

**System** shows CPU, GPU, motherboard, fan and physical RAM readings. Its pages group power, voltage, temperature, clock and RAM details. RAM cards show the model code, an available serial below it, type and configured data rate. Missing readings stay absent; no swap data is shown.

The Windows x64 reader builds from the LibreHardwareMonitor fork with the NCT6792D correction. Its MPL-2.0 source is included under `sources/LibreHardwareMonitor`. Windows supplies physical RAM totals and module details. Install PawnIO separately for CPU and motherboard access. Windows ARM64 CPU and motherboard access remains disabled. **Diagnostics** shows the driver status and **Open driver folder**. Check **Sensor Debug** for actual readings. Technical channel names are kept when physical locations are unknown. See [sensor setup](docs/sensors.md).

On Windows, **Reopen as administrator** appears in Diagnostics and Sensor Debug when the studio is not elevated. It saves your choices and reopens in local preview. Current display output stops after Windows accepts the launch. Canceling keeps the current studio running. Themes also run with administrator rights in that session.

- **Font**: pick a style of letters. **Custom font** lets you type a name.
- **Saturation**: more or less color.
- **Hue**: change the colors.
- **Brightness**: lighter or darker.
- **Contrast**: stronger or softer light and dark.
- **Reset**: put the four color sliders back.
- **Spectrum**: show or hide the sound bars. VU meters stay visible.

Enable **color filters** on the Appearance tab to show the sliders.

Start with **1 s** updates and **High** quality. **Poor** makes rougher, smaller pictures. **25 ms** asks for very fast updates; your PC or screen may be slower.

For Codex, press **Prepare Codex plugin**. Then finish installation and review its hooks inside Codex. [Help](https://github.com/umbertotechnopreneur/thermalright/blob/main/plugins/thermalright-vibeware-codex/README.md). The bundled files are under `engine/plugins/thermalright-vibeware-codex`.

Windows media and audio features use the current local player. No music login is needed. The app does not change volume or record sound.

## Linux

Install the amd64 Debian package through your package manager. It requires the shared .NET Runtime 10, GTK 4.14 or newer and the Python version declared by the package. Open **TermalRight VibeWare** from the application menu for local theme previews and read-only sensor diagnostics. USB output, audio and media sessions are unavailable. [Linux packaging](docs/build.md#linux) · [Linux sensors](docs/linux-sensors.md).

**Themes run code. For now, only use themes from the [official repo](https://github.com/umbertotechnopreneur/thermalright).**

Hobby project. No warranty. [My to-do list](cave.md) · [Make a theme](docs/theme-packs.md) · [Build](docs/build.md).
