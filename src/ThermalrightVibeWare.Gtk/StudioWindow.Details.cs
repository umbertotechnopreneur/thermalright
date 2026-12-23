/* VBWR B
 * Thermalright VibeWare | https://umbertogiacobbi.biz/vibeware/manifesto
 * GTK 4 diagnostics, palette editing and product information.
 * Created with AI: OpenAI Codex; GTK 4 migration; 2026-12-02.
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 * VBWR E */

using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ThermalrightVibeWare.Contracts;
using ThermalrightVibeWare.Studio;

namespace ThermalrightVibeWare.GtkDesktop;

internal sealed partial class StudioWindow
{
    private readonly Gtk.Label _diagnosticStatus = Text("");
    private readonly Gtk.Label _sensorAccess = Text("");
    private readonly Gtk.Label _codexStatus = Text("");
    private readonly Gtk.Label _sensorSummary = Text("");
    private readonly Gtk.Box _sensorGroups = Column(8);
    private readonly Gtk.Button _openLog = Gtk.Button.NewWithLabel("Open log");
    private readonly Gtk.Button _prepareCodex = Gtk.Button.NewWithLabel("Prepare plugin");
    private readonly Gtk.Button _checkCodex = Gtk.Button.NewWithLabel("Refresh Codex status");
    private readonly Gtk.Button _sampleSensors = Gtk.Button.NewWithLabel("Refresh readings");
    private SensorDebugDto? _shownSensors;
    private Gtk.Window? _about;

    /// <summary>Builds diagnostics for the platform services advertised by the engine.</summary>
    private Gtk.Box BuildDiagnostics()
    {
        var pane = Column(12);
        pane.Append(Heading("Diagnostics"));
        var logActions = Row(8);
        _log.OnToggled += (_, _) =>
        {
            if (!_projecting) { _ = _model.ReadDiagnosticsAsync(_log.Active); }
        };
        _openLog.OnClicked += (_, _) => _ = _model.OpenDiagnosticsAsync();
        logActions.Append(_log);
        logActions.Append(_openLog);
        pane.Append(logActions);
        _diagnosticStatus.Selectable = true;
        pane.Append(_diagnosticStatus);
        pane.Append(Heading("Sensor access"));
        _sensorAccess.Selectable = true;
        pane.Append(_sensorAccess);
        pane.Append(Button("Refresh theme catalog", () => _ = _session.ReloadCatalogAsync()));
        pane.Append(Heading("Codex plugin"));
        var codexActions = Row(8);
        _prepareCodex.OnClicked += (_, _) => _ = _model.PrepareCodexAsync();
        _checkCodex.OnClicked += (_, _) => _ = _model.ReadCodexAsync(force: true);
        codexActions.Append(_prepareCodex);
        codexActions.Append(_checkCodex);
        pane.Append(codexActions);
        _codexStatus.Selectable = true;
        pane.Append(_codexStatus);
        pane.Append(_trayStatus);
        _trayStatus.Visible = false;
        return pane;
    }

    /// <summary>Creates the native list for read-only raw sensor diagnostics.</summary>
    private Gtk.Box BuildSensorDebug()
    {
        var pane = Column(10);
        var actions = Row(8);
        actions.Append(Heading("Sensor Debug"));
        _sampleSensors.OnClicked += (_, _) => _ = _model.ReadSensorDebugAsync();
        actions.Append(_sampleSensors);
        pane.Append(actions);
        _sensorSummary.Selectable = true;
        pane.Append(_sensorSummary);
        pane.Append(_sensorGroups);
        return pane;
    }

