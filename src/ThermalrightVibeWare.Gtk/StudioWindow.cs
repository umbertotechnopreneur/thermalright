/* VBWR B
 * Thermalright VibeWare | https://umbertogiacobbi.biz/vibeware/manifesto
 * Native GTK 4 workspace for the shared Studio session.
 * Created with AI: OpenAI Codex; GTK 4 migration; 2026-12-02.
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 * VBWR E */

using System.Globalization;
using ThermalrightVibeWare.Contracts;
using ThermalrightVibeWare.Studio;

namespace ThermalrightVibeWare.GtkDesktop;

/// <summary>Projects catalog, preview and editable preferences into GTK widgets on the main loop.</summary>
internal sealed partial class StudioWindow
{
    private const string ProductName = Program.Title;
    private const string Website = "https://umbertogiacobbi.biz";
    private const string Repository = "https://github.com/umbertotechnopreneur/thermalright";
    private static readonly PanelChoice[] ProfileAuto = [new("auto", "Auto")];
    private static readonly PanelChoice[] Appearances = [new("0", "System"), new("1", "Dark"), new("2", "Light")];
    private static readonly PanelChoice[] Intervals = [new("1000", "1 s"), new("500", "500 ms"), new("250", "250 ms"),
        new("100", "100 ms"), new("50", "50 ms"), new("25", "25 ms")];
    private static readonly PanelChoice[] Qualities = [new("poor", "Poor"), new("low", "Low"), new("medium", "Medium"), new("high", "High")];

