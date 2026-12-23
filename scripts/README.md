
# Repository console

Run `pwsh -NoProfile -File ./scripts/vibeware.ps1` for the menu.

| Command | Action |
| --- | --- |
| `preflight-check` | Inspect prerequisites without changes. |
| `preflight` | Install missing prerequisites with apt or winget. |
| `up` | Build Debug and start; Windows uses the visible MSI completion choices. |
| `build` | Build Linux Debug without installation, or reinstall Windows Debug. |
| `launch` | Open the existing local studio. |
| `package` | Prepare a Linux DEB or Windows portable ZIP for CI. |
| `clean` | Remove generated repository output. |
| `help` | Show usage. |

On Windows, open PowerShell 7 as administrator and use
`./scripts/vibeware.ps1 build -Architecture x64 -PrepareImports`.
The flag explicitly prepares and scans new staged imports before compilation.
The result is held in memory for that command.

For repeated Windows builds, start the menu with `./scripts/vibeware.ps1 -PrepareImports`
and keep it open between builds. The menu reuses the staged dependencies within
that session and removes generated material when you exit.

The single console follows Armata's menu wording and command structure.
Internal modules and build/install helpers let MSBuild and portable packages
call specific operations.

On Linux, `./scripts/vibeware preflight` also installs PowerShell if missing.
On Windows, `powershell -File ./scripts/vibeware.ps1 preflight` can prepare PowerShell 7.
PowerShell 7 runs the console. Ubuntu preparation uses its configured
apt repositories and may ask for sudo. Windows preparation can install App Installer (winget);
prerequisite installers may ask for elevation or a restart. Missing tools stop the
operation before uninstalling the app. New dependency imports still follow the
repository scan policy; preflight does not bypass it.

Linux local builds use Debug and run without installation. The CI packaging job targets
Ubuntu 24.04 amd64. The GTK 4 studio supports local theme previews and
kernel sensor diagnostics. USB, audio and media features remain unavailable. The DEB installs no driver or
startup entry. Tests and physical-device trials still need owner approval.

Both local and CI packaging use `./scripts/vibeware package`. It publishes the
GTK 4 studio and engine, then calls `build/Bundle-LinuxPython.ps1` and
`build/Build-Deb.ps1`. The final DEB stays under `artifacts/packages/`.
DEB staging uses the system temporary directory and is removed afterwards.
That directory must support Unix permissions; use `TMPDIR` to choose it when
building from NTFS. No package is installed by this command.

GirCore supplies the GTK bindings. The Debian payload uses the system GTK 4
libraries and shared .NET Runtime 10. Window placement is managed by the desktop
compositor.

The Linux studio registers a StatusNotifierItem with Open, About and Exit actions
when the desktop supports it. It sends a startup notification after the UI loads.
Notification visibility depends on desktop preferences. The application shortcut
reopens the existing window.

Linux `launch` uses a transient user service so the studio outlives its build
console. It requires an active systemd user manager. It installs no service file
or sign-in entry. The console prints the unit name for local journal diagnostics.


## Manual CI

Run **CI** from GitHub Actions and select `windows-x64`, `windows-arm64`, or `linux-x64`.
Choose `all` to request every supported target. Select `run_tests` only when the
owner has authorized the offline checks. This workflow packages the chosen
targets without installing the software or sending data to a device.

Actions retains the new package for each selected target after successful
packaging. Unselected targets keep their latest packages until expiry.
