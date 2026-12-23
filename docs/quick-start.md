
# TermalRight VibeWare Quick Start

Music, artwork and PC readings on your USB display.

By Umberto Giacobbi

## 1. Get the app

Follow the [build and packaging guide](build.md). See the project releases for available downloads.
Windows uses the WinUI 3 studio. Choose the MSI or portable ZIP for your PC's
architecture, **x64** or **ARM64**. Extract the full portable ZIP before opening it.
Linux uses the GTK 4 studio in an **amd64** Debian package. Both studios use the
shared Microsoft .NET Runtime 10. The Linux package also requires system GTK 4.

## 2. Open it

On Windows, connect your compatible USB screen. Open **TermalRight VibeWare**
from Start, or open `ThermalrightVibeWare.exe` in the extracted ZIP. Approve the
Windows permission prompt for administrator access.

On Linux, open **TermalRight VibeWare** from the applications menu for local
previews and sensor readings. USB output, audio and media sessions are unavailable.

## 3. Pick something to show

Choose **Music**, **System** or **Codex**, then pick a theme and look at the preview.
For Music, start playback in a player that shares a Windows media session.
No music login is needed in this app. Codex needs its optional plugin setup.

## 4. Send it to the screen on Windows

Open **Display**, choose the connected panel and press **Show on display**.
Press **Stop** to stop output.
After disconnecting and reconnecting an active screen, press **Show on display** again.

![Real studio capture](screenshots/studio-music.png)

Real app capture supplied by the maintainer, showing an earlier Windows interface.

## Make it yours

- **Appearance:** change the font. Enable color filters to adjust hue, saturation,
  brightness and contrast. With filters off, the sliders do not affect the picture.
- **Refresh:** start with **1 s**. You can also choose 500, 250, 100, 50 or 25 ms.
  This sets the requested update interval; your PC and screen determine actual speed.
- **Quality:** choose **Poor**, **Low**, **Medium** or **High**. Start with **High**;
  lower quality makes smaller, rougher pictures.
- **Pages:** use the page arrows. Edit page timings in the theme files.
  Auto-cycle switches between enabled screens every 20 seconds; with only one
  enabled screen, it cycles that screen's themes.

## Keep it running, or stop it

Your current setup is saved. **Minimize to tray** keeps the app running by the clock.
Use **Close app** or the tray menu's **Exit** to quit.

With Windows startup enabled, the app restores your saved screen and theme in the
tray at sign-in. If that screen is not ready yet, it waits for it. **Stop** cancels
that wait for the current run. The [usage guide](../PORTABLE.md) explains how to
turn off future startup.

## A couple of useful things to know

Missing sensor readings stay unavailable. Open **Sensor Debug** to check actual
values. See [Windows sensor setup](sensors.md) or [Linux sensors](linux-sensors.md).

**Themes run Python code on your PC. For now, only download themes from the
[official repository](https://github.com/umbertotechnopreneur/thermalright).**

## Useful links

- [Downloads](https://github.com/umbertotechnopreneur/thermalright/releases)
- [Full usage guide](../PORTABLE.md)
- [Sensor setup](sensors.md)
- [Make a theme](theme-packs.md)

This is an independent, unofficial hobby project by Umberto Giacobbi, provided
as is without warranty. I do not work for Thermalright and am not affiliated
with or sponsored by Thermalright. All trademarks belong to their respective owners.