    /// <summary>Requests the minimum data needed by the currently visible workspace.</summary>
    private void RequestWorkspaceData()
    {
        var aux = _model.Auxiliary;
        if (_model.Workspace.SensorDebugOpen)
        {
            if (_session.Supports("sensors.debug") && aux.SensorDebug is { Busy: false, Value: null, Error: null })
            {
                _ = _model.ReadSensorDebugAsync();
            }
            return;
        }

        switch (_model.Workspace.ThemeSection)
        {
            case StudioSection.Appearance when _session.Supports("fonts") && aux.Fonts is { Busy: false, Value: null, Error: null }:
                _ = _model.ReadFontsAsync();
                break;
            case StudioSection.Diagnostics:
                if (_session.Supports("diagnostics.status") && aux.Diagnostics is { Busy: false, Value: null, Error: null })
                {
                    _ = _model.ReadDiagnosticsAsync();
                }
                if (_session.Supports("sensors.driver.status") && aux.SensorDriver is { Busy: false, Value: null, Error: null })
                {
                    _ = _model.ReadSensorDriverAsync();
                }
                if (_session.Supports("codex.status")) { _ = _model.ReadCodexAsync(); }
                break;
        }
    }

    /// <summary>Shows negotiated diagnostics capabilities and read-only provider status.</summary>
    private void UpdateDiagnostics(StudioSnapshot snapshot, StudioAuxiliaryState auxiliary)
    {
        _log.Sensitive = _session.Supports("diagnostics.set") && !auxiliary.Diagnostics.Busy;
        _log.Active = auxiliary.Diagnostics.Value?.Enabled == true;
        _openLog.Sensitive = _session.Supports("diagnostics.open") && !auxiliary.OpenDiagnostics.Busy;
        _diagnosticStatus.SetText(auxiliary.Diagnostics.Value?.LogPath ?? auxiliary.Diagnostics.Error ?? "");

        var access = auxiliary.SensorDriver.Value ?? snapshot.Frame?.System.Driver;
        var accessText = access is null
            ? "Linux sensor readings are available through the kernel and installed GPU drivers."
            : string.Join("\n", new[] { access.Notice }.OfType<string>()
                .Concat(access.Sources?.Select(source => $"{source.Name} · {source.Status}\n{source.Detail}") ?? [])
                .Concat(access.Guidance ?? []));
        _sensorAccess.SetText(auxiliary.SensorDriver.Error ?? accessText);
        _prepareCodex.Sensitive = _session.Supports("codex.prepare") && !auxiliary.CodexPreparation.Busy && !auxiliary.Codex.Busy;
        _checkCodex.Sensitive = _session.Supports("codex.status") && !auxiliary.CodexPreparation.Busy && !auxiliary.Codex.Busy;
        var codex = auxiliary.Codex.Value;
        _codexStatus.SetText(auxiliary.CodexPreparation.Error ?? auxiliary.Codex.Error ??
            (codex is null
                ? "The local engine has not reported plugin status."
                : string.Join("\n", new[] { codex.Status, codex.LastEvent, codex.Instructions }.OfType<string>())));
    }

    /// <summary>Displays each sampled device and reading with current, minimum and maximum values.</summary>
    private void UpdateSensorDebug(StudioOperation<SensorDebugDto> operation)
    {
        if (!_model.Workspace.SensorDebugOpen) { return; }
        _sampleSensors.Sensitive = _session.Supports("sensors.debug") && !operation.Busy;
        var sample = operation.Value;
        _sensorSummary.SetText(operation.Error ?? (operation.Busy ? "Reading sensors…" : sample is null
            ? "Waiting for sensor data."
            : string.Join("\n", new[] { $"{sample.LibraryVersion} · {sample.SampledAtUtc.ToLocalTime():g}" }.Concat(sample.Notices))));
        if (ReferenceEquals(sample, _shownSensors)) { return; }
        _shownSensors = sample;
        while (_sensorGroups.GetFirstChild() is { } child) { _sensorGroups.Remove(child); }
        if (sample is null) { return; }

        var expanded = _model.Auxiliary.ExpandedSensorGroups;
        foreach (var device in sample.Devices)
        {
            var group = Gtk.Expander.New($"{device.Name} · {device.Type}");
            group.Expanded = expanded.Contains(device.Id);
            group.TooltipText = device.Id;
            Gtk.Expander.ExpandedPropertyDefinition.Notify(group, (_, _) => _model.SetSensorGroupExpanded(device.Id, group.Expanded));
            var details = Column(6);
            if (device.Notice is { } notice) { details.Append(Text(notice)); }
            var grid = Gtk.Grid.New();
            grid.ColumnSpacing = 16;
            grid.RowSpacing = 5;
            var headers = new[] { "Sensor", "Current", "Minimum", "Maximum" };
            for (var column = 0; column < headers.Length; column++) { grid.Attach(Heading(headers[column]), column, 0, 1, 1); }
            var row = 1;
            foreach (var sensor in device.Sensors)
            {
                var name = Text(sensor.Name);
                name.TooltipText = string.Join("\n", new[] { sensor.Id, sensor.Notice }.OfType<string>()
                    .Concat(sensor.Parameters?.Select(parameter => $"{parameter.Name}: {parameter.Description}") ?? []));
                grid.Attach(name, 0, row, 1, 1);
                grid.Attach(Text(Reading(sensor.Value, sensor.Unit)), 1, row, 1, 1);
                grid.Attach(Text(Reading(sensor.Minimum, sensor.Unit)), 2, row, 1, 1);
                grid.Attach(Text(Reading(sensor.Maximum, sensor.Unit)), 3, row, 1, 1);
                row++;
            }
            details.Append(grid);
            group.Child = details;
            _sensorGroups.Append(group);
        }
    }

