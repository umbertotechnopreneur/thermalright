/* VBWR B
  Project: Thermalright VibeWare
  Repository: https://github.com/umbertotechnopreneur/thermalright
  Creator: Umberto Giacobbi | https://umbertogiacobbi.biz

  File: MainWindow.xaml.cs
  Purpose: Projects the shared studio session onto the native Windows workspace.

  VibeWare: Human intent, AI execution, and plenty of tokens
  Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto

  Created with AI: OpenAI Codex; native WinUI 3 presentation; 2026-12-02.
  Human guidance: Umberto Giacobbi; migrate the Windows studio to WinUI 3 and retain the existing engine and settings.

  Copyright (c) 2026 Umberto Giacobbi
  SPDX-License-Identifier: MIT
  VBWR E */

using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using ThermalrightVibeWare.Contracts;
using ThermalrightVibeWare.Studio;
using Windows.Storage.Streams;

namespace ThermalrightVibeWare.WinUI;

/// <summary>Projects the shared studio state onto Windows-native controls.</summary>
public sealed partial class MainWindow : Window
{
    private static readonly StudioSection[] ThemeSections =
        [StudioSection.Preview, StudioSection.Appearance, StudioSection.Display, StudioSection.Diagnostics];

    private static readonly int[] AppearanceModes = [0, 2, 1];

    private static readonly PanelChoice[] RefreshChoices =
        [new("1000", "1 s"), new("500", "500 ms"), new("250", "250 ms"), new("100", "100 ms"), new("50", "50 ms"), new("25", "25 ms")];

    private static readonly PanelChoice[] QualityChoices =
        [new("poor", "Poor"), new("low", "Low"), new("medium", "Medium"), new("high", "High")];

    private static readonly PanelChoice[] AutoProfile = [new("auto", "Auto size")];

    private readonly StudioSession _session;
    private readonly StudioViewModel _viewModel;
    private readonly DispatcherQueueTimer _projectionTimer;
    private StudioSnapshot? _appliedSnapshot;
    private StudioPreferences? _appliedPreferences;
    private StudioAuxiliaryState? _appliedAuxiliary;
    private StudioWorkspace? _appliedWorkspace;
    private long _appliedModelRevision = -1;
    private long _appliedFrameRevision = -1;
    private string? _previewTheme;
    private bool _decodingFrame;
    private bool _initialized;
    private bool _projecting;
    private bool _closed;

    /// <summary>Signals that WinUI has supplied a root for dialogs and first-run actions.</summary>
    internal event Action? Ready;

    /// <summary>Host-provided restart action, available in a non-elevated Windows process.</summary>
    internal Func<Task>? RestartAsAdministrator { get; set; }

    /// <summary>Host-provided actions for reviewing a snapshot and drafting mail separately.</summary>
    internal Func<Task<Tools.Widgets.VibeWareDiagnostics.SupportPreview>>? PrepareDiagnostics { get; set; }
    internal Func<string, Task<string>>? DraftEmail { get; set; }

    /// <summary>Constructs native controls for an already-owned and running studio session.</summary>
    internal MainWindow(StudioSession session)
    {
        _session = session;
        _viewModel = session.ViewModel;
        InitializeComponent();

        _projectionTimer = DispatcherQueue.CreateTimer();
        _projectionTimer.Interval = TimeSpan.FromMilliseconds(125);
        _projectionTimer.IsRepeating = true;
        _projectionTimer.Tick += (_, _) => RefreshView();
        RootGrid.Loaded += (_, _) =>
        {
            if (_initialized) { return; }
            _initialized = true;
            UpdateSystemAppearance();
            RefreshView();
            _projectionTimer.Start();
            Ready?.Invoke();
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _projectionTimer.Stop();
            _session.PreviewRequested = false;
        };
        RootGrid.SizeChanged += (_, args) =>
            CatalogColumn.Width = new GridLength(args.NewSize.Width < 860 ? 178 : 236);
        RootGrid.ActualThemeChanged += (_, _) => UpdateSystemAppearance();

        RefreshBox.ItemsSource = RefreshChoices;
        QualityBox.ItemsSource = QualityChoices;
        ProfilesBox.ItemsSource = AutoProfile;
        AppearanceProfilesBox.ItemsSource = AutoProfile;
        ConnectControls();
    }

