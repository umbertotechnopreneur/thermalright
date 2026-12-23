/* VBWR B
 *
 * Project: Thermalright VibeWare
 * Repository: https://github.com/umbertotechnopreneur/thermalright
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 *
 * File: DiagnosticLog.cs
 * Purpose: Writes bounded local diagnostics without private request payloads.
 *
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 *
 * Modified with AI: OpenAI Codex; source documentation and organization; 2026-10-27.
 * Human guidance: Umberto Giacobbi; maintainability and standard file headers.
 *
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 *
 * VBWR E */

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ThermalrightVibeWare.Contracts;
using Tools.Widgets;

namespace ThermalrightVibeWare.Core;

/// <summary>Bounded local diagnostics, enabled by default. Never writes protocol bodies or exception messages.</summary>
public static class DiagnosticLog
{
    private const long MaximumBytes = 512 * 1024;
    private static readonly object Sync = new();
    private static readonly string DirectoryPath = OperatingSystem.IsLinux() ? LinuxDiagnosticFiles.GetDirectoryPath()
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ThermalrightVibeWare", "logs");
    public static string LogPath { get; } = DirectoryPath.Length == 0 ? "" : Path.Combine(DirectoryPath, "engine.log");
    private static readonly string SettingsPath = DirectoryPath.Length == 0 ? "" : Path.Combine(DirectoryPath, "diagnostics.json");
    public const string SupportAppId = "ThermalrightVibeWare";
    private static readonly Lazy<Serilog.Core.Logger> SupportLogger = new(CreateSupportLogger);
    private static bool enabled;
    private static bool initialized;

    /// <summary>Reads whether local diagnostic logging is enabled and its file location.</summary>
    public static DiagnosticsStatus Status()
    {
        lock (Sync) { return new(IsEnabledLocked(), LogPath); }
    }

    /// <summary>Persists whether local diagnostic logging is enabled.</summary>
    /// <param name="value">Whether local diagnostic logging should be enabled.</param>
    public static DiagnosticsStatus SetEnabled(bool value)
    {
        lock (Sync)
        {
            if (OperatingSystem.IsLinux())
            {
                using var files = LinuxDiagnosticFiles.Open(DirectoryPath);
                files.SetEnabled(value);
                enabled = value;
                initialized = true;
                return new(enabled, LogPath);
            }
            Directory.CreateDirectory(DirectoryPath);
            var temporary = Path.Combine(DirectoryPath, $"diagnostics.{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllText(temporary, value ? "{\"enabled\":true}\n" : "{\"enabled\":false}\n", new UTF8Encoding(false));
                File.Move(temporary, SettingsPath, overwrite: true);
            }
            finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
            enabled = value;
            initialized = true;
            return new(enabled, LogPath);
        }
    }

    /// <summary>Opens the local diagnostic log through the Windows shell.</summary>
    public static bool Open()
    {
        if (!OperatingSystem.IsWindows())
        { throw new PlatformNotSupportedException("Opening the diagnostic log from the Linux engine is not implemented yet."); }
        if (!File.Exists(LogPath)) { return false; }
        var start = new ProcessStartInfo("notepad.exe") { UseShellExecute = false, CreateNoWindow = false };
        start.ArgumentList.Add(LogPath);
        return Process.Start(start) is not null;
    }

    /// <summary>Records an initialization stage without paths, arguments or private payloads.</summary>
    public static void Initialization(string stage, bool success = true, string? errorType = null)
    {
        var allowed = new HashSet<string> { "studio.start", "studio.primary", "studio.session", "studio.window", "studio.exit", "studio.unhandled",
            "engine.platform", "engine.payload", "engine.start", "engine.reply", "engine.request", "engine.initialize", "themes.discover" };
        if (!allowed.Contains(stage)) { return; }
        var type = KnownErrorTypes.Contains(errorType ?? "") ? errorType : errorType is null ? null : "Other";
        Write(new
        {
            atUtc = DateTimeOffset.UtcNow,
            kind = "initialization",
            stage,
            success,
            errorType = type,
            platform = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsLinux() ? "linux" : "unsupported",
            processId = Environment.ProcessId
        });
    }