    private static string Reading(double? value, string unit) => value is null ? "—" : $"{value:0.##} {unit}".TrimEnd();

    /// <summary>Edits the light or dark palette for the selected theme without saving partial input.</summary>
    private void ShowPalette()
    {
        var state = _model.Read();
        var selection = state.Preferences;
        if (string.IsNullOrEmpty(selection.SelectedTheme)) { return; }
        var key = selection.SelectedTheme + (selection.Light ? "@light" : "@dark");
        var palette = state.Palettes.GetValueOrDefault(key) ?? new ThemePalette();
        var dialog = DetailWindow("Theme colors");
        var pane = (Gtk.Box)dialog.Child!;
        pane.Append(Text("Enter #RRGGBB or leave a field blank to use the theme color."));
        var entries = new List<Gtk.Entry>();
        foreach (var (name, value) in new[]
        {
            ("Primary text", palette.TextPrimary), ("Secondary text", palette.TextSecondary), ("Accent", palette.Accent),
            ("Warning", palette.Warning), ("Info", palette.Info)
        })
        {
            var input = Gtk.Entry.New();
            input.MaxLength = 7;
            input.SetText(value ?? "");
            AddSetting(pane, name, input);
            entries.Add(input);
        }
        var error = Text("");
        error.AddCssClass("error");
        pane.Append(error);
        var actions = Row(8);
        actions.Append(Button("Apply", () =>
        {
            var colors = entries.Select(entry => entry.GetText().Trim()).Select(value => value.Length == 0 ? null : value).ToArray();
            var update = new ThemePalette(colors[0], colors[1], colors[2], colors[3], colors[4]);
            try { update.Validate(); }
            catch (ArgumentException problem)
            {
                error.SetText(problem.Message);
                return;
            }
            Change(() => _model.SetPalette(key, colors.All(color => color is null) ? null : update));
            dialog.Close();
        }));
        actions.Append(Button("Use theme defaults", () =>
        {
            Change(() => _model.SetPalette(key, null));
            dialog.Close();
        }));
        actions.Append(Button("Cancel", dialog.Close));
        pane.Append(actions);
        dialog.Present();
    }

