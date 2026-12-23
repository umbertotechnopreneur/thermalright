# Thermalright VibeWare repository instructions

<!-- vibe-workspace:common:start -->
## Shared engineering rules

- Use English for source, documentation and Git history. Reply in the owner's preferred language. Keep changes focused and preserve unrelated work.
- Keep `main` and `dev` as the permanent branches. Use a temporary branch for changes to `dev` and squash it after review. Promote `dev` to `main` through a pull request that preserves ancestry. Remove temporary branches after verifying integration. Preserve work already on either permanent branch.
- Require a pull request for `main` where GitHub supports it. Use zero required reviewer approvals and retain the owner's administrator bypass. Protect `main` and `dev` from force pushes and deletion. Respect required checks and unresolved conversations. Obtain explicit owner authorization for Git delivery.
- Start or rerun remote CI/CD only when the owner explicitly requests that run. Use `workflow_dispatch` as the only entry event. Reusable workflows may run as part of an explicitly dispatched workflow. Pushes, pull requests, tags, releases, schedules, and ordinary project scripts must never launch CI/CD.
- Use the smallest requested build scope. Select the project, platform, architecture, and configuration where applicable. Use Debug for local development by default. All-target builds, release publication, and Store packaging require an explicit request.
- Run builds and tests only with explicit owner authorization, and report what was actually verified. Safe local policy and syntax inspection may verify configuration changes without building or running workflows.
- Keep artifact retention scoped to the relevant channel and target. Preserve the previous successful set until the replacement is complete. Keep package provenance and checksums where applicable. Published release assets require separate authorization to remove.
- Keep private business notes, credentials, machine paths, logs and generated output out of Git. Keep temporary output in the project's ignored artifacts directory and remove task-owned intermediates when done.
- Keep open work in `.github/tasks/todo.md`, reusable lessons in `lessons.md`, durable technical decisions in `memory.md`, and the latest completed activity in `done.md`. Keep records concise and link to their source instead of duplicating it.
<!-- vibe-workspace:common:end -->

## Physical-device validation

- Ask the owner before creating or running tests, smoke tests, or physical-device trials.

## Pre-beta development

- Do not add backward-compatibility layers, legacy aliases, migrations or silent fallbacks. Fail fast with a clear error for unsupported operations or invalid configuration. Missing hardware readings remain explicitly unavailable.
- Keep notes focused on current behavior and remaining limits. Do not add retrospective lists of completed tests or resolved errors. Broader validation and beta planning wait for the owner's request.

## Purpose

I am Umberto Giacobbi. Thermalright VibeWare is my MIT-licensed holiday hobby project for compatible USB displays, started because I was unhappy with the bundled TRCC software. VibeWare is my initiative, not the author or publisher. Keep the product small, transparent, and honest about its limits.

## Product boundaries

