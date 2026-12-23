# Studio state and provider boundaries

The WinUI 3 and GTK 4 windows share the C# Studio layer. `StudioSession` owns the display loop independently of desktop layout, visibility and dispatch. Hiding the Windows studio or switching away from Preview leaves active USB output running until Stop or an output failure.

```mermaid
flowchart TB
    accTitle: Native windows, shared Studio and isolated engine
    accDescr: Each window projects native controls. Shared Studio manages settings and schedules engine requests. The engine collects platform data, runs the renderer and controls Windows USB output.
    subgraph STUDIO["Studio desktop process"]
        WIN["Windows · WinUI 3<br/>Window, tray, elevation"]
        GTK["Linux · GTK 4 and GirCore<br/>Window, GIO activation, notifications"]
        subgraph SHARED["Shared C# Studio"]
            VM["StudioViewModel<br/>Catalog, selection and commands"]
            MODEL["StudioModel<br/>Atomic preferences, palettes and screen choices"]
            SESSION["StudioSession<br/>Frame scheduling and engine requests"]
            CLIENT["StdioPanelClient<br/>Child process transport"]
        end
    end
    subgraph ENGINE["trv child process"]
        HOST["Engine protocol host<br/>Route requests and own device session"]
        DATA["ThermalrightVibeWare.Data<br/>Collect portable dashboard values"]
        RENDER["Python and Skia<br/>Render the selected theme"]
    end
    BACKEND["Platform providers<br/>Windows devices, media and sensors<br/>Linux kernel sensors"]
    USB["Windows USB panel"]
    JSON["Versioned settings JSON<br/>Atomic write and backup"]

    WIN <-->|"Commands and projected controls"| VM
    GTK <-->|"Commands and projected controls"| VM
    VM <-->|"Validated preference edits and snapshots"| MODEL
    WIN <-->|"Output commands, preview demand and JPEG snapshots"| SESSION
    GTK <-->|"Preview demand and JPEG snapshots"| SESSION
    MODEL -->|"Detached frame snapshot"| SESSION
    MODEL <-->|"Read and save through StudioSettingsStore"| JSON
    SESSION <-->|"Serialized request and result"| CLIENT
    CLIENT <-->|"Versioned UTF-8 JSON Lines over stdio"| HOST
    HOST -->|"Collect enabled features"| DATA
    DATA <-->|"Requests and typed readings"| BACKEND
    HOST <-->|"Theme inputs and rendered frame"| RENDER
    HOST <-->|"Device profile and due JPEG writes"| USB

    classDef native fill:#e6effb,stroke:#315a92,color:#18334f
    classDef model fill:#dcf0e9,stroke:#20766a,color:#143e38
    classDef external fill:#fff0d8,stroke:#9b6218,color:#51330e
    classDef storage fill:#ece8f7,stroke:#69518f,color:#302347
    class WIN,GTK native
    class VM,MODEL,SESSION,CLIENT,HOST,DATA model
    class RENDER,BACKEND,USB external
    class JSON storage
```

## State and persistence

`StudioModel.Update` commits preferences, screen choices and palette overrides under one lock. Editors and readers receive detached copies. A failed edit commits nothing. Each frame takes one copy, including its palette and screen selections. Automatic rotation checks the observed revision before committing, so it cannot overwrite a newer user edit.

`StudioViewModel` owns catalog normalization, workspace selection and navigation. Its auxiliary snapshot holds the latest font, Codex and diagnostics results, pending operations and their errors. Each native window projects those values into controls and owns layout, focus and JPEG presentation.

`StudioSession` owns output scheduling and engine serialization. The saved startup request carries its own device, theme and profile. The running output records the device and profile confirmed by the engine. Host visibility and the selected workspace together determine local preview demand. USB output continues while the window or preview is hidden.