    /// <summary>Records RPC timing and counters without request payloads.</summary>
    /// <param name="method">Allow-listed engine or worker method name.</param>
    /// <param name="milliseconds">Elapsed operation duration or native wait timeout in milliseconds.</param>
    /// <param name="success">Whether the operation completed successfully.</param>
    /// <param name="errorType">Exception type name only; no private request or theme payload.</param>
    /// <param name="submissionCount">Number of frames submitted to the active display session.</param>
    public static void Rpc(string method, long milliseconds, bool success, string? errorType, long submissionCount)
    {
        var name = KnownMethods.Contains(method) ? method : "unknown";
        var type = KnownErrorTypes.Contains(errorType ?? "") ? errorType : errorType is null ? null : "Other";
        Write(new
        {
            atUtc = DateTimeOffset.UtcNow,
            kind = "rpc",
            method = name,
            milliseconds = Math.Clamp(milliseconds, 0, 600_000),
            success,
            errorType = type,
            submissionCount = Math.Max(0, submissionCount)
        });
    }

    /// <summary>Records the theme failure type without private rendering inputs.</summary>
    /// <param name="errorType">Exception type name only; no private request or theme payload.</param>
    public static void ThemeRenderFailure(string? errorType)
    {
        var type = KnownErrorTypes.Contains(errorType ?? "") ? errorType : "Other";
        Write(new { atUtc = DateTimeOffset.UtcNow, kind = "theme.render", success = false, errorType = type });
    }

    /// <summary>Writes one bounded local diagnostic entry while holding the log lock.</summary>
    /// <typeparam name="T">Expected response or payload type used by this operation.</typeparam>
    /// <param name="entry">Structured diagnostic entry without private request payloads.</param>
    private static void Write<T>(T entry)
    {
        try
        {
            lock (Sync)
            {
                if (!IsEnabledLocked()) { return; }
                var line = JsonSerializer.Serialize(entry, PanelContract.Json) + "\n";
                var bytes = Encoding.UTF8.GetBytes(line);
                if (bytes.Length > 1024) { return; }
                if (OperatingSystem.IsLinux())
                {
                    using var files = LinuxDiagnosticFiles.Open(DirectoryPath);
                    files.Append(bytes, MaximumBytes);
                    return;
                }
                if (OperatingSystem.IsWindows())
                {
                    SupportLogger.Value.Information("{Diagnostic:l}", line.TrimEnd());
                }
                Directory.CreateDirectory(DirectoryPath);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length + bytes.Length > MaximumBytes)
                { File.Move(LogPath, LogPath + ".1", overwrite: true); }
                using var output = new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.Read);
                output.Write(bytes);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        { Console.Error.WriteLine($"TermalRight VibeWare: local diagnostic write unavailable ({error.GetType().Name})."); }
    }

    /// <summary>Creates the Windows support feed shared by the studio and engine.</summary>
    private static Serilog.Core.Logger CreateSupportLogger()
    {
        var logger = VibeWareDiagnostics.CreateLogger(SupportAppId);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => logger.Dispose();
        return logger;
    }

    /// <summary>Reads the cached logging preference while the caller owns the log lock.</summary>
    private static bool IsEnabledLocked()
    {
        if (initialized) { return enabled; }
        initialized = true;
        enabled = true;
        try
        {
            if (OperatingSystem.IsLinux())
            {
                using var files = LinuxDiagnosticFiles.Open(DirectoryPath);
                return enabled = files.ReadEnabled();
            }
            var file = new FileInfo(SettingsPath);
            if (!file.Exists) { return true; }
            if (file.Length > 256) { return enabled = false; }
            using var stream = file.OpenRead();
            using var settings = JsonDocument.Parse(stream);
            enabled = settings.RootElement.TryGetProperty("enabled", out var value) && value.ValueKind == JsonValueKind.True;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        { enabled = false; Console.Error.WriteLine($"TermalRight VibeWare: local diagnostic initialization unavailable ({error.GetType().Name})."); }
        return enabled;
    }

    private static readonly HashSet<string> KnownMethods = ["hello", "themes", "state", "present", "devices", "levels", "start", "stop", "media",
        "codex.status", "codex.prepare", "diagnostics.status", "diagnostics.set", "diagnostics.open", "sensors.driver.status", "sensors.driver.open"];
    private static readonly HashSet<string> KnownErrorTypes = ["ArgumentException", "InvalidOperationException", "IOException", "TimeoutException",
        "UnauthorizedAccessException", "FileNotFoundException", "JsonException", "OperationCanceledException", "Win32Exception", "PlatformNotSupportedException", "DllNotFoundException", "ApplicationException"];
}
