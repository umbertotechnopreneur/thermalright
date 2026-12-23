/* VBWR B
 *
 * Project: Thermalright VibeWare
 * Repository: https://github.com/umbertotechnopreneur/thermalright
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 *
 * File: Program.cs
 * Purpose: Owns the native GTK application, engine lifetime, and background safeguards.
 *
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 *
 * Modified with AI: OpenAI Codex; GTK desktop host implementation; 2026-12-02.
 * Human guidance: Umberto Giacobbi; native Linux migration and shared runtime.
 *
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 *
 * VBWR E */

using ThermalrightVibeWare.Core;
using ThermalrightVibeWare.Studio;
using VibeWare.MemoryProtection;

namespace ThermalrightVibeWare.GtkDesktop;

/// <summary>Runs the GTK studio on its native main context without launching an engine for remote activations.</summary>
internal sealed class Program(Gtk.Application application) : IDisposable
{
    internal const string IconName = "thermalright-vibeware";
    internal const string Title = "TermalRight VibeWare";
    private const string ApplicationId = "biz.umbertogiacobbi.ThermalrightVibeWare";
    private static readonly string DataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ThermalrightVibeWare");

    private StudioWindow? _studio;
    private StudioSession? _session;
    private StdioPanelClient? _client;
    private ProcessMemoryWatchdog? _watchdog;
    private LinuxTrayService? _tray;
    private uint _visibility;
    private bool _closing;
    private bool _exiting;
    private int _launchFailure;
    private readonly Tools.Widgets.WidgetErrorReporting _reporting = new Tools.Widgets.WidgetErrorReporting("thermalright");

    /// <summary>Registers the application with the current desktop session and runs GTK until shutdown.</summary>
    private static int Main(string[] args)
    {
        if (args.Length != 0)
        {
            Console.Error.WriteLine("Usage: ThermalrightVibeWare");
            return 2;
        }

        DiagnosticLog.Initialization("studio.start");
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
            DiagnosticLog.Initialization("studio.unhandled", false, (eventArgs.ExceptionObject as Exception)?.GetType().Name);

        using var application = Gtk.Application.New(ApplicationId, Gio.ApplicationFlags.FlagsNone);
        using var launcher = new Program(application);
        application.OnActivate += (_, _) => launcher.Activate();
        using var reporting = launcher._reporting;
        var status = application.RunWithSynchronizationContext(null);
        return status == 0 ? launcher._launchFailure : status;
    }

    /// <summary>Presents the existing studio or starts its guarded session on the primary GTK activation.</summary>
    private void Activate()
    {
        if (_exiting) { return; }
        if (_studio is not null)
        {
            _studio.Window.Present();
            UpdatePreviewVisibility();
            return;
        }

        try
        {
            DiagnosticLog.Initialization("studio.primary");
            _watchdog = new ProcessMemoryWatchdog(Title, Path.Combine(DataPath, "logs"),
                2_000_000_000, () => Dispatch(Quit), stopDescendants: true);
            _client = new StdioPanelClient(DiagnosticLog.Initialization);
            _session = new StudioSession(_client, Path.Combine(DataPath, "presentation.json"));
            _studio = new StudioWindow(application, _session);
            _studio.Window.SetDefaultSize(1400, 940);
            Gtk.IconTheme.GetForDisplay(_studio.Window.GetDisplay()).AddSearchPath(Path.Combine(AppContext.BaseDirectory, "Assets"));
            _studio.Window.SetIconName(IconName);
            _studio.Window.OnCloseRequest += (_, _) =>
            {
                if (_exiting) { return false; }
                _ = ConfirmCloseAsync();
                return true;
            };
            _studio.Window.OnMap += (_, _) => UpdatePreviewVisibility();
            _studio.Window.OnUnmap += (_, _) =>
            {
                if (_session is not null) { _session.PreviewVisible = false; }
            };
            _studio.Window.Present();
            UpdatePreviewVisibility();

            // The compositor can minimize a mapped window without changing its GTK visibility.
            _visibility = GLib.Functions.TimeoutAdd(0, 250, () =>
            {
                if (_exiting) { return false; }
                UpdatePreviewVisibility();
                return true;
            });

            _tray = LinuxTrayService.TryCreate(application.GetDbusConnection(), Show, Quit, ShowAbout,
                OnTrayAvailabilityChanged);
            _studio.SetTrayAvailable(_tray?.Available == true);
            _session.CompleteFirstRun();
            ShowStartupNotification();
            DiagnosticLog.Initialization("studio.window");
        }
        catch (Exception error)
        {
            _reporting.CaptureFatal("studio.activate", error);
            DiagnosticLog.Initialization("studio.window", false, error.GetType().Name);
            Console.Error.WriteLine($"{Title}: {error.Message}");
            _launchFailure = 1;
            Quit();
        }
    }