    /// <summary>Connects native input to explicit session and view model actions.</summary>
    private void ConnectControls()
    {
        WorkspaceTabs.SelectionChanged += (_, _) =>
        {
            if (WorkspaceTabs.SelectedIndex is 0 or 1)
            {
                SelectWorkspace(WorkspaceTabs.SelectedIndex == 0 ? StudioSection.Themes : StudioSection.SensorDebug);
            }
        };
        ThemeTabs.SelectionChanged += (_, _) =>
        {
            if (ThemeTabs.SelectedIndex >= 0)
            {
                SelectWorkspace(ThemeSections[ThemeTabs.SelectedIndex]);
            }
        };
        AppearanceBox.SelectionChanged += (_, _) =>
        {
            if (AppearanceBox.SelectedIndex >= 0)
            {
                Change(p => p.Appearance = AppearanceModes[AppearanceBox.SelectedIndex]);
            }
        };
        CategoriesBox.SelectionChanged += (_, _) =>
        {
            if (CategoriesBox.SelectedItem is PanelChoice category && _session.Snapshot.Catalog is { } catalog)
            {
                Commit(() => _viewModel.SelectCategory(category.Id, catalog));
            }
        };
        ThemeList.SelectionChanged += (_, _) =>
        {
            if (ThemeList.SelectedItem is ThemeChoiceDto theme && _session.Snapshot.Catalog is { } catalog)
            {
                Commit(() => _viewModel.SelectTheme(theme.Id, catalog));
            }
        };
        ReloadCatalogButton.Click += async (_, _) => await _session.ReloadCatalogAsync();
        PreviousThemeButton.Click += (_, _) => NavigateTheme(-1);
        NextThemeButton.Click += (_, _) => NavigateTheme(1);
        PreviousPageButton.Click += (_, _) => Commit(() => _viewModel.NavigatePage(_session.Snapshot, -1));
        NextPageButton.Click += (_, _) => Commit(() => _viewModel.NavigatePage(_session.Snapshot, 1));
        RotationBox.Click += (_, _) => Commit(() => _viewModel.SetRotation(RotationBox.IsChecked == true));
        SpectrumBox.Click += (_, _) => Change(p => p.ShowSpectrum = SpectrumBox.IsChecked == true);

        DevicesBox.SelectionChanged += (_, _) =>
        {
            if (!_projecting && _initialized && DevicesBox.SelectedItem is PanelChoice device)
            {
                _session.SelectDevice(device.Id);
            }
        };
        foreach (var box in new[] { ProfilesBox, AppearanceProfilesBox })
        {
            box.SelectionChanged += (_, _) =>
            {
                if (_session.Snapshot.CanSelectProfile && box.SelectedItem is PanelChoice profile)
                {
                    Commit(() => _viewModel.SelectProfile(profile.Id));
                }
            };
        }
        RefreshDevicesButton.Click += async (_, _) => await _session.RefreshDevicesAsync();
        StartButton.Click += async (_, _) => await _session.StartSelectedAsync();
        StopButton.Click += async (_, _) => await _session.StopAsync();
        foreach (var box in new[] { MusicScreenBox, CodexScreenBox, SystemScreenBox })
        {
            box.Click += (_, _) => Commit(() => _viewModel.SetScreen((string)box.Tag, box.IsChecked == true));
        }

        RefreshBox.SelectionChanged += (_, _) =>
        {
            if (RefreshBox.SelectedItem is PanelChoice interval && int.TryParse(interval.Id, out var milliseconds))
            {
                Change(p => p.RefreshMilliseconds = milliseconds);
            }
        };
        QualityBox.SelectionChanged += (_, _) =>
        {
            if (QualityBox.SelectedItem is PanelChoice quality)
            {
                Change(p => p.JpegQuality = quality.Id);
            }
        };
        FontBox.SelectionChanged += (_, _) =>
        {
            if (FontBox.SelectedItem is ComboBoxItem { Content: string family })
            {
                Change(p => p.FontFamily = family);
            }
        };
        MoreFontsButton.Click += async (_, _) => await ShowFontsAsync();
        PaletteButton.Click += async (_, _) => await ShowPaletteAsync();
        AboutLink.Click += async (_, _) => await ShowAboutAsync();
        FontScale.ValueChanged += (_, args) => Change(p => p.FontScale = args.NewValue / 100);
        FiltersBox.Click += (_, _) => Change(p => p.ColorFiltersEnabled = FiltersBox.IsChecked == true);
        HueSlider.ValueChanged += (_, args) => Commit(() => _viewModel.SetColor(StudioColorControl.Hue, args.NewValue));
        SaturationSlider.ValueChanged += (_, args) => Commit(() => _viewModel.SetColor(StudioColorControl.Saturation, args.NewValue));
        BrightnessSlider.ValueChanged += (_, args) => Commit(() => _viewModel.SetColor(StudioColorControl.Brightness, args.NewValue));
        ContrastSlider.ValueChanged += (_, args) => Commit(() => _viewModel.SetColor(StudioColorControl.Contrast, args.NewValue));
        ResetColorsButton.Click += (_, _) => Commit(_viewModel.ResetColors);

        DiagnosticsBox.Click += async (_, _) => await _viewModel.ReadDiagnosticsAsync(DiagnosticsBox.IsChecked == true);
        OpenLogButton.Click += async (_, _) => await _viewModel.OpenDiagnosticsAsync();
        RefreshDriverButton.Click += async (_, _) => await _viewModel.ReadSensorDriverAsync();
        OpenDriverButton.Click += async (_, _) => await _viewModel.OpenSensorDriverFolderAsync();
        RefreshSensorsButton.Click += async (_, _) => await _viewModel.ReadSensorDebugAsync();
        RefreshCodexButton.Click += async (_, _) => await _viewModel.ReadCodexAsync(force: true);
        PrepareCodexButton.Click += async (_, _) => await _viewModel.PrepareCodexAsync();
        SensorAdministratorButton.Click += async (_, _) => await RequestAdministratorAsync();
        DriverAdministratorButton.Click += async (_, _) => await RequestAdministratorAsync();
    }

