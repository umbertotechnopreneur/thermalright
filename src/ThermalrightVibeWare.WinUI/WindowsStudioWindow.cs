/* VBWR B
 * Project: Thermalright VibeWare
 * File: WindowsStudioWindow.cs
 * Purpose: Manages Windows tray, WinUI window state, diagnostics, and orderly shutdown.
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 * Modified with AI: OpenAI Codex; WinUI desktop host implementation; 2026-12-02.
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 * VBWR E */

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ThermalrightVibeWare.Core;
using ThermalrightVibeWare.Studio;
using Tools.Widgets;
using Windows.Graphics;

namespace ThermalrightVibeWare.WinUI;

/// <summary>Connects the WinUI window to the lifetime of a single Windows studio session.</summary>
internal sealed class WindowsStudioWindow
{
    private const string ProductName = "TermalRight VibeWare";
    private readonly StudioSession _session;
    private readonly SingleInstanceService _instance;
    private readonly WindowsMemoryGuard.Session _memoryGuard;
    private readonly MainWindow _window;
    private readonly DispatcherQueue _dispatcher;
    private readonly nint _windowHandle;
    private readonly TaskCompletionSource<bool> _windowReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WindowsTrayService? _tray;
    private WindowsSetupShutdown? _setupShutdown;
    private bool _closeChoiceOpen;
    private bool _restarting;
    private bool _exiting;
    private bool _closeCommitted;

    /// <summary>Creates the only WinUI window and binds its native lifecycle on the dispatcher.</summary>
    internal WindowsStudioWindow(StudioSession session, SingleInstanceService instance, WindowsMemoryGuard.Session memoryGuard)
    {
        _session = session;
        _instance = instance;
        _memoryGuard = memoryGuard;
        _window = new MainWindow(session) { PrepareDiagnostics = PrepareDiagnosticsAsync, DraftEmail = DraftEmailAsync };
        if (!WindowsElevation.IsAdministrator) { _window.RestartAsAdministrator = RestartAsAdministratorAsync; }
        _dispatcher = _window.DispatcherQueue;
        _windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(_window);
        _window.Ready += OnReady;
        _window.Activated += (_, _) => Queue(UpdatePreviewVisibility);
        _window.AppWindow.Changed += (_, _) => UpdatePreviewVisibility();
        _window.AppWindow.Closing += OnClosing;
        _window.Closed += (_, _) => OnClosed();
    }

    /// <summary>Advertises integration endpoints before deciding whether to show the first-run window.</summary>
    internal void Start()
    {
        PlaceWindow(initial: true);
        InitializeTray();
        InitializeSetupShutdown();
        _instance.Listen(Queue, ShowStudio);

        // The studio stays in the tray on later launches, provided the tray can reopen it.
        if (_session.Model.Preferences.IsFirstRun || _tray is not { Ready: true }) { ShowStudio(); }
        UpdatePreviewVisibility();
    }

    /// <summary>Posts native/setup callbacks to the WinUI dispatcher.</summary>
    private void Queue(Action action) => _dispatcher.TryEnqueue(() => action());

    /// <summary>Completes first run once the studio has loaded its content.</summary>
    private void OnReady()
    {
        _session.CompleteFirstRun();
        _windowReady.TrySetResult(true);
    }

