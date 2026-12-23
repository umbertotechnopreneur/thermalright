/* VBWR B
  Project: Thermalright VibeWare
  Repository: https://github.com/umbertotechnopreneur/thermalright
  Creator: Umberto Giacobbi | https://umbertogiacobbi.biz

  File: MainWindow.Details.cs
  Purpose: Connects the Windows workspace to diagnostic, sensor and appearance details.

  VibeWare: Human intent, AI execution, and plenty of tokens
  Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto

  Created with AI: OpenAI Codex; native WinUI 3 presentation; 2026-12-02.
  Human guidance: Umberto Giacobbi; migrate the Windows studio to WinUI 3 and retain the existing engine and settings.

  Copyright (c) 2026 Umberto Giacobbi
  SPDX-License-Identifier: MIT
  VBWR E */

using System.Globalization;
using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Tools.Widgets;
using Windows.ApplicationModel.DataTransfer;
using ThermalrightVibeWare.Contracts;
using ThermalrightVibeWare.Studio;

namespace ThermalrightVibeWare.WinUI;

/// <summary>Renders native dialogs, diagnostic integrations and read-only sensor results.</summary>
public sealed partial class MainWindow
{
    private bool _dialogOpen;
    private bool _restarting;
    private bool _diagnosticsRequested;
    private bool _sensorDriverRequested;
    private bool _fontsRequested;
    private long _nextCodexRefresh;
    private SensorDebugDto? _renderedSensors;

    /// <summary>Projects all auxiliary state and starts supported reads only in the relevant workspace.</summary>
    private void ApplyAuxiliary(StudioSnapshot snapshot, StudioWorkspace workspace, StudioAuxiliaryState auxiliary)
    {
        var canRestart = RestartAsAdministrator is not null;
        DriverAdministratorButton.Visibility = SensorAdministratorButton.Visibility = VisibleWhen(canRestart);
        DriverAdministratorButton.IsEnabled = SensorAdministratorButton.IsEnabled = canRestart && !_restarting;

        if (workspace.SensorDebugOpen)
        {
            ApplySensorDebug(auxiliary);
            return;
        }
        if (workspace.ThemeSection != StudioSection.Diagnostics) { return; }

        var frame = snapshot.Frame;
        var sessionDetails = new List<string> { snapshot.Status };
        if (snapshot.Hello is { } hello)
        {
            sessionDetails.Add($"Engine {hello.Platform} · protocol {hello.Protocol}");
        }
        if (snapshot.ActiveOutput is { } output)
        {
            sessionDetails.Add($"Display {output.DeviceId} · {output.ProfileId}");
        }
        if (frame?.FrameMilliseconds is { } milliseconds)
        {
            sessionDetails.Add($"Latest frame {milliseconds:0.0} ms · frames sent {frame.SubmittedFrames:N0}");
        }
        sessionDetails.AddRange(new[] { snapshot.PersistenceError, _session.Model.PersistenceNotice }.OfType<string>());
        sessionDetails.AddRange(snapshot.Catalog?.Notices ?? []);
        sessionDetails.AddRange(frame?.Notices ?? []);
        sessionDetails.AddRange(auxiliary.Notices);
        SetText(SessionInfo, string.Join(Environment.NewLine, sessionDetails.Distinct(StringComparer.Ordinal)));

        var diagnostics = auxiliary.Diagnostics;
        DiagnosticsBox.IsChecked = diagnostics.Value?.Enabled == true;
        DiagnosticsBox.IsEnabled = !diagnostics.Busy && _session.Supports("diagnostics.set");
        OpenLogButton.IsEnabled = diagnostics.Value?.Enabled == true && !diagnostics.Busy &&
            !auxiliary.OpenDiagnostics.Busy && _session.Supports("diagnostics.open");
        SetText(DiagnosticsInfo, diagnostics.Error ?? auxiliary.OpenDiagnostics.Error ??
            diagnostics.Value?.LogPath ?? (diagnostics.Busy ? "Reading diagnostic settings…" : "Diagnostic settings are unavailable."));

        ApplyDriver(auxiliary, frame?.System.Driver);
        ApplyCodex(auxiliary);
    }