    /// <summary>Applies a workspace selection without interrupting an explicit physical output session.</summary>
    private void SelectWorkspace(StudioSection section)
    {
        if (!_initialized || _projecting) { return; }
        _viewModel.SelectSection(section);
        RefreshView();
    }

    /// <summary>Applies the latest session state and decodes at most one preview at a time.</summary>
    private void RefreshView()
    {
        if (_closed || _projecting) { return; }

        var snapshot = _session.Snapshot;
        var preferences = _viewModel.Preferences;
        var auxiliary = _viewModel.Auxiliary;
        var workspace = _viewModel.Workspace;
        if (!ReferenceEquals(_appliedSnapshot, snapshot) || _appliedPreferences != preferences ||
            !ReferenceEquals(_appliedAuxiliary, auxiliary) || _appliedWorkspace != workspace)
        {
            _projecting = true;
            try
            {
                if (_appliedWorkspace != workspace)
                {
                    ApplyWorkspace(workspace);
                }
                if (_appliedPreferences?.Appearance != preferences.Appearance)
                {
                    ApplyAppearance(preferences);
                }
                ApplyCatalog(snapshot, preferences);
                ApplyPreferences(preferences, auxiliary);
                ApplyStatus(snapshot, preferences, auxiliary);
                ApplyAuxiliary(snapshot, workspace, auxiliary);
                _appliedSnapshot = snapshot;
                _appliedPreferences = preferences;
                _appliedAuxiliary = auxiliary;
                _appliedWorkspace = workspace;
            }
            finally
            {
                _projecting = false;
            }
        }

        RefreshVisibleOperations(workspace);
        if (workspace.ShowsPreview && !_decodingFrame)
        {
            _ = UpdatePreviewAsync(snapshot, preferences);
        }
    }