    /// <summary>Updates rendering demand from native window mapping and compositor state.</summary>
    private void UpdatePreviewVisibility()
    {
        if (_studio is null || _session is null) { return; }
        var window = _studio.Window;
        var minimized = ((Gtk.Native)window).GetSurface() is Gdk.Toplevel toplevel
            && (toplevel.GetState() & Gdk.ToplevelState.Minimized) != 0;
        var visible = !_exiting && window.GetMapped() && !minimized;
        _session.PreviewVisible = visible;
        if (visible) { _studio.Refresh(); }
    }

    /// <summary>Offers background operation only while the desktop can restore the hidden studio.</summary>
    private async Task ConfirmCloseAsync()
    {
        if (_studio is null || _closing) { return; }
        _closing = true;
        try
        {
            var canHide = _tray?.Available == true;
            using var dialog = Gtk.AlertDialog.NewWithProperties([]);
            dialog.SetMessage($"Close {Title}?");
            dialog.SetModal(true);
            dialog.SetButtons(canHide ? ["Cancel", "Close app", "Minimize to tray"] : ["Cancel", "Close app"]);
            dialog.SetCancelButton(0);
            dialog.SetDefaultButton(0);
            var response = await dialog.ChooseAsync(_studio.Window);
            if (_exiting) { return; }
            if (response == 1) { Quit(); }
            if (response == 2 && _tray?.Available == true) { _studio.Window.SetVisible(false); }
        }
        catch (GLib.GException)
        {
            // GTK reports a dismissed or cancelled dialog through its error channel.
        }
        finally { _closing = false; }
    }

    /// <summary>Restores the window if the desktop tray becomes unavailable while it is hidden.</summary>
    private void OnTrayAvailabilityChanged(bool available)
    {
        if (_exiting || _studio is null) { return; }
        _studio.SetTrayAvailable(available);
        if (!available && !_studio.Window.GetVisible()) { Show(); }
    }

    /// <summary>Restores the existing window through the desktop compositor.</summary>
    private void Show()
    {
        if (!_exiting) { _studio?.Window.Present(); }
    }

    /// <summary>Restores the studio and opens its product information from the tray.</summary>
    private void ShowAbout()
    {
        if (_exiting) { return; }
        Show();
        _studio?.ShowAbout();
    }

    /// <summary>Publishes a best-effort startup notification using GIO's desktop integration.</summary>
    private void ShowStartupNotification()
    {
        if (application.GetDbusConnection() is null) { return; }
        try
        {
            using var notification = Gio.Notification.New(Title);
            using var icon = Gio.ThemedIcon.New(IconName);
            notification.SetBody("The display studio is ready.");
            notification.SetIcon(icon);
            application.SendNotification("studio-ready", notification);
        }
        catch (GLib.GException error)
        { Console.Error.WriteLine($"{Title} notification: {error.Message}"); }
    }

    /// <summary>Schedules an action from outside the GTK thread on the active GLib main context.</summary>
    private static void Dispatch(Action action) => GLib.Functions.IdleAdd(0, () =>
    {
        action();
        return false;
    });

    /// <summary>Stops native callbacks before ending the main loop.</summary>
    private void Quit()
    {
        if (_exiting) { return; }
        _exiting = true;
        if (_session is not null) { _session.PreviewVisible = false; }
        if (_visibility != 0)
        {
            GLib.Source.Remove(_visibility);
            _visibility = 0;
        }
        _tray?.Dispose();
        _tray = null;
        _studio?.Window.Destroy();
        application.Quit();
    }

    /// <summary>Saves settings and ends the primary engine before releasing the process safeguard.</summary>
    public void Dispose()
    {
        Quit();
        try { _session?.Dispose(); }
        finally
        {
            try { _client?.Dispose(); }
            finally { _watchdog?.Dispose(); }
        }
    }
}