    /// <summary>Registers the notification-area icon or leaves the main window visible.</summary>
    private void InitializeTray()
    {
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "thermalright-vibeware.ico");
        try
        {
            _window.AppWindow.SetIcon(icon);
            _tray = new WindowsTrayService(_windowHandle, icon, ShowStudio, RequestExit,
                showAbout: () => _ = ShowAboutAsync(),
                openManifesto: () => OpenWebsite("https://umbertogiacobbi.biz/vibeware/manifesto"),
                openWebsite: () => OpenWebsite("https://umbertogiacobbi.biz"),
                openGitHub: () => OpenWebsite("https://github.com/umbertotechnopreneur/thermalright"));
            _tray.VisibilityChanged += UpdatePreviewVisibility;
            _tray.Error += error => DiagnosticLog.Initialization("studio.tray.action", false, error.GetType().Name);
        }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidOperationException or COMException)
        {
            DiagnosticLog.Initialization("studio.tray", false, error.GetType().Name);
        }
    }

    /// <summary>Registers the running process for installer-requested shutdown.</summary>
    private void InitializeSetupShutdown()
    {
        try { _setupShutdown = new WindowsSetupShutdown(Queue, RequestExit); }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidOperationException
            or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            DiagnosticLog.Initialization("studio.setup.listener", false, error.GetType().Name);
        }
    }

    /// <summary>Shows the existing window and restores its normal size when coming from the tray.</summary>
    private void ShowStudio()
    {
        if (_exiting) { return; }
        if (_tray is { Ready: true } tray) { tray.ShowWindow(); }
        else if (_window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }
        if (_window.AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Maximized })
        {
            PlaceWindow(initial: false);
        }
        _window.Activate();
        UpdatePreviewVisibility();
    }

    /// <summary>Centers the window within the current monitor and fits its preferred first size to the work area.</summary>
    private void PlaceWindow(bool initial)
    {
        try
        {
            var appWindow = _window.AppWindow;
            var display = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
            if (display is null) { return; }
            var area = display.WorkArea;
            if (area.Width <= 0 || area.Height <= 0) { return; }
            var scale = Math.Clamp(GetDpiForWindow(_windowHandle) / 96d, 1, 3);
            var width = initial ? Math.Min((int)(1400 * scale), Math.Max(1, (int)(area.Width * 0.92))) : appWindow.Size.Width;
            var height = initial ? Math.Min((int)(940 * scale), Math.Max(1, (int)(area.Height * 0.92))) : appWindow.Size.Height;
            var bounds = new RectInt32(area.X + Math.Max(0, (area.Width - width) / 2),
                area.Y + Math.Max(0, (area.Height - height) / 2), width, height);
            appWindow.MoveAndResize(bounds, display);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException or COMException)
        {
            DiagnosticLog.Initialization("studio.window.placement", false, error.GetType().Name);
        }
    }

    /// <summary>Stops preview work while the window is hidden or minimized.</summary>
    private void UpdatePreviewVisibility() => _session.PreviewVisible = !_exiting &&
        _window.AppWindow.IsVisible && _window.AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };

    /// <summary>Intercepts the title-bar Close action until the user chooses what should happen.</summary>
    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closeCommitted) { return; }
        args.Cancel = true;
        if (!_exiting && !_closeChoiceOpen) { Queue(() => _ = ShowCloseChoiceAsync()); }
    }

    /// <summary>Offers to exit, minimize into the tray, or keep the studio open.</summary>
    private async Task ShowCloseChoiceAsync()
    {
        if (_exiting || _closeChoiceOpen) { return; }
        _closeChoiceOpen = true;
        try
        {
            if (!await _windowReady.Task || _exiting) { return; }
            bool canMinimize = _tray is { Ready: true };
            var dialog = new ContentDialog
            {
                Title = "Close Studio?",
                Content = new TextBlock
                {
                    Text = canMinimize
                        ? "Minimize to tray keeps your panel display running. Close app stops it."
                        : "Closing the app stops your panel display.",
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = "Close app",
                SecondaryButtonText = canMinimize ? "Minimize to tray" : string.Empty,
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };
            var decision = await _window.ShowDialogAsync(dialog);
            if (_exiting) { return; }
            if (decision == ContentDialogResult.Primary) { await ExitAsync(); }
            else if (decision == ContentDialogResult.Secondary)
            {
                _session.Save();
                _tray?.HideWindow();
            }
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or COMException)
        {
            DiagnosticLog.Initialization("studio.window.close", false, error.GetType().Name);
            _session.ViewModel.SetOperationNotice(StudioNoticeSource.Tray, "Could not change the window state. The studio is still open.");
        }
        finally { _closeChoiceOpen = false; }
    }

    /// <summary>Shows the studio before opening About from its native notification-area menu.</summary>
    private async Task ShowAboutAsync()
    {
        try
        {
            ShowStudio();
            if (await _windowReady.Task && !_exiting && !_closeChoiceOpen) { await _window.ShowAboutAsync(); }
        }
        catch (Exception error) when (error is InvalidOperationException or COMException)
        {
            DiagnosticLog.Initialization("studio.window.about", false, error.GetType().Name);
        }
    }

    /// <summary>Builds a bounded snapshot in memory without writing a file or contacting support.</summary>
    private static Task<VibeWareDiagnostics.SupportPreview> PrepareDiagnosticsAsync() =>
        Task.Run(() => VibeWareDiagnostics.PrepareSupportArchive(DiagnosticLog.SupportAppId));

    /// <summary>Opens a draft only for the ZIP the user chose to save.</summary>
    private static Task<string> DraftEmailAsync(string archive) => Task.Run(() =>
    {
        var result = VibeWareDiagnostics.OpenEmailDraft(ProductName, archive);
        if (result != SupportEmailResult.Completed)
        {
            try { VibeWareDiagnostics.RevealArchive(archive); }
            catch (Win32Exception) { }
        }
        return result switch
        {
            SupportEmailResult.Completed => $"Diagnostics ZIP saved to {archive}",
            SupportEmailResult.ManualAttachment => $"Attach this ZIP to the draft: {archive}",
            _ => $"No compatible email app was found. Diagnostics ZIP saved to {archive}"
        };
    });

    /// <summary>Asks the guard to start the elevated replacement before stopping the current session.</summary>
    private async Task RestartAsAdministratorAsync()
    {
        if (_restarting || _exiting) { return; }
        _restarting = true;
        try
        {
            _session.ViewModel.SetOperationNotice(StudioNoticeSource.Restart, null);
            _session.Save();
            if (await _memoryGuard.RestartAsAdministratorAsync()) { await ExitAsync(); }
            else { _session.ViewModel.SetOperationNotice(StudioNoticeSource.Restart, "Administrator restart canceled. The current session is still running."); }
        }
        catch (Exception error) when (error is IOException or Win32Exception or InvalidOperationException or OperationCanceledException)
        {
            _session.ViewModel.SetOperationNotice(StudioNoticeSource.Restart, "Could not reopen as administrator: " + error.Message);
        }
        finally { _restarting = false; }
    }

    /// <summary>Defers application shutdown so Win32 messages can leave their native callback first.</summary>
    private void RequestExit() => Queue(() => _ = ExitAsync());

    /// <summary>Drains the presentation session before closing the window and returning to Program cleanup.</summary>
    private async Task ExitAsync()
    {
        if (_exiting) { return; }
        _exiting = true;
        UpdatePreviewVisibility();
        try { await _session.ShutdownAsync(); }
        catch (Exception error) { DiagnosticLog.Initialization("studio.shutdown", false, error.GetType().Name); }
        finally
        {
            _closeCommitted = true;
            _tray?.Dispose();
            _window.Close();
        }
    }

    /// <summary>Releases native listeners when the single studio window closes.</summary>
    private void OnClosed()
    {
        _exiting = true;
        _session.PreviewVisible = false;
        _windowReady.TrySetResult(false);
        _setupShutdown?.Dispose();
        _tray?.Dispose();
    }

    /// <summary>Opens an explicitly selected site in the system browser.</summary>
    private static void OpenWebsite(string url)
    {
        using var browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    /// <summary>Reports a launch failure before a WinUI dialog can be created.</summary>
    internal static void ShowStartupError() => _ = MessageBox(0, $"{ProductName} could not start.", ProductName, 0x10);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBox(nint owner, string text, string caption, uint type);
}