    /// <summary>Switches panels while keeping the preview and settings within the available viewport.</summary>
    private void ApplyWorkspace(StudioWorkspace workspace)
    {
        WorkspaceTabs.SelectedIndex = workspace.SensorDebugOpen ? 1 : 0;
        ThemeTabs.SelectedIndex = Array.IndexOf(ThemeSections, workspace.ThemeSection);
        ThemesWorkspace.Visibility = VisibleWhen(!workspace.SensorDebugOpen);
        SensorWorkspace.Visibility = VisibleWhen(workspace.SensorDebugOpen);
        PreviewSurface.Visibility = VisibleWhen(workspace.ShowsPreview);
        PreviewRow.Height = workspace.ShowsPreview ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        SettingsRow.Height = workspace.ShowsPreview ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        SettingsScroller.VerticalScrollMode = workspace.ShowsPreview ? ScrollMode.Disabled : ScrollMode.Enabled;
        SettingsScroller.VerticalScrollBarVisibility = workspace.ShowsPreview ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        PreviewSettings.Visibility = VisibleWhen(workspace.ThemeSection == StudioSection.Preview);
        AppearanceSettings.Visibility = VisibleWhen(workspace.ThemeSection == StudioSection.Appearance);
        DisplaySettings.Visibility = VisibleWhen(workspace.ThemeSection == StudioSection.Display);
        DiagnosticsSettings.Visibility = VisibleWhen(workspace.ThemeSection == StudioSection.Diagnostics);
        _session.PreviewRequested = workspace.ShowsPreview;
        if (!workspace.SensorDebugOpen && workspace.ThemeSection == StudioSection.Diagnostics)
        {
            _sensorDriverRequested = false;
        }
    }

    /// <summary>Changes the native theme and lets Windows resolve Auto.</summary>
    private void ApplyAppearance(StudioPreferences preferences)
    {
        AppearanceBox.SelectedIndex = preferences.Appearance switch { 1 => 2, 2 => 1, _ => 0 };
        RootGrid.RequestedTheme = preferences.Appearance switch
        {
            1 => ElementTheme.Dark,
            2 => ElementTheme.Light,
            _ => ElementTheme.Default
        };
        UpdateSystemAppearance();
    }

    /// <summary>Matches the engine's Auto preview appearance to the theme assigned by Windows.</summary>
    private void UpdateSystemAppearance()
    {
        if (RootGrid.XamlRoot is null || RootGrid.RequestedTheme != ElementTheme.Default) { return; }
        var light = RootGrid.ActualTheme == ElementTheme.Light;
        if (_viewModel.Preferences.SystemLight != light)
        {
            _viewModel.Edit(p => p.SystemLight = light);
            _session.Wake();
        }
    }

    /// <summary>Applies a preference edit using the studio's delayed persistence and refresh.</summary>
    private void Change(Action<StudioPreferences> edit) => Commit(() => _viewModel.Edit(edit));

    /// <summary>Accepts user input only and delegates persistence and wakeup to the shared session.</summary>
    private void Commit(Action change)
    {
        if (!_initialized || _projecting || _closed) { return; }
        change();
        _session.ScheduleSave();
        _session.Wake();
        RefreshView();
    }

    /// <summary>Moves the selection within the active catalog category.</summary>
    private void NavigateTheme(int step)
    {
        if (_session.Snapshot.Catalog is { } catalog)
        {
            Commit(() => _viewModel.NavigateTheme(catalog, step));
        }
    }