`StudioSettingsStore` reads at most 1 MiB and writes `schemaVersion: 1`. Unversioned settings are rejected and left untouched. A save flushes a temporary file, then atomically replaces the current file and preserves its previous contents as `.bak`. A corrupt file falls back to a valid backup. Recovery does not replace that good backup with corrupt data. Unsupported versions and unrecoverable files are left untouched, with a visible notice; saving remains disabled for that session. Runtime revisions and timestamps are not persisted.

The native studios read the current settings file and use the existing JSON Lines v1 engine protocol. The application accepts the current settings schema directly. There is no compatibility frontend, alias or settings migration.

`StudioPreferences.IsFirstRun` defaults to `true` and is stored as `isFirstRun` in the same versioned file. The first Windows launch shows the studio even when sign-in passes tray arguments. When the WinUI window is ready, `StudioModel.CompleteFirstRun` saves a detached state with the flag set to `false`, then publishes it. A failed save leaves the flag true and reports a notice. The Windows tray's Open and About commands and ordinary activation restore the existing window. The window remains visible when the tray is unavailable.

See [Code maintenance](code-maintenance.md) for the source file map and documentation conventions.

## Preview and panel output

```mermaid
sequenceDiagram
    accTitle: Studio preview and Windows panel output
    accDescr: The engine negotiates capabilities. A preview only renders locally, while a Windows output session renders once and shares the JPEG between USB transmission and the desktop preview.
    participant UI as Native studio
    participant Session as Scheduler
    participant Host as trv engine
    participant Theme as Python and Skia
    participant Panel as Windows panel

    Session->>Host: hello
    Host-->>Session: Version, platform and operations
    alt Local preview on Windows or Linux
        UI->>Session: Request preview
        Session->>Host: state with settings
        Host->>Theme: Render local preview
        Theme-->>Host: JPEG
        Host-->>Session: Preview result
        Session-->>UI: Display if visible
    else Windows panel output was requested
        Session->>Host: start with device and theme
        Host->>Panel: Open device and probe profile
        Host-->>Session: Confirm profile
        loop One request at a time while active
            Session->>Host: present with current settings
            Host->>Theme: Render theme once
            Theme-->>Host: JPEG
            opt Panel write is due
                Host->>Panel: Send the JPEG
            end
            Host-->>Session: Return same JPEG and result
            opt Preview is visible
                Session-->>UI: Display the JPEG
            end
        end
        Session->>Host: stop
        Host->>Panel: Close the device session
    end
```

Hiding the Studio changes preview demand. While the host is running, output
continues until Stop or an output failure. A failed start or disconnected
session requires a new start. [Engine protocol](engine-protocol.md)

## Platform boundary

`ThermalrightVibeWare.Data` targets plain `net10.0`. It holds data records, provider interfaces and the shared collection service. It references Contracts, with no Windows APIs or hardware libraries. `ISensorProvider` adds raw diagnostics and access metadata to `IMetricsProvider`. The host selects adapters through `PlatformDashboardProviders`; constructing them does not open or sample hardware. Disabled features do not read their providers. A failed playback provider cannot discard available media or sensor results.

`ThermalrightVibeWare.Backends.Windows` owns the existing Windows sensor, media,
volume and loopback implementations. Only the Windows engine target references it
and the pinned LibreHardwareMonitor fork. `WindowsDashboardProviders` keeps the
Windows composition and optional artist provider.

`ThermalrightVibeWare.Backends.Linux` reads Linux sensors through procfs and sysfs.
It has no monitoring-library dependency. Core and CLI have separate `net10.0` and
Windows targets. The GTK 4 studio starts the bundled `engine/trv` child. It negotiates
supported methods through `hello`, then loads manifests and Python/Skia previews.
Linux dashboards use the existing kernel sensor reader; media, audio and network
sources remain explicitly unavailable. USB requests fail before device access.
Windows raster conversion is excluded. See [Linux sensors](linux-sensors.md).

The Windows job-object guard and the Linux process-family watchdog remain part
of their native hosts. Linux sensor coverage depends on kernel drivers and
access permissions. See [current limits](../cave.md). Tests and runtime trials
require owner approval.