    /// <summary>Performs lazy status reads after the engine has advertised each required operation.</summary>
    private void RefreshVisibleOperations(StudioWorkspace workspace)
    {
        if (!workspace.SensorDebugOpen && workspace.ThemeSection == StudioSection.Appearance &&
            !_fontsRequested && _session.Supports("fonts"))
        {
            _fontsRequested = true;
            _ = _viewModel.ReadFontsAsync();
        }
        if (workspace.SensorDebugOpen || workspace.ThemeSection != StudioSection.Diagnostics) { return; }
        if (!_diagnosticsRequested && _session.Supports("diagnostics.status"))
        {
            _diagnosticsRequested = true;
            _ = _viewModel.ReadDiagnosticsAsync();
        }
        if (!_sensorDriverRequested && _session.Supports("sensors.driver.status"))
        {
            _sensorDriverRequested = true;
            _ = _viewModel.ReadSensorDriverAsync();
        }
        var now = Environment.TickCount64;
        if (now >= _nextCodexRefresh && _session.Supports("codex.status"))
        {
            _nextCodexRefresh = now + 5000;
            _ = _viewModel.ReadCodexAsync();
        }
    }

    /// <summary>Shows the latest driver status, path and the available reading sources.</summary>
    private void ApplyDriver(StudioAuxiliaryState auxiliary, SensorDriverDto? frameDriver)
    {
        var operation = auxiliary.SensorDriver;
        var folder = auxiliary.OpenSensorDriverFolder;
        var driver = operation.Value ?? frameDriver;
        RefreshDriverButton.IsEnabled = _session.Supports("sensors.driver.status") && !operation.Busy;
        OpenDriverButton.IsEnabled = _session.Supports("sensors.driver.open") &&
            !operation.Busy && !folder.Busy && driver?.Path is { Length: > 0 };

        var summary = new[]
        {
            operation.Error, folder.Error,
            driver?.Notice ?? (operation.Busy ? "Checking the sensor driver…" :
                driver?.Available == true ? "PawnIO is available." : "PawnIO is unavailable. Some hardware readings may be missing."),
            driver?.Path is { } path && driver.FileExists == false ? $"{path} (file missing)" : driver?.Path
        }.OfType<string>();
        var sources = driver?.Sources?.Select(source => $"{source.Name} · {source.Status}: {source.Detail}") ?? [];
        SetText(DriverInfo, string.Join(Environment.NewLine, summary.Concat(sources)));
    }

    /// <summary>Displays the local Codex activity status and its preparation actions.</summary>
    private void ApplyCodex(StudioAuxiliaryState auxiliary)
    {
        CodexSection.Visibility = VisibleWhen(_session.Supports("codex.status"));
        var status = auxiliary.Codex;
        var preparation = auxiliary.CodexPreparation;
        var busy = status.Busy || preparation.Busy;
        RefreshCodexButton.IsEnabled = !busy && _session.Supports("codex.status");
        PrepareCodexButton.IsEnabled = !busy && _session.Supports("codex.prepare");
        PrepareCodexButton.Content = status.Value is { Prepared: true, Listed: true }
            ? "Prepare plugin again" : "Prepare Codex plugin";
        var result = status.Value;
        var details = new[]
        {
            preparation.Busy ? "Preparing the local plugin…" : preparation.Error ?? status.Error ?? result?.Status ?? "Checking the local plugin…",
            result?.LastEvent is { } latest ? $"Last event: {latest} · {result.LastEventUtc}" : null,
            result?.Instructions
        }.OfType<string>();
        SetText(CodexInfo, string.Join(Environment.NewLine, details));
    }

    /// <summary>Labels sensor snapshots and retains identifiable previous samples if a refresh fails.</summary>
    private void ApplySensorDebug(StudioAuxiliaryState auxiliary)
    {
        var operation = auxiliary.SensorDebug;
        var sample = operation.Value;
        var supported = _session.Supports("sensors.debug");
        RefreshSensorsButton.IsEnabled = supported && !operation.Busy;

        var summary = !supported ? "Sensor diagnostics are unavailable." :
            operation.Busy ? "Reading hardware sensors…" :
            operation.Error is { } error ? (sample is null ? "Refresh failed: " : "Refresh failed. Previous readings are stale: ") + error :
            sample is null ? "Select Refresh sensors to read the current hardware values." :
            $"Sampled {sample.SampledAtUtc.LocalDateTime:g} · library {sample.LibraryVersion} · {(sample.Administrator ? "administrator" : "standard account")}";
        SetText(SensorSummary, string.Join(Environment.NewLine, new[] { summary }.Concat(sample?.Notices ?? [])));

        if (sample is null || ReferenceEquals(_renderedSensors, sample)) { return; }
        _renderedSensors = sample;
        RenderSensors(sample, auxiliary.ExpandedSensorGroups);
    }