- Use .NET 10 and C# for the engine, native WinUI 3 and GTK 4 studios, and Python/Skia for offscreen themes. Keep versioned JSON-lines stdin/stdout contracts; no listening network port is needed.
- Ship portable ZIP folders. Windows x64/ARM64 hardware support is the current implementation; a portable UI build must never be described as working Linux/macOS USB/audio support without those backends and evidence.
- The owner requested one Windows studio instance, a notification-area icon and explicit Close/Cancel/Minimize choices. Reopening the app restores and centers that instance. `--start-minimized` starts in the tray. The per-user installer registers one Start entry with the product icon and one tray startup entry. The owner explicitly requested USB output at Windows sign-in: `--restore-last-session` starts the saved device and theme in the tray. The owner now requests automatic display output on every Windows launch, restoring the saved device and theme and waiting for that device when needed.
- On Linux, local compilations build Debug versions and may launch them without installation. CI/CD must prepare an installable Debian `.deb` package. This does not establish Linux USB or audio support. The Windows installer rule below applies only on Windows.
- Every local Windows compilation must build the current source in Debug, uninstall the previous installed version if present, then install the new version with the normal visible installer, unless the owner specifies otherwise. This is standing authorization for the uninstall and reinstall required by that compilation. Preserve settings and user data. This does not authorize tests or publication.
- On Windows, request administrator access before opening the studio and its children on every launch, including sign-in. Keep the saved-session and tray arguments across elevation. If approval is canceled or elevation fails, show a clear warning before continuing without administrator rights. Explain the request in setup; do not change UAC, install a driver or claim elevation proves sensor access.
- Keep the protocol core independent from the UI and CLI. The UI and CLI must not duplicate USB protocol code.
- The owner requested sanitized crash reporting to Sentry enabled by default; document its opt-out. Do not add other telemetry, network calls, startup registration, sensor polling, or a hardware-monitoring dependency without an explicit request.
- The owner requested local Windows media sessions, read-only per-session volume percentages and VU meters, CPU usage, and existing CPU/GPU sensor providers. Do not add volume setters, sliders, microphone capture, or recording. Keep sampling modest; do not install a sensor driver or monitoring suite. Missing temperatures must remain unavailable, not guessed from ACPI zones.
- Hide fan channels from theme snapshots until that exact sensor first reports positive RPM in the current engine session. Remember activity by sensor identifier across pages and themes. Once observed, a later measured zero stays visible as a stopped fan; missing values stay absent. Keep Sensor Debug's raw channels unfiltered.
- Group System details by CPU, GPU, motherboard and physical RAM. Omit individual core/thread rows. Show real voltage/current/power, named temperatures, hotspot and aggregate clocks when available. Make RAM model codes prominent, with an available serial directly below in smaller type. Keep manufacturer, part number, serial, physical slot/bank and SPD index distinct; never guess a slot assignment for identical modules.
- The owner excludes all storage devices from sensor collection and Sensor Debug. Disable the storage provider. Network diagnostics retain only verified physical Ethernet and Wi-Fi interfaces, excluding virtual/VPN/Bluetooth/filter adapters before update and enumeration limits. Do not alter Windows devices.
- On 19 October the owner approved official precompiled LibreHardwareMonitorLib 0.9.6 and required dependencies, then explicitly approved full read-only sensor diagnostics including RAM/SPD through the bundled NDD library and existing PawnIO. Enable all supported sensor groups for this diagnostic view. Do not bundle its GUI or driver installers, install a driver, use WinRing0 as a fallback, or change Defender. Read physical RAM totals through Windows. Show missing sensor access honestly; PawnIO registration does not prove access. Installation still requires separate approval.
- The owner subsequently requested the source-built LibreHardwareMonitor fork containing the NCT6792D correction. Build the pinned MPL-2.0 library under `third_party/LibreHardwareMonitor` with Thermalright VibeWare and include that exact source in the distribution. Keep chip source names unless an exact board display profile is owner-approved. The owner approved Mainboard/CPUTIN, Southbridge/AUXTIN0 and CPU/SMBUSMASTER0 labels for ASRock B550M-ITX/ac with NCT6792D instance 0; show only these temperature channels from this chip instance in theme snapshots and preserve all original channels in Sensor Debug. Apply no offsets or global temperature cutoff, and leave the upstream fork and PR unchanged. Installations required by the standing compilation rule above are authorized; other installations still need a separate owner request.
- The primary library contains ten Multimedia and ten OpenAI Codex themes. Discover manifests from pack folders; keep stable internal category IDs `multimedia` and `codex`. Installing a theme never installs or trusts a provider or Codex hook.
- Use generic OS media APIs, never a direct Spotify integration. Missing quality, shuffle, volume, chat title or activity remains unavailable. Keep hardware monitoring secondary.
- The owner requested a real playback spectrum and stereo VU. Use Windows output loopback only for Multimedia themes, bounded in-memory analysis, no microphone, audio files or audio network traffic. Label the full output mix separately from app-session volume. Do not synthesize missing bars or promise 50 ms audio latency from a 50 ms refresh setting.
- Cache wallpaper palettes, blurred backgrounds and artwork. Default refresh is one second; the owner also requested 500/250/100/50/25 ms. Keep one in-flight frame with no backlog. Optional theme cycling is twenty seconds. Reuse the same rendered JPEG for preview and USB; do not claim low CPU usage or the requested frame rate without measurements.
- In every current and future theme, across all packs, categories, layouts and light/dark appearances, circular and linear progress indicators share a scale from the theme's accent through amber to red at full scale. Use the shared `progress_color` helper for custom progress drawings too. This includes System meters, playback progress and audio levels. Keep decorative rings and status symbols tied to their original meaning.
- The viewer owns one `trv --stdio` child. Physical theme output requires Show on display (`start`), followed by explicit `present` requests; `state` remains USB-free. Windows startup with `--restore-last-session` is the owner's explicit exception: issue one start for the saved device and theme, waiting for that device if needed. Stop cancels this startup wait. A failed or disconnected active session does not reconnect itself. Support Poor/Low/Medium/High JPEG quality within the existing frame-size cap.
- Runtime color controls are saturation, hue, brightness and contrast. The studio starts with filters off. Keep the switch and slider values saved separately. Off hides the sliders and bypasses the final color pass, including theme overrides and fades. When enabled, filter once before JPEG encoding.
- The owner requested removal of compatibility-only code. Python/Skia is the only theme renderer; do not restore the retired C# scenes, unversioned-settings migration or implicit interpreter search.
- The owner requested rotating theme pages, real charts and online artist pages. Use public MusicBrainz/Wikipedia/Wikimedia data with attribution and bounded background requests. Keep unavailable or insufficiently sourced facts hidden; no direct Spotify integration.
- Keep System themes to six pages: overview, activity, cooling, hardware readings, temperatures and memory. Combine power/voltage/current/aggregate clocks; put RAM identities and separately labeled SPD limits on one memory page. Balance sparse detail groups and keep every reading reachable through the existing page clock.
- A USB probe or frame send touches a physical device. Make those commands explicit, show the selected device/profile, and never execute them during automated tests.
- The Thermalright protocol has been independently documented by community work. Study upstream implementation when useful, but do not copy GPL source code or assets into this MIT project. Document which code and protocol references were studied; do not claim source was unseen after inspecting it.
- Do not claim a profile or renderer works on physical hardware until it has actually been observed on that hardware.

