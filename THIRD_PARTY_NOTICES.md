
# Third-party notices

The Windows studio uses the separately installed Windows App Runtime for WinUI 3. Microsoft supplies `Microsoft.WindowsAppSDK.WinUI` 2.6.4 under the [Microsoft Windows App SDK software license terms](https://www.nuget.org/packages/Microsoft.WindowsAppSDK.WinUI/2.6.4/License).

The Linux studio ships `GirCore.Gtk-4.0` 0.8.1 and its managed bindings under the [MIT license declared by GirCore](https://www.nuget.org/packages/GirCore.Gtk-4.0/0.8.1). The Linux distribution's native GTK 4 libraries are system dependencies, with their own [GTK license notices](https://github.com/GNOME/gtk/blob/main/COPYING).

The USB protocol facts for Thermalright `0416:5302` were researched from device behaviour, public protocol references, and comparison with `thermalright-trcc-linux`'s implementation. That project is GPL-3.0. ThermalrightVibeWare does not include copied upstream code or assets. Its Windows transport, renderer, and application services are independently authored. See `docs/protocol-notes.md` for the source references and evidence limits.

Linux NVIDIA telemetry calls the installed driver's NVML library through NVIDIA's public [NVML API](https://docs.nvidia.com/deploy/nvml-api/latest/index.html). The C# binding was written from the documented function signatures and structures. NVIDIA binaries are not bundled or installed by this project.

System.Drawing.Common is used under the MIT license. Windows GDI+ performs local still-image rendering and JPEG encoding.

Spectre.Console and NAudio.Wasapi (including NAudio.Core) are MIT-licensed dependencies. System.Management is part of the MIT-licensed .NET libraries. Their package license information remains available through NuGet.

Windows media-session metadata and artwork come from the current user's local player. No Spotify Web API or Spotify asset bundle is included.

CPU, GPU and motherboard measurements use a source build of [LibreHardwareMonitor fork commit e5fa436eae6cb9ad5e8693d9909cd81ddf473629](https://github.com/umbertotechnopreneur/LibreHardwareMonitor/tree/e5fa436eae6cb9ad5e8693d9909cd81ddf473629), based on upstream commit `e68a7ef7326fa875210e89e1402d93a45ffe4d3e`. The fork fixes NCT6792D temperature decoding and adds the ASRock B550M-ITX/ac source mapping in [upstream PR #2590](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/2590). The library remains MPL-2.0, with original notices preserved. Its source is under `third_party/LibreHardwareMonitor` in this repository and `sources/LibreHardwareMonitor` in the distribution; the license is also under `licenses/LibreHardwareMonitor-MPL-2.0.txt`.

The library project is adapted for .NET 10 and Thermalright VibeWare's build paths and packaging. Sensor code and embedded modules are unchanged from the pinned fork. Required runtime dependencies keep their own licenses and NuGet notices. The monitoring GUI and driver installers are excluded.

The unchanged embedded PawnIO modules come from [PawnIO.Modules 0.2.11](https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.11) under LGPL-2.1. Their original `COPYING` and source reference are retained in `sources/LibreHardwareMonitor/Resources/PawnIo`.

One Windows adapter collects the library's readings, including the enabled RAM/SPD group through `RAMSPDToolkit-NDD` and existing PawnIO. Windows supplies physical RAM totals, module identities, memory type and configured data rate independently of SPD. No swap data is exposed. CPU and motherboard access requires a separate PawnIO installation. Thermalright VibeWare checks existing registration and never installs PawnIO, changes antivirus exclusions or falls back to WinRing0. Construction and driver-status queries do not open hardware; selected System themes request sensor reads lazily.

Installer cleanup uses legacy driver names only to remove files and services owned by older installations; it does not load those drivers. CPU and motherboard access on Windows ARM64 is disabled. Sensor coverage and driver access depend on the hardware and require live verification. See [sensor setup](docs/sensors.md).

Windows requires a separately installed CPython 3.14.10 or later 3.14 patch (Python Software Foundation License 2.0). The package includes pinned PyPI wheels for skia-python 144.0.post2 (BSD-style), NumPy 2.4.3 (BSD-3-Clause), and pybind11 3.0.2 (BSD-3-Clause). Their wheel metadata and included license files remain under `engine/python/Lib/site-packages/*.dist-info/`. The packaging script verifies each wheel against its PyPI release SHA-256 before extraction.