    /// <summary>Updates catalog controls and track links using the newest selected theme.</summary>
    private void ApplyCatalog(StudioSnapshot snapshot, StudioPreferences preferences)
    {
        var catalog = snapshot.Catalog;
        var categoryChanged = !ReferenceEquals(_appliedSnapshot?.Catalog, catalog) ||
            _appliedPreferences?.SelectedCategory != preferences.SelectedCategory;
        if (categoryChanged)
        {
            CategoriesBox.ItemsSource = catalog?.Categories;
            ThemeList.ItemsSource = catalog?.Themes.Where(theme => theme.Category == preferences.SelectedCategory).ToArray();
        }

        ApplyChoice(CategoriesBox, preferences.SelectedCategory);
        var available = ThemeList.ItemsSource as ThemeChoiceDto[] ?? [];
        var selected = available.FirstOrDefault(theme => theme.Id == preferences.SelectedTheme);
        if (!ReferenceEquals(ThemeList.SelectedItem, selected))
        {
            ThemeList.SelectedItem = selected;
            if (selected is not null && _initialized) { ThemeList.ScrollIntoView(selected); }
        }

        var frame = snapshot.FrameRequestedThemeId == preferences.SelectedTheme ? snapshot.Frame : null;
        var shown = frame?.ActiveThemeId is { } activeId
            ? catalog?.Themes.FirstOrDefault(theme => theme.Id == activeId) ?? selected
            : selected;
        SetText(ThemeTitle, frame?.FrameSuppressed == true ? "No active screens" :
            shown?.Name ?? (catalog is null ? "Loading themes…" : "No themes installed"));
        SetText(ThemeDescription, shown?.Description ?? string.Empty);

        var index = Array.IndexOf(available, selected);
        SetText(ThemePosition, index >= 0 ? $"{index + 1} of {available.Length}" : "No themes");
        PreviousThemeButton.IsEnabled = NextThemeButton.IsEnabled = available.Length > 1;
        ReloadCatalogButton.IsEnabled = _session.Supports("themes") && !snapshot.CatalogRefreshPending;

        var page = _viewModel.GetPage(preferences, snapshot);
        PageControls.Visibility = VisibleWhen(page.Count > 1);
        SetText(PagePosition, page.Title is { Length: > 0 } ? $"{page.Index + 1} of {page.Count} · {page.Title}" : $"{page.Index + 1} of {page.Count}");
        PreviousPageButton.IsEnabled = NextPageButton.IsEnabled = page.CanNavigate;
        SpectrumBox.Visibility = VisibleWhen(selected?.SupportsSpectrum == true);
        PaletteButton.IsEnabled = selected is not null;

        var artist = frame?.ArtistSources;
        var biography = UpdateLink(BiographyLink, artist?.BiographyUrl);
        var photo = UpdateLink(PhotoLink, artist?.PhotoUrl);
        var sales = UpdateLink(SalesLink, artist?.SalesUrl);
        ArtistLinks.Visibility = VisibleWhen(biography || photo || sales);
    }

    /// <summary>Projects persisted settings and keeps settings editors consistent with the model.</summary>
    private void ApplyPreferences(StudioPreferences preferences, StudioAuxiliaryState auxiliary)
    {
        RotationBox.IsChecked = preferences.CycleThemes;
        SpectrumBox.IsChecked = preferences.ShowSpectrum;
        ApplyChoice(ProfilesBox, preferences.ProfileSelection);
        ApplyChoice(AppearanceProfilesBox, preferences.ProfileSelection);
        ApplyChoice(RefreshBox, preferences.RefreshMilliseconds.ToString(CultureInfo.InvariantCulture));
        ApplyChoice(QualityBox, preferences.JpegQuality);
        FontScale.Value = preferences.FontScale * 100;
        FiltersBox.IsChecked = preferences.ColorFiltersEnabled;
        FilterSliders.Visibility = VisibleWhen(preferences.ColorFiltersEnabled);
        ResetColorsButton.Visibility = FilterSliders.Visibility;
        HueSlider.Value = preferences.HueDegrees;
        SaturationSlider.Value = preferences.SaturationPercent;
        BrightnessSlider.Value = preferences.BrightnessPercent;
        ContrastSlider.Value = preferences.ContrastPercent;
        if (_appliedPreferences?.FontFamily != preferences.FontFamily || _appliedAuxiliary?.Fonts != auxiliary.Fonts)
        {
            ApplyFonts(preferences, auxiliary);
        }

        var model = _viewModel.Read();
        if (model.Revision == _appliedModelRevision) { return; }
        foreach (var box in new[] { MusicScreenBox, CodexScreenBox, SystemScreenBox })
        {
            box.IsChecked = model.ScreenEnabled.GetValueOrDefault((string)box.Tag);
        }
        _appliedModelRevision = model.Revision;
    }