    /// <summary>Builds a read-only list of hardware groups and their current, minimum and maximum values.</summary>
    private void RenderSensors(SensorDebugDto sample, IReadOnlySet<string> expanded)
    {
        SensorResults.Children.Clear();
        var devices = sample.Devices.GroupBy(device => device.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var groups = new Dictionary<string, (Expander Control, StackPanel Content)>(StringComparer.Ordinal);
        foreach (var device in devices.Values)
        {
            var content = new StackPanel { Spacing = 6 };
            if (device.Notice is { } notice) { content.Children.Add(Paragraph(notice)); }
            foreach (var sensorType in device.Sensors.GroupBy(sensor => sensor.Type))
            {
                var readings = new StackPanel { Spacing = 5 };
                readings.Children.Add(CreateSensorRow("Sensor", "Current", "Minimum", "Maximum"));
                foreach (var sensor in sensorType)
                {
                    var row = CreateSensorRow(sensor.Name, FormatReading(sensor.Value, sensor.Unit),
                        FormatReading(sensor.Minimum, sensor.Unit), FormatReading(sensor.Maximum, sensor.Unit));
                    ToolTipService.SetToolTip(row, sensor.Notice is { } explanation ? $"{sensor.Id} · {explanation}" : sensor.Id);
                    readings.Children.Add(row);
                    if (sensor.Notice is { } unavailable) { readings.Children.Add(Paragraph(unavailable)); }
                    foreach (var parameter in sensor.Parameters ?? [])
                    {
                        var detail = Paragraph($"{parameter.Name}: {FormatReading(parameter.Value, "")} · default {FormatReading(parameter.DefaultValue, "")}");
                        ToolTipService.SetToolTip(detail, $"{parameter.Id} · {parameter.Description}");
                        readings.Children.Add(detail);
                    }
                }
                content.Children.Add(CreateSensorGroup($"group:{device.Id}::{sensorType.Key}",
                    $"{sensorType.Key} ({sensorType.Count()})", readings, expanded));
            }

            var group = CreateSensorGroup("device:" + device.Id, $"{device.Name} · {device.Type}", content, expanded);
            ToolTipService.SetToolTip(group, device.Id);
            groups.Add(device.Id, (group, content));
        }

        foreach (var device in devices.Values)
        {
            var target = SensorResults;
            if (device.ParentId is { } parentId && groups.TryGetValue(parentId, out var parent) &&
                IsAcyclicParent(device.Id, parentId, devices))
            {
                target = parent.Content;
            }
            target.Children.Add(groups[device.Id].Control);
        }
    }

    /// <summary>Checks parent chains before attaching nested groups to the native visual tree.</summary>
    private static bool IsAcyclicParent(string deviceId, string parentId, IReadOnlyDictionary<string, HardwareDeviceDto> devices)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { deviceId };
        string? current = parentId;
        while (current is not null)
        {
            if (!seen.Add(current)) { return false; }
            current = devices.TryGetValue(current, out var match) ? match.ParentId : null;
        }
        return true;
    }