## Writing and branding

- Keep original public copy in plain English, with the concrete problem and solution before architecture.
- Write as the solo maintainer using first-person singular when author voice is needed.
- Keep public notes very short. Use short sentences and common words a child could understand. No slogans or long branding explanations. Put commands and architecture in linked guides.
- Describe the origin honestly: I made it in a few days during my holiday, frustrated with the existing software, learning from others' public work. Credit those sources. Memory, performance and security checks remain on my list because I have not had time; do not claim them complete or blame their absence on AI.
- Make the current theme warning easy to see: themes run Python code on the user's computer; for now, download them only from the official repository. Do not imply that this replaces the unfinished security review.
- Use **TermalRight VibeWare** as the visible product name and **Umberto Giacobbi** as its author. Use `ThermalrightVibeWare` for code identifiers and `thermalright` for the GitHub repository. Do not add Edition or Sense to the name. VibeWare alone is the initiative.
- The owner requested a complete rename, without old-name aliases, settings migrations or backward compatibility. Historical evidence and supplied app captures retain their original names and data. The owner accepts GitHub's automatic redirect when renaming the existing repository.
- Keep the studio mostly flat. Use spacing and restrained dividers, one tinted color-controls panel, and opaque dropdowns. Keep controls clear in light and dark modes.
- Use progressive disclosure throughout the studio: keep primary actions and brief status summaries visible; reveal setup instructions, driver paths, diagnostics and advanced options on demand. Do not hide errors or reset settings when details close.
- Open a larger, centered studio within the monitor work area. Let the preview fit its viewport; only the theme list scrolls. Keep the preview flat, with a solid backing and no elevation, shadow or blur effect on its backing or changing image.
- Put the author and About below the product title. Keep the unchanged VibeWare logo after Dark at the top right, 30% larger than its original 36-unit size. Omit the header manifesto link, and keep Terms/Privacy visible below. Keep the product icon separate from the initiative logo.
- Keep the approved VibeWare floppy unchanged and a brief initiative link at the bottom of the README: `https://umbertogiacobbi.biz/vibeware/manifesto`. Omit the tagline and slogans from public project notes.
- Keep the hobby/as-is/no-warranty disclosure short. Do not promise support, compatibility, verified security or performance. Keep current decisions in `lesson.md` and current limits in `cave.md`; retain only the latest validation round, not a running history of work, CI or pull requests.
- Preserve the VibeWare markers `VBWR B` and `VBWR E` in first-party source and project files.
- The ThermalrightVibeWare name and visual identity are not granted by the MIT license; see `TRADEMARKS.md`.

## Delivery and validation

- Sign Windows development and distribution executables and installers with Umberto Giacobbi's official personal Certum certificate and a trusted timestamp. Keep the private key outside Git.

- After installation, use the normal installer result. Do not audit installed files, compare payload hashes, inspect registration or run installer checks unless the owner explicitly requests them.

- Assign delivery pull requests to `umbertotechnopreneur` and apply the relevant repository labels.
- Do not commit credentials, local device paths, captures, logs, `artifacts/`, `bin/`, or `obj/`.
- Use `artifacts/` for generated output. Preserve unrelated working-tree changes.
- After every requested build/delivery, clean generated `artifacts/`, `bin/`, `obj/`, `temp/`, `tmp/` and generated web resources inside this repository. Keep only the requested final MSI or Linux DEB under `artifacts/packages/`. Linux Debug launch copies may remain outside the repository, without installation. Do not leave staging folders, ZIPs, build tools, logs or caches behind. Keep installed files and user settings outside the repository intact.
- The Windows MSI must show installation progress and handle upgrade/removal cleanup. Use its normal visible UI when installing unless the owner explicitly requests silent mode. Close only verified Thermalright VibeWare processes before changing files. For an Open Hardware Monitor driver belonging to this user's Thermalright VibeWare installation, wait for it to stop, remove its service registration, verify that registration is gone, and remove/check the generated `.sys` file. Request administrator rights only when cleanup needs them. Preserve drivers owned by other software and report a busy driver or pending deletion as a failure, never as completed cleanup.
- The successful MSI completion page has independent, default-checked "Start after install" and "See the latest news" options. Finish launches the installed app and/or opens the Thermalright VibeWare GitHub Releases page with fixed UTM campaign tags according to those choices. Do not run these completion actions during silent setup, repair, removal, failure or cancellation.
- For C# changes, run restore and changed-file format verification before the mandatory Debug build and reinstall above. Do not run a separate Release compilation unless the owner explicitly asks for one. Do not perform physical-device writes merely to validate a build.