    /// <summary>Projects availability and status from the shared engine without inferring hardware state.</summary>
    private void ApplyStatus(StudioSnapshot snapshot, StudioPreferences preferences, StudioAuxiliaryState auxiliary)
    {
        if (!ReferenceEquals(_appliedSnapshot?.Devices, snapshot.Devices))
        {
            DevicesBox.ItemsSource = snapshot.Devices;
        }
        ApplyChoice(DevicesBox, preferences.SelectedDeviceId);

        if (snapshot.Frame is { Profiles: var profiles })
        {
            if (ProfilesBox.ItemsSource is not IReadOnlyList<PanelChoice> choices ||
                !choices.Skip(1).SequenceEqual(profiles))
            {
                var options = AutoProfile.Concat(profiles).ToArray();
                ProfilesBox.ItemsSource = AppearanceProfilesBox.ItemsSource = options;
                ApplyChoice(ProfilesBox, preferences.ProfileSelection);
                ApplyChoice(AppearanceProfilesBox, preferences.ProfileSelection);
            }
        }

        DevicesBox.IsEnabled = snapshot.CanSelectDevice;
        ProfilesBox.IsEnabled = AppearanceProfilesBox.IsEnabled = snapshot.CanSelectProfile;
        RefreshDevicesButton.IsEnabled = snapshot.CanSelectDevice;
        StartButton.IsEnabled = snapshot.CanStart(preferences);
        StopButton.IsEnabled = snapshot.CanStop;
        var notices = (snapshot.Frame?.Notices ?? []).Concat(snapshot.Catalog?.Notices ?? [])
            .Concat(new[] { _session.Model.PersistenceNotice }.OfType<string>())
            .Concat(auxiliary.Notices).Distinct(StringComparer.Ordinal);
        var status = snapshot.PersistenceError ?? string.Join(" · ", new[] { snapshot.Status }.Concat(notices));
        if (StatusText.Text != status) { ToolTipService.SetToolTip(StatusText, status); }
        SetText(StatusText, status);
        SetText(DisplayStatus, snapshot.Status);
    }

    /// <summary>Replaces the decoded preview only if the request still matches the current selection.</summary>
    private async Task UpdatePreviewAsync(StudioSnapshot snapshot, StudioPreferences preferences)
    {
        if (_previewTheme != preferences.SelectedTheme)
        {
            _previewTheme = preferences.SelectedTheme;
            _appliedFrameRevision = -1;
            ClearPreview("Waiting for preview…");
        }

        if (snapshot.FrameRequestedThemeId != preferences.SelectedTheme ||
            snapshot.Frame is not { } frame || _appliedFrameRevision == snapshot.FrameRevision)
        {
            return;
        }
        _appliedFrameRevision = snapshot.FrameRevision;
        if (frame.FrameSuppressed || frame.FrameJpeg is not { Length: > 0 } bytes)
        {
            ClearPreview(frame.FrameSuppressed ? "No active screens." :
                frame.Notices.FirstOrDefault() ?? "No preview is available for this theme.");
            return;
        }

        _decodingFrame = true;
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using var writer = new DataWriter(stream);
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            writer.DetachStream();
            stream.Seek(0);
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(stream);

            if (!_closed && _viewModel.Workspace.ShowsPreview &&
                _viewModel.Preferences.SelectedTheme == preferences.SelectedTheme)
            {
                PreviewImage.Source = bitmap;
                PreviewPlaceholder.Visibility = Visibility.Collapsed;
            }
            else
            {
                _appliedFrameRevision = -1;
            }
        }
        catch (Exception error) when (error is ArgumentException or COMException or IOException)
        {
            if (!_closed) { ClearPreview("The preview image could not be decoded."); }
        }
        finally
        {
            _decodingFrame = false;
        }
    }

    /// <summary>Clears stale imagery and shows a text fallback over the preview backing.</summary>
    private void ClearPreview(string message)
    {
        PreviewImage.Source = null;
        SetText(PreviewPlaceholder, message);
        PreviewPlaceholder.Visibility = Visibility.Visible;
    }

    /// <summary>Selects an existing choice without replacing its list or raising redundant events.</summary>
    private static void ApplyChoice(ComboBox box, string? id)
    {
        var choice = (box.ItemsSource as IEnumerable<PanelChoice>)?.FirstOrDefault(item => item.Id == id);
        if (!ReferenceEquals(box.SelectedItem, choice)) { box.SelectedItem = choice; }
    }

    /// <summary>Displays an artist resource link only when the engine supplied an HTTPS address.</summary>
    private static bool UpdateLink(HyperlinkButton link, string? value)
    {
        var valid = Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
        var target = valid ? uri : null;
        if (link.NavigateUri != target) { link.NavigateUri = target; }
        link.Visibility = VisibleWhen(valid);
        return valid;
    }

    /// <summary>Preserves accessibility announcements by setting text only when it changes.</summary>
    private static void SetText(TextBlock block, string text)
    {
        if (block.Text != text) { block.Text = text; }
    }

    /// <summary>Converts feature availability into native layout visibility.</summary>
    private static Visibility VisibleWhen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