    /// <summary>Retains expanded hardware and sensor types between samples.</summary>
    private Expander CreateSensorGroup(string id, string title, StackPanel content, IReadOnlySet<string> expanded)
    {
        var group = new Expander
        {
            Header = title,
            Content = content,
            IsExpanded = expanded.Contains(id),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        group.Expanding += (_, _) => _viewModel.SetSensorGroupExpanded(id, true);
        group.Collapsed += (_, _) => _viewModel.SetSensorGroupExpanded(id, false);
        return group;
    }

    /// <summary>Arranges one sensor and its values in reading order.</summary>
    private static Grid CreateSensorRow(string name, string current, string minimum, string maximum)
    {
        var row = new Grid { ColumnSpacing = 12 };
        var cells = new[] { name, current, minimum, maximum };
        for (var index = 0; index < cells.Length; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(index == 0 ? 2 : 1, GridUnitType.Star) });
            var cell = Paragraph(cells[index]);
            Grid.SetColumn(cell, index);
            row.Children.Add(cell);
        }
        return row;
    }

    /// <summary>Formats a measured value and reports missing readings using a visible placeholder.</summary>
    private static string FormatReading(double? value, string unit) => value is { } number
        ? (number.ToString("0.##", CultureInfo.CurrentCulture) + " " + unit).TrimEnd()
        : "—";

    /// <summary>Delegates a Windows administrator restart to the owning host.</summary>
    private async Task RequestAdministratorAsync()
    {
        if (_restarting || RestartAsAdministrator is not { } restart) { return; }
        _restarting = true;
        DriverAdministratorButton.IsEnabled = SensorAdministratorButton.IsEnabled = false;
        try
        {
            await restart();
        }
        finally
        {
            _restarting = false;
            if (!_closed)
            {
                DriverAdministratorButton.IsEnabled = SensorAdministratorButton.IsEnabled = true;
            }
        }
    }

    /// <summary>Uses each installed family's typeface in the selector and the selected value.</summary>
    private void ApplyFonts(StudioPreferences preferences, StudioAuxiliaryState auxiliary)
    {
        var family = preferences.FontFamily;
        var names = (auxiliary.Fonts.Value?.Families ?? [])
            .Append(family).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        FontBox.Items.Clear();
        foreach (var name in names)
        {
            var item = new ComboBoxItem { Content = name, FontFamily = new FontFamily(name) };
            FontBox.Items.Add(item);
            if (string.Equals(name, family, StringComparison.OrdinalIgnoreCase)) { FontBox.SelectedItem = item; }
        }
        FontBox.FontFamily = new FontFamily(family);
        var status = auxiliary.Fonts.Error ?? auxiliary.Fonts.Value?.Notice;
        ToolTipService.SetToolTip(FontBox, status);
    }

    /// <summary>Lets users apply a custom font family and shows the engine's installed choices.</summary>
    private async Task ShowFontsAsync()
    {
        if (_dialogOpen) { return; }
        var entry = new TextBox { Header = "Font family", MaxLength = 128, Text = _viewModel.Preferences.FontFamily };
        var status = Paragraph("Loading installed typefaces…");
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(entry);
        content.Children.Add(status);
        var dialog = new ContentDialog
        {
            Title = "Theme typeface",
            Content = content,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        var shown = ShowDialogAsync(dialog);
        if (_session.Supports("fonts")) { await _viewModel.ReadFontsAsync(); }
        var operation = _viewModel.Auxiliary.Fonts;
        var names = operation.Value?.Families ?? [];
        if (names.Count > 0)
        {
            var fontChoices = new ComboBox { Header = "Installed typefaces", HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var name in names)
            {
                fontChoices.Items.Add(new ComboBoxItem { Content = name, FontFamily = new FontFamily(name) });
            }
            fontChoices.SelectionChanged += (_, _) =>
            {
                if (fontChoices.SelectedItem is ComboBoxItem { Content: string name })
                {
                    entry.Text = name;
                    fontChoices.FontFamily = new FontFamily(name);
                }
            };
            content.Children.Insert(1, fontChoices);
        }
        SetText(status, operation.Error ?? operation.Value?.Notice ?? string.Empty);
        status.Visibility = VisibleWhen(status.Text.Length > 0);
        if (await shown == ContentDialogResult.Primary)
        {
            var family = entry.Text.Trim();
            Change(p => p.FontFamily = family.Length == 0 ? "Cascadia Mono" : family);
        }
    }

    /// <summary>Edits one selected theme's light or dark palette using the shared validator.</summary>
    private async Task ShowPaletteAsync()
    {
        var preferences = _viewModel.Preferences;
        if (_dialogOpen || string.IsNullOrWhiteSpace(preferences.SelectedTheme)) { return; }
        var key = preferences.SelectedTheme + (preferences.Light ? "@light" : "@dark");
        var palette = _viewModel.Read().Palettes.GetValueOrDefault(key) ?? new ThemePalette();
        var content = new StackPanel { Spacing = 7 };
        content.Children.Add(Paragraph("Enter #RRGGBB. Leave a value blank to use the theme default."));
        var names = new[] { "Primary text", "Secondary text", "Accent", "Warning", "Information" };
        var colors = new[] { palette.TextPrimary, palette.TextSecondary, palette.Accent, palette.Warning, palette.Info };
        var fields = names.Select((name, index) => new TextBox
        {
            Header = name,
            Text = colors[index] ?? string.Empty,
            MaxLength = 7
        }).ToArray();
        foreach (var field in fields) { content.Children.Add(field); }
        var error = Paragraph(string.Empty);
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        content.Children.Add(error);

        var dialog = new ContentDialog
        {
            Title = $"Theme colors · {(preferences.Light ? "Light" : "Dark")}",
            Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = "Apply",
            SecondaryButtonText = "Reset",
            CloseButtonText = "Cancel"
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var values = fields.Select(field => field.Text.Trim().ToUpperInvariant()).Select(value => value.Length == 0 ? null : value).ToArray();
            try
            {
                Commit(() => _viewModel.SetPalette(key, new ThemePalette(values[0], values[1], values[2], values[3], values[4])));
            }
            catch (ArgumentException invalidColor)
            {
                SetText(error, invalidColor.Message);
                args.Cancel = true;
            }
        };
        dialog.SecondaryButtonClick += (_, args) =>
        {
            Commit(() => _viewModel.SetPalette(key, null));
            foreach (var field in fields) { field.Text = string.Empty; }
            SetText(error, string.Empty);
            args.Cancel = true;
        };
        await ShowDialogAsync(dialog);
    }

    /// <summary>Shows installed version, scope, author, legal links and the diagnostic draft action.</summary>
    internal async Task ShowAboutAsync()
    {
        if (_dialogOpen || _closed) { return; }
        var assembly = typeof(MainWindow).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? assembly.GetName().Version?.ToString() ?? "unknown";
        var content = new StackPanel { Spacing = 8 };
        var identity = new Grid { ColumnSpacing = 14 };
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var icon = new Image
        {
            Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "thermalright-vibeware.ico"))),
            Width = 56, Height = 56, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top
        };
        AutomationProperties.SetName(icon, "TermalRight VibeWare");
        identity.Children.Add(icon);
        var description = new StackPanel { Spacing = 4 };
        Grid.SetColumn(description, 1);
        var versionLabel = Paragraph($"Version {version}");
        versionLabel.IsTextSelectionEnabled = true;
        description.Children.Add(versionLabel);
        description.Children.Add(Paragraph("Umberto Giacobbi"));
        identity.Children.Add(description);
        content.Children.Add(identity);
        var copy = new Button { Content = "Copy version", IsEnabled = version != "unknown" };
        AutomationProperties.SetAutomationId(copy, "AboutCopyVersion");
        var copyStatus = Paragraph(string.Empty);
        copyStatus.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(copyStatus, AutomationLiveSetting.Polite);
        copy.Click += (_, _) =>
        {
            copyStatus.Visibility = Visibility.Visible;
            try
            {
                var package = new DataPackage();
                package.SetText(version);
                Clipboard.SetContent(package);
                Clipboard.Flush();
                SetText(copyStatus, "Version copied.");
            }
            catch (Exception) { SetText(copyStatus, "Clipboard unavailable. Select the version above to copy it."); }
        };
        description.Children.Add(copy);
        content.Children.Add(copyStatus);
        content.Children.Add(Paragraph("I built TermalRight VibeWare to show my themes and system readings on a small USB display."));
        content.Children.Add(Paragraph("I guide the AI-assisted development of this independent hobby project. I provide it as is, without warranty."));

        var links = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
        links.ColumnDefinitions.Add(new ColumnDefinition());
        links.ColumnDefinitions.Add(new ColumnDefinition());
        links.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        links.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var (label, address, row, column) in new[]
        {
            ("Project source", "https://github.com/umbertotechnopreneur/thermalright", 0, 0),
            ("MIT license", "https://github.com/umbertotechnopreneur/thermalright/blob/main/LICENSE", 0, 1),
            ("Terms", "https://umbertogiacobbi.biz/terms/", 1, 0),
            ("Privacy", "https://umbertogiacobbi.biz/privacy/", 1, 1)
        })
        {
            var link = new HyperlinkButton { Content = Paragraph(label), NavigateUri = new Uri(address), Padding = new Thickness(0, 3, 0, 3) };
            AutomationProperties.SetName(link, label);
            Grid.SetRow(link, row);
            Grid.SetColumn(link, column);
            links.Children.Add(link);
        }
        content.Children.Add(links);
        var initiative = new Grid { ColumnSpacing = 12 };
        initiative.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        initiative.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var badge = new Image
        {
            Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "vibeware-logo.png"))),
            Width = 56, Height = 56, Stretch = Stretch.Uniform
        };
        AutomationProperties.SetAccessibilityView(badge, AccessibilityView.Raw);
        initiative.Children.Add(badge);
        var caption = Paragraph("VibeWare manifesto");
        caption.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(caption, 1);
        initiative.Children.Add(caption);
        var manifesto = new HyperlinkButton
        {
            NavigateUri = new Uri("https://umbertogiacobbi.biz/vibeware/manifesto"),
            Content = initiative,
            Padding = new Thickness(0, 3, 0, 3)
        };
        AutomationProperties.SetName(manifesto, "Read the VibeWare manifesto");
        content.Children.Add(manifesto);
        content.Children.Add(new HyperlinkButton { Content = "umbertogiacobbi.biz", NavigateUri = new Uri("https://umbertogiacobbi.biz") });

        if (PrepareDiagnostics is { } prepare && DraftEmail is { } draft)
        {
            content.Children.Add(new TextBlock { Text = "Support diagnostics", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            content.Children.Add(Paragraph("Review a sample of each filtered log before saving. Exported logs are not sent automatically."));
            var review = new Button { Content = "Preview diagnostics…" };
            var save = new Button { Content = "Save ZIP", IsEnabled = false };
            var email = new Button { Content = "Open email draft…", IsEnabled = false };
            var sample = Paragraph(string.Empty);
            sample.Visibility = Visibility.Collapsed;
            sample.IsTextSelectionEnabled = true;
            var status = Paragraph(string.Empty);
            status.IsTextSelectionEnabled = true;
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            VibeWareDiagnostics.SupportPreview? preview = null;
            string? archive = null;
            async void OnSupportAction(object sender, RoutedEventArgs args)
            {
                if (!review.IsEnabled) { return; }
                review.IsEnabled = save.IsEnabled = email.IsEnabled = false;
                try
                {
                    if (ReferenceEquals(sender, review))
                    {
                        preview = null;
                        archive = null;
                        sample.Visibility = Visibility.Collapsed;
                        SetText(status, "Preparing preview…");
                        preview = await prepare();
                        if (!content.IsLoaded) { return; }
                        SetText(sample, $"Files and first lines (sample only)\n{preview.Sample}\n\nSave to {preview.Path}");
                        sample.Visibility = Visibility.Visible;
                        SetText(status, "Preview ready.");
                    }
                    else if (ReferenceEquals(sender, save) && preview is { } snapshot)
                    {
                        archive = await Task.Run(() => VibeWareDiagnostics.SaveSupportArchive(snapshot));
                        if (!content.IsLoaded) { return; }
                        preview = null;
                        SetText(status, $"Saved to {archive}. Review the ZIP before sharing.");
                    }
                    else if (ReferenceEquals(sender, email) && archive is not null)
                    {
                        var message = await draft(archive);
                        if (content.IsLoaded) { SetText(status, message); }
                    }
                }
                catch (Exception failure)
                {
                    if (content.IsLoaded) { SetText(status, failure.Message); }
                }
                finally
                {
                    if (content.IsLoaded)
                    {
                        review.IsEnabled = true;
                        save.IsEnabled = preview is not null;
                        email.IsEnabled = archive is not null;
                    }
                }
            }
            review.Click += OnSupportAction;
            save.Click += OnSupportAction;
            email.Click += OnSupportAction;
            content.Children.Add(review);
            content.Children.Add(sample);
            content.Children.Add(save);
            content.Children.Add(email);
            content.Children.Add(status);
        }

        await ShowDialogAsync(new ContentDialog
        {
            Title = "About TermalRight VibeWare",
            Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            CloseButtonText = "Close"
        });
    }

    /// <summary>Shows at most one native studio dialog at a time.</summary>
    internal async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        if (_dialogOpen || _closed || RootGrid.XamlRoot is not { } root) { return ContentDialogResult.None; }
        _dialogOpen = true;
        try
        {
            dialog.XamlRoot = root;
            dialog.RequestedTheme = RootGrid.RequestedTheme;
            return await dialog.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    /// <summary>Creates readable, wrapping text for diagnostics and dialog content.</summary>
    private static TextBlock Paragraph(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
}