    private readonly StudioSession _session;
    private readonly StudioViewModel _model;
    private readonly Gtk.Settings? _settings = Gtk.Settings.GetDefault();
    private readonly bool _systemDark;
    private readonly Gtk.Stack _workspace = Gtk.Stack.New();
    private readonly Gtk.Picture _preview = Gtk.Picture.New();
    private readonly Gtk.Label _previewNotice = Text("Loading preview…");
    private readonly Gtk.Label _themeInfo = Text("");
    private readonly Gtk.Label _pageInfo = Text("");
    private readonly Gtk.Label _status = Text("");
    private readonly Gtk.Label _notices = Text("");
    private readonly Gtk.Label _trayStatus = Text("");
    private readonly Gtk.CheckButton _dark = Gtk.CheckButton.NewWithLabel("Dark");
    private readonly Gtk.CheckButton _spectrum = Gtk.CheckButton.NewWithLabel("Show spectrum");
    private readonly Gtk.CheckButton _colorFilters = Gtk.CheckButton.NewWithLabel("Color filters");
    private readonly Gtk.CheckButton _cycle = Gtk.CheckButton.NewWithLabel("Rotate enabled screens");
    private readonly Gtk.CheckButton _log = Gtk.CheckButton.NewWithLabel("Log errors");
    private readonly Dictionary<string, Gtk.CheckButton> _screens = new(StringComparer.Ordinal);
    private readonly Dictionary<StudioColorControl, Gtk.Scale> _filters = new();
    private readonly Gtk.Scale _fontScale = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, 0.7, 1.5, 0.1);
    private readonly ChoicePicker _categories = new();
    private readonly ChoicePicker _themes = new();
    private readonly ChoicePicker _profiles = new();
    private readonly ChoicePicker _appearance = new();
    private readonly ChoicePicker _refreshRate = new();
    private readonly ChoicePicker _quality = new();
    private readonly ChoicePicker _fonts = new();
    private readonly Gtk.Button _previousTheme = Gtk.Button.NewWithLabel("Previous theme");
    private readonly Gtk.Button _nextTheme = Gtk.Button.NewWithLabel("Next theme");
    private readonly Gtk.Button _previousPage = Gtk.Button.NewWithLabel("Previous page");
    private readonly Gtk.Button _nextPage = Gtk.Button.NewWithLabel("Next page");
    private readonly Gtk.Button _palette = Gtk.Button.NewWithLabel("Theme colors");
    private bool _projecting;
    private long _frameRevision = -1;
    private string? _previewTheme;
    private long _previewPage;
    private Gdk.Texture? _texture;
    private string? _previewFailure;

    /// <summary>Creates the main window and binds native controls to Studio commands.</summary>
    public StudioWindow(Gtk.Application app, StudioSession session)
    {
        _session = session;
        _model = session.ViewModel;
        _systemDark = _settings?.GtkApplicationPreferDarkTheme == true
            || _settings?.GtkThemeName?.EndsWith("-dark", StringComparison.OrdinalIgnoreCase) == true;
        if (_model.Preferences.SystemLight == _systemDark)
        {
            _model.Edit(preferences => preferences.SystemLight = !_systemDark);
        }

        Window = Gtk.ApplicationWindow.New(app);
        Window.Title = ProductName;
        Window.IconName = "thermalright-vibeware";
        Window.SetDefaultSize(1000, 780);

        var root = Column(14);
        root.MarginTop = root.MarginBottom = root.MarginStart = root.MarginEnd = 20;
        var header = Row(8);
        var identity = Column(5);
        identity.Hexpand = true;
        identity.Append(Heading(ProductName));
        var links = Row(8);
        links.Append(Text("Umberto Giacobbi"));
        links.Append(Button("About", ShowAbout));
        links.Append(Gtk.LinkButton.NewWithLabel($"{Website}/terms/", "Terms"));
        links.Append(Gtk.LinkButton.NewWithLabel($"{Website}/privacy/", "Privacy"));
        identity.Append(links);
        header.Append(identity);
        _dark.Valign = Gtk.Align.Start;
        _dark.OnToggled += (_, _) => Change(() => _model.Edit(p => p.Appearance = _dark.Active ? 1 : 2));
        header.Append(_dark);
        var initiative = Gtk.LinkButton.New($"{Website}/vibeware/manifesto");
        initiative.TooltipText = "About VibeWare";
        var logo = Gtk.Picture.NewForFilename(Path.Combine(AppContext.BaseDirectory, "Assets", "vibeware-logo.png"));
        logo.ContentFit = Gtk.ContentFit.Contain;
        logo.CanShrink = true;
        logo.SetAlternativeText("VibeWare");
        logo.SetSizeRequest(47, 47);
        initiative.SetChild(logo);
        initiative.SetSizeRequest(47, 47);
        initiative.Valign = Gtk.Align.Start;
        header.Append(initiative);
        root.Append(header);

        var navigation = Row(6);
        foreach (var (section, name) in new[]
        {
            (StudioSection.Preview, "Preview"), (StudioSection.Appearance, "Appearance"),
            (StudioSection.Display, "Display"), (StudioSection.Diagnostics, "Diagnostics"),
            (StudioSection.SensorDebug, "Sensor Debug")
        })
        {
            navigation.Append(Button(name, () => Navigate(section)));
        }
        root.Append(navigation);

        _preview.SetAlternativeText("Selected theme preview");
        _preview.ContentFit = Gtk.ContentFit.Contain;
        _preview.CanShrink = true;
        _preview.Hexpand = true;
        _preview.SetSizeRequest(-1, 260);
        var previewFrame = Gtk.Frame.New(null);
        previewFrame.Child = _preview;
        _previewFrame = previewFrame;
        root.Append(previewFrame);
        root.Append(_previewNotice);

        _workspace.Vexpand = true;
        _workspace.AddNamed(Scroll(BuildPreview()), StudioSection.Preview.ToString());
        _workspace.AddNamed(Scroll(BuildAppearance()), StudioSection.Appearance.ToString());
        _workspace.AddNamed(Scroll(BuildDisplay()), StudioSection.Display.ToString());
        _workspace.AddNamed(Scroll(BuildDiagnostics()), StudioSection.Diagnostics.ToString());
        _workspace.AddNamed(Scroll(BuildSensorDebug()), StudioSection.SensorDebug.ToString());
        root.Append(_workspace);
        root.Append(_status);
        root.Append(_notices);
        Window.Child = root;
        Navigate(StudioSection.Preview);
    }

    private readonly Gtk.Frame _previewFrame;

    /// <summary>Gets the window controlled by the GTK application host.</summary>
    public Gtk.ApplicationWindow Window { get; }

    /// <summary>Reflects availability of the desktop status notifier in the window.</summary>
    public void SetTrayAvailable(bool available)
    {
        _trayStatus.SetText(available ? "" : "The desktop notification area is unavailable.");
        _trayStatus.Visible = !available;
    }

    /// <summary>Changes the workspace and only requests preview frames while a preview is shown.</summary>
    private void Navigate(StudioSection section)
    {
        _model.SelectSection(section);
        _workspace.VisibleChildName = section.ToString();
        var showsPreview = _model.Workspace.ShowsPreview;
        _session.PreviewRequested = showsPreview;
        _previewFrame.Visible = showsPreview;
        _previewNotice.Visible = showsPreview && _texture is null;
        RequestWorkspaceData();
        Refresh();
    }

    /// <summary>Builds catalog selection and theme page navigation.</summary>
    private Gtk.Box BuildPreview()
    {
        var pane = Column(10);
        AddSetting(pane, "Screen", _categories.Widget);
        AddSetting(pane, "Theme", _themes.Widget);
        _categories.Changed += category =>
        {
            if (_session.Snapshot.Catalog is { } catalog) { Change(() => _model.SelectCategory(category, catalog)); }
        };
        _themes.Changed += theme =>
        {
            if (_session.Snapshot.Catalog is { } catalog) { Change(() => _model.SelectTheme(theme, catalog)); }
        };
        _previousTheme.OnClicked += (_, _) => Change(() => MoveTheme(-1));
        _nextTheme.OnClicked += (_, _) => Change(() => MoveTheme(1));
        _previousPage.OnClicked += (_, _) => Change(() => _model.NavigatePage(_session.Snapshot, -1));
        _nextPage.OnClicked += (_, _) => Change(() => _model.NavigatePage(_session.Snapshot, 1));
        pane.Append(_themeInfo);
        pane.Append(Text("Themes run Python code. Download themes only from the official repository."));
        var navigation = Row(8);
        foreach (var widget in new Gtk.Widget[] { _previousTheme, _nextTheme, _previousPage, _nextPage, _pageInfo })
        {
            navigation.Append(widget);
        }
        pane.Append(navigation);
        _spectrum.OnToggled += (_, _) => Change(() => _model.Edit(p => p.ShowSpectrum = _spectrum.Active));
        pane.Append(_spectrum);
        return pane;
    }

    /// <summary>Builds native color and typography controls with the shared preference ranges.</summary>
    private Gtk.Box BuildAppearance()
    {
        var pane = Column(10);
        _appearance.Changed += value => Change(() => _model.Edit(p => p.Appearance = int.Parse(value, CultureInfo.InvariantCulture)));
        _fonts.UseFamilyTypeface();
        _fonts.Changed += value => Change(() => _model.Edit(p => p.FontFamily = value));
        _fontScale.DrawValue = true;
        _fontScale.OnValueChanged += (_, _) => Change(() => _model.Edit(p => p.FontScale = Math.Round(_fontScale.GetValue(), 1)));
        _colorFilters.OnToggled += (_, _) => Change(() => _model.Edit(p => p.ColorFiltersEnabled = _colorFilters.Active));
        _palette.OnClicked += (_, _) => ShowPalette();
        AddSetting(pane, "Appearance", _appearance.Widget);
        AddSetting(pane, "Font family", _fonts.Widget);
        AddSetting(pane, "Font scale", _fontScale);
        pane.Append(_colorFilters);
        AddColorControl(pane, StudioColorControl.Saturation, 0, 200);
        AddColorControl(pane, StudioColorControl.Hue, -180, 180);
        AddColorControl(pane, StudioColorControl.Brightness, -100, 100);
        AddColorControl(pane, StudioColorControl.Contrast, 0, 200);
        var actions = Row(8);
        actions.Append(Button("Reset filters", () => Change(_model.ResetColors)));
        actions.Append(_palette);
        pane.Append(actions);
        return pane;
    }

    /// <summary>Adds a filter slider whose value is owned by Studio preferences.</summary>
    private void AddColorControl(Gtk.Box pane, StudioColorControl id, int minimum, int maximum)
    {
        var scale = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, minimum, maximum, 1);
        scale.DrawValue = true;
        scale.OnValueChanged += (_, _) => Change(() => _model.SetColor(id, scale.GetValue()));
        _filters.Add(id, scale);
        AddSetting(pane, id.ToString(), scale);
    }

    /// <summary>Builds device-independent panel controls available to the Linux preview.</summary>
    private Gtk.Box BuildDisplay()
    {
        var pane = Column(10);
        pane.Append(Text("USB display output is unavailable on Linux. Settings here apply to the local preview."));
        _profiles.Changed += value => Change(() => _model.SelectProfile(value));
        _refreshRate.Changed += value => Change(() => _model.Edit(p => p.RefreshMilliseconds = int.Parse(value, CultureInfo.InvariantCulture)));
        _quality.Changed += value => Change(() => _model.Edit(p => p.JpegQuality = value));
        AddSetting(pane, "Preview profile", _profiles.Widget);
        AddSetting(pane, "Refresh interval", _refreshRate.Widget);
        AddSetting(pane, "JPEG quality", _quality.Widget);
        pane.Append(Heading("Screens on display"));
        _cycle.OnToggled += (_, _) => Change(() => _model.SetRotation(_cycle.Active));
        pane.Append(_cycle);
        foreach (var (id, label) in new[] { ("multimedia", "Music"), ("codex", "Codex"), ("system", "System") })
        {
            var check = Gtk.CheckButton.NewWithLabel(label);
            check.OnToggled += (_, _) => Change(() => _model.SetScreen(id, check.Active));
            _screens.Add(id, check);
            pane.Append(check);
        }
        return pane;
    }

    /// <summary>Updates GTK widgets from the latest model snapshots without feeding control signals back into the model.</summary>
    public void Refresh()
    {
        if (_projecting) { return; }
        _projecting = true;
        try
        {
            var snapshot = _session.Snapshot;
            var model = _model.Read();
            var p = model.Preferences;
            var catalog = snapshot.Catalog;
            var auxiliary = _model.Auxiliary;
            if (catalog is not null)
            {
                var themes = catalog.Themes.Where(theme => theme.Category == p.SelectedCategory).ToArray();
                _categories.Sync(catalog.Categories, p.SelectedCategory);
                _themes.Sync(themes.Select(theme => new PanelChoice(theme.Id, theme.Name)), p.SelectedTheme);
                var selected = themes.FirstOrDefault(theme => theme.Id == p.SelectedTheme);
                _themeInfo.SetText(selected?.Description ?? "");
                _spectrum.Visible = selected?.SupportsSpectrum == true;
                _previousTheme.Sensitive = _nextTheme.Sensitive = themes.Length > 1;
            }
            var page = _model.GetPage(p, snapshot);
            _pageInfo.SetText(page.Count > 1 ? $"Page {page.Index + 1} of {page.Count} {page.Title}".TrimEnd() : "");
            _previousPage.Sensitive = _nextPage.Sensitive = page.CanNavigate;
            _dark.Active = !p.Light;
            if (_settings is not null) { _settings.GtkApplicationPreferDarkTheme = _dark.Active; }
            _appearance.Sync(Appearances, p.Appearance.ToString(CultureInfo.InvariantCulture));
            var families = auxiliary.Fonts.Value?.Families ?? [];
            _fonts.Sync(families.Prepend(p.FontFamily).Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCulture)
                .Select(family => new PanelChoice(family, family)), p.FontFamily);
            _fontScale.SetValue(p.FontScale);
            _spectrum.Active = p.ShowSpectrum;
            _colorFilters.Active = p.ColorFiltersEnabled;
            _palette.Sensitive = !string.IsNullOrWhiteSpace(p.SelectedTheme);
            _filters[StudioColorControl.Saturation].SetValue(p.SaturationPercent);
            _filters[StudioColorControl.Hue].SetValue(p.HueDegrees);
            _filters[StudioColorControl.Brightness].SetValue(p.BrightnessPercent);
            _filters[StudioColorControl.Contrast].SetValue(p.ContrastPercent);
            foreach (var filter in _filters.Values) { filter.Sensitive = p.ColorFiltersEnabled; }
            var profiles = snapshot.Frame?.Profiles ?? [];
            var profileChoices = ProfileAuto.Concat(profiles.Where(profile => profile.Id != "auto"));
            _profiles.Sync(profileChoices, p.ProfileSelection);
            _profiles.Widget.Sensitive = profiles.Count > 0 && snapshot.CanSelectProfile;
            _refreshRate.Sync(Intervals, p.RefreshMilliseconds.ToString(CultureInfo.InvariantCulture));
            _quality.Sync(Qualities, p.JpegQuality);
            _cycle.Active = p.CycleThemes;
            foreach (var (key, check) in _screens) { check.Active = model.ScreenEnabled[key]; }
            ApplyPreview(snapshot, p);
            UpdateDiagnostics(snapshot, auxiliary);
            UpdateSensorDebug(auxiliary.SensorDebug);
            RequestWorkspaceData();
            _status.SetText(snapshot.Status);
            _notices.SetText(string.Join("\n", new[] { snapshot.PersistenceError, _model.PersistenceNotice, _previewFailure }
                .OfType<string>().Concat(catalog?.Notices ?? []).Concat(snapshot.Frame?.Notices ?? []).Concat(auxiliary.Notices).Distinct()));
            _notices.Visible = !string.IsNullOrEmpty(_notices.Label_);
        }
        finally { _projecting = false; }
    }

    /// <summary>Decodes only new frames and releases the previous native texture after swapping it out.</summary>
    private void ApplyPreview(StudioSnapshot snapshot, StudioPreferences preferences)
    {
        if (!_model.Workspace.ShowsPreview) { return; }
        var selectionChanged = _previewTheme != preferences.SelectedTheme || _previewPage != preferences.PageRevision;
        if (selectionChanged)
        {
            _previewTheme = preferences.SelectedTheme;
            _previewPage = preferences.PageRevision;
            _frameRevision = -1;
            _previewFailure = null;
            _preview.SetPaintable(null);
            _texture?.Dispose();
            _texture = null;
            _previewNotice.SetText("Loading preview…");
            _previewNotice.Visible = true;
        }
        if (_frameRevision == snapshot.FrameRevision || snapshot.FrameRequestedThemeId != _previewTheme
            || snapshot.FramePageRevision != _previewPage)
        {
            return;
        }
        _frameRevision = snapshot.FrameRevision;
        _previewFailure = null;
        Gdk.Texture? next = null;
        try
        {
            if (snapshot.Frame is { FrameSuppressed: false, FrameJpeg.Length: > 0 } frame)
            {
                using var data = GLib.Bytes.New(frame.FrameJpeg);
                next = Gdk.Texture.NewFromBytes(data);
            }
        }
        catch (GLib.GException error)
        {
            error.Dispose();
            _previewFailure = "The preview frame could not be decoded.";
        }
        _preview.SetPaintable(next);
        _texture?.Dispose();
        _texture = next;
        _previewNotice.SetText(next is null ? snapshot.Frame?.Status ?? "Loading preview…" : "");
        _previewNotice.Visible = next is null;
    }

    /// <summary>Advances within the selected catalog category.</summary>
    private void MoveTheme(int direction)
    {
        if (_session.Snapshot.Catalog is { } catalog) { _model.NavigateTheme(catalog, direction); }
    }

    /// <summary>Applies a widget command outside snapshot projection and schedules persistence.</summary>
    private void Change(Action edit)
    {
        if (_projecting) { return; }
        edit();
        _session.ScheduleSave();
        _session.Wake();
        Refresh();
    }

    private static Gtk.Box Column(int spacing) => Gtk.Box.New(Gtk.Orientation.Vertical, spacing);
    private static Gtk.Box Row(int spacing) => Gtk.Box.New(Gtk.Orientation.Horizontal, spacing);

    private static Gtk.Label Text(string text)
    {
        var label = Gtk.Label.New(text);
        label.Xalign = 0;
        label.Wrap = true;
        return label;
    }

    private static Gtk.Label Heading(string text)
    {
        var label = Text(text);
        label.AddCssClass("heading");
        return label;
    }

    private static Gtk.Button Button(string label, Action action)
    {
        var button = Gtk.Button.NewWithLabel(label);
        button.OnClicked += (_, _) => action();
        return button;
    }

    private static void AddSetting(Gtk.Box parent, string name, Gtk.Widget control)
    {
        var row = Row(12);
        var label = Text(name);
        label.SetSizeRequest(150, -1);
        label.SetMnemonicWidget(control);
        row.Append(label);
        control.Hexpand = true;
        row.Append(control);
        parent.Append(row);
    }

    private static Gtk.ScrolledWindow Scroll(Gtk.Widget child)
    {
        var scroll = Gtk.ScrolledWindow.New();
        scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroll.Child = child;
        return scroll;
    }

    /// <summary>Maps native selection indices to stable identifiers and keeps the GTK model detached from preferences.</summary>
    private sealed class ChoicePicker
    {
        private PanelChoice[] _choices = [];
        private bool _updating;

        public ChoicePicker()
        {
            Widget = Gtk.DropDown.NewFromStrings([]);
            Gtk.DropDown.SelectedPropertyDefinition.Notify(Widget, (_, _) =>
            {
                if (!_updating && Widget.Selected < _choices.Length) { Changed?.Invoke(_choices[Widget.Selected].Id); }
            });
        }

        public Gtk.DropDown Widget { get; }
        public event Action<string>? Changed;

        public void Sync(IEnumerable<PanelChoice> choices, string selected)
        {
            var next = choices as PanelChoice[] ?? choices.ToArray();
            _updating = true;
            try
            {
                if (!_choices.SequenceEqual(next))
                {
                    _choices = next;
                    Widget.Model = Gtk.StringList.New(_choices.Select(choice => choice.Name).ToArray());
                }
                var index = Array.FindIndex(_choices, choice => choice.Id == selected);
                Widget.Selected = index < 0 ? uint.MaxValue : (uint)index;
            }
            finally { _updating = false; }
        }

        public void UseFamilyTypeface()
        {
            Widget.Factory = FontFactory();
            Widget.ListFactory = FontFactory();
        }

        private static Gtk.SignalListItemFactory FontFactory()
        {
            var factory = Gtk.SignalListItemFactory.New();
            factory.OnSetup += (_, args) =>
            {
                if (args.Object is Gtk.ListItem item) { item.Child = Text(""); }
            };
            factory.OnBind += (_, args) =>
            {
                if (args.Object is not Gtk.ListItem { Child: Gtk.Label label, Item: Gtk.StringObject family }) { return; }
                var name = family.String ?? "";
                label.SetText(name);
                using var font = Pango.FontDescription.New();
                font.SetFamily(name);
                using var attributes = Pango.AttrList.New();
                attributes.Insert(Pango.AttrFontDesc.New(font));
                label.SetAttributes(attributes);
            };
            return factory;
        }
    }
}
