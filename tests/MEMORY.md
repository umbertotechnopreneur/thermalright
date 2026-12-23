
# Local studio and memory checks

Get the owner's explicit approval before running any of these checks. The shared
Studio and Linux backend checks use synthetic data and run without a GUI, live
sensors or USB writes.

- `tests/ThermalrightVibeWare.StudioChecks` checks the shared session with a fake client. It covers output and rotation, deferred startup cancellation, failed-session recovery, settings and palette round trips, and shutdown while a request is held.
- `tests/ThermalrightVibeWare.LinuxChecks` covers Linux sensor and NVML behavior using offline fixtures.
- `python -B tests/check_palette.py` checks semantic names, inheritance, light/dark precedence, numeric-series behavior and invalid values.
- Use the bundled Windows Python for `tests/check_worker_memory.py`. The worker renders 400 synthetic frames with themes, different sizes, font choices, image quality, filters, artwork cache eviction and error recovery. The check samples private bytes and stops the worker at 800 MB.
- Use the bundled Python with `THERMALRIGHT_VIBEWARE_OFFLINE_RENDER_CHECKS=1` for `tests/check_hardware_themes.py`. It covers missing fields, measured zeroes, GPU identity, physical RAM, history and layouts using synthetic readings.

The retired browser/native bridge fixtures have no entry point in the native
studios. Window activation, tray restoration, image fit and elevation need
separately approved native checks. The Windows job-object guard and Linux
process-family watchdog remain part of the application. Offline checks do not
measure long desktop sessions or exercise real USB output.