    /// <summary>Shows the native About window with first-party attribution and project links.</summary>
    public void ShowAbout()
    {
        if (_about is { } existing)
        {
            existing.Present();
            return;
        }
        var dialog = DetailWindow($"About {ProductName}");
        _about = dialog;
        dialog.OnCloseRequest += (_, _) =>
        {
            _about = null;
            return false;
        };
        var body = (Gtk.Box)dialog.Child!;
        dialog.SetDefaultSize(480, 560);
        var pane = Column(8);
        var scroller = Scroll(pane);
        scroller.Vexpand = true;
        body.Append(scroller);
        var identity = Row(12);
        var icon = Gtk.Picture.NewForFilename(Path.Combine(AppContext.BaseDirectory, "Assets", "thermalright-vibeware.png"));
        icon.CanShrink = true;
        icon.ContentFit = Gtk.ContentFit.Contain;
        icon.SetSizeRequest(56, 56);
        identity.Append(icon);
        var details = Column(4);
        details.Hexpand = true;
        details.Append(Heading(ProductName));
        var version = typeof(StudioWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? typeof(StudioWindow).Assembly.GetName().Version?.ToString(3)
            ?? "unknown";
        var versionLabel = Text($"Version {version}");
        versionLabel.Selectable = true;
        details.Append(versionLabel);
        details.Append(Text("Umberto Giacobbi"));
        identity.Append(details);
        pane.Append(identity);
        var copyStatus = Text("");
        copyStatus.Visible = false;
        var copy = Button("Copy version", () =>
        {
            try
            {
                // The GTK text setter is not exposed by every introspection binding.
                var clipboard = GetWidgetClipboard(versionLabel.Handle.DangerousGetHandle());
                if (clipboard == 0) { throw new InvalidOperationException("No clipboard available."); }
                SetClipboardText(clipboard, version);
                GC.KeepAlive(versionLabel);
                copyStatus.SetText("Version copied.");
            }
            catch (Exception)
            {
                copyStatus.SetText("Clipboard unavailable. Select the version above to copy it.");
            }
            copyStatus.Visible = true;
        });
        copy.Sensitive = version != "unknown";
        pane.Append(copy);
        pane.Append(copyStatus);
        pane.Append(Text("I built TermalRight VibeWare to preview my themes and inspect Linux sensor readings."));
        pane.Append(Text("I guide the AI-assisted development of this independent hobby project. I provide it as is, without warranty."));
        var project = Row(8);
        project.Append(Gtk.LinkButton.NewWithLabel(Repository, "Project source"));
        project.Append(Gtk.LinkButton.NewWithLabel("https://github.com/umbertotechnopreneur/thermalright/blob/main/LICENSE", "MIT license"));
        pane.Append(project);

        var initiative = Row(12);
        var badge = Gtk.Picture.NewForFilename(Path.Combine(AppContext.BaseDirectory, "Assets", "vibeware-logo.png"));
        badge.CanShrink = true;
        badge.ContentFit = Gtk.ContentFit.Contain;
        badge.SetSizeRequest(64, 64);
        initiative.Append(badge);
        var links = Column(2);
        links.Append(Gtk.LinkButton.NewWithLabel($"{Website}/vibeware/manifesto", "VibeWare manifesto"));
        links.Append(Gtk.LinkButton.NewWithLabel(Website, "umbertogiacobbi.biz"));
        initiative.Append(links);
        pane.Append(initiative);
        var legal = Row(8);
        legal.Append(Gtk.LinkButton.NewWithLabel($"{Website}/terms/", "Terms"));
        legal.Append(Gtk.LinkButton.NewWithLabel($"{Website}/privacy/", "Privacy"));
        pane.Append(legal);
        var close = Button("Close", dialog.Close);
        body.Append(close);
        dialog.Present();
        close.GrabFocus();
    }

    /// <summary>Gets the display clipboard owned by GTK for this label.</summary>
    [DllImport("libgtk-4.so.1", CallingConvention = CallingConvention.Cdecl, EntryPoint = "gtk_widget_get_clipboard")]
    private static extern nint GetWidgetClipboard(nint widget);

    /// <summary>Publishes the plain version number without markup or attribution.</summary>
    [DllImport("libgtk-4.so.1", CallingConvention = CallingConvention.Cdecl, EntryPoint = "gdk_clipboard_set_text")]
    private static extern void SetClipboardText(nint clipboard, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);

    /// <summary>Creates a transient modal with layout shared by the About and palette views.</summary>
    private Gtk.Window DetailWindow(string title)
    {
        var dialog = Gtk.Window.New();
        dialog.TransientFor = Window;
        dialog.DestroyWithParent = true;
        dialog.Modal = true;
        dialog.Title = title;
        dialog.SetDefaultSize(480, -1);
        var body = Column(10);
        body.MarginTop = body.MarginBottom = body.MarginStart = body.MarginEnd = 20;
        dialog.Child = body;
        return dialog;
    }
}
