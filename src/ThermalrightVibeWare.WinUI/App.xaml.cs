/* VBWR B
 * Project: Thermalright VibeWare
 * File: App.xaml.cs
 * Purpose: Binds the Windows application lifetime to the studio window and session.
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 * Modified with AI: OpenAI Codex; WinUI desktop host implementation; 2026-12-02.
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 * VBWR E */

using Microsoft.UI.Xaml;
using ThermalrightVibeWare.Core;
using ThermalrightVibeWare.Studio;

namespace ThermalrightVibeWare.WinUI;

/// <summary>Creates the single studio window on the WinUI dispatcher.</summary>
public partial class App : Application
{
    private readonly StudioSession _session;
    private readonly SingleInstanceService _instance;
    private readonly WindowsMemoryGuard.Session _memoryGuard;
    private readonly Tools.Widgets.WidgetErrorReporting _reporting;
    private WindowsStudioWindow? _studio;

    internal int ExitCode { get; private set; }

    /// <summary>Initializes the native WinUI resources and retains the running session.</summary>
    internal App(StudioSession session, SingleInstanceService instance, WindowsMemoryGuard.Session memoryGuard,
        Tools.Widgets.WidgetErrorReporting reporting)
    {
        _session = session;
        _instance = instance;
        _memoryGuard = memoryGuard;
        _reporting = reporting;
        InitializeComponent();
        UnhandledException += (_, args) =>
        {
            DiagnosticLog.Initialization("studio.winui.unhandled", false, args.Exception?.GetType().Name);
            if (!args.Handled && args.Exception is { } error) _reporting.CaptureFatal("studio.winui.unhandled", error);
        };
    }

    /// <summary>Sets up Windows integration and starts the first-run or tray experience.</summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _studio = new WindowsStudioWindow(_session, _instance, _memoryGuard);
            _studio.Start();
        }
        catch (Exception error)
        {
            ExitCode = 1;
            _reporting.CaptureFatal("studio.winui.launch", error);
            DiagnosticLog.Initialization("studio.winui.launch", false, error.GetType().Name);
            WindowsStudioWindow.ShowStartupError();
            Exit();
        }
    }
}
