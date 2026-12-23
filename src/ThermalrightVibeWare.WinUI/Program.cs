/* VBWR B
 * Project: Thermalright VibeWare
 * File: Program.cs
 * Purpose: Starts the Windows studio and applies the existing setup and safety requirements.
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 * Modified with AI: OpenAI Codex; WinUI desktop host implementation; 2026-12-02.
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 * VBWR E */

using System.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using ThermalrightVibeWare.Core;
using ThermalrightVibeWare.Studio;

namespace ThermalrightVibeWare.WinUI;

/// <summary>Owns the process-wide lifetime of one Windows studio.</summary>
internal static class Program
{
    /// <summary>Handles guarded relaunches, then starts the native single-instance studio.</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        DiagnosticLog.Initialization("studio.start");
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
            DiagnosticLog.Initialization("studio.unhandled", false, (eventArgs.ExceptionObject as Exception)?.GetType().Name);

        if (args.FirstOrDefault() == WindowsMemoryGuard.Argument) { return WindowsMemoryGuard.Run(args); }
        if (args.FirstOrDefault() == WindowsElevation.Argument)
        {
            if (!WindowsElevation.WaitForPreviousStudio(args)) { return 2; }
            args = args[3..];
        }
        if (args.Any(argument => argument is not "--start-minimized" and not "--restore-last-session"))
        {
            Console.Error.WriteLine("Usage: ThermalrightVibeWare.exe [--start-minimized] [--restore-last-session]");
            return 2;
        }

        var requestedTrayStart = args.Length != 0;
        if (WindowsSetupGate.IsInstalling())
        {
            if (!requestedTrayStart) { WindowsSetupGate.ShowBusy(); }
            return 3;
        }
        // Run the elevation handoff before creating named objects or any UI and engine resources.
        if (WindowsElevation.StartAdministrator(args)) { return 0; }

        using var reporting = new Tools.Widgets.WidgetErrorReporting("thermalright");
        try
        {
            return RunStudio(requestedTrayStart, reporting);
        }
        catch (Exception error)
        {
            reporting.CaptureFatal("studio.startup", error);
            DiagnosticLog.Initialization("studio.failed", false, error.GetType().Name);
            WindowsStudioWindow.ShowStartupError();
            return 1;
        }
    }

    /// <summary>Creates the guard before the dispatcher and keeps it alive through teardown.</summary>
    private static int RunStudio(bool requestedTrayStart, Tools.Widgets.WidgetErrorReporting reporting)
    {
        SingleInstanceService instance;
        try { instance = new SingleInstanceService(); }
        catch (UnauthorizedAccessException)
        {
            WindowsElevation.ShowSessionUnavailable();
            return 1;
        }
        using var instanceLifetime = instance;
        if (!instance.IsPrimary)
        {
            if (!requestedTrayStart) { instance.RequestActivation(); }
            return 0;
        }

        DiagnosticLog.Initialization("studio.primary");
        using var memoryGuard = StartMemoryGuard();
        if (memoryGuard is null) { return 1; }
        using var client = new StdioPanelClient(DiagnosticLog.Initialization);
        using var session = new StudioSession(client,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ThermalrightVibeWare", "presentation.json"), restoreLastSession: true);
        DiagnosticLog.Initialization("studio.session");

        WinRT.ComWrappersSupport.InitializeComWrappers();
        App? application = null;
        Application.Start(_ =>
        {
            var queue = DispatcherQueue.GetForCurrentThread();
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(queue));
            application = new App(session, instance, memoryGuard, reporting);
        });
        return application?.ExitCode ?? 1;
    }

    /// <summary>Fails closed when the guard cannot supervise the studio process tree.</summary>
    private static WindowsMemoryGuard.Session? StartMemoryGuard()
    {
        try { return WindowsMemoryGuard.Start(); }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidOperationException or OperationCanceledException)
        {
            DiagnosticLog.Initialization("studio.memoryGuard", false, error.GetType().Name);
            WindowsMemoryGuard.ShowUnavailable();
            return null;
        }
    }
}
