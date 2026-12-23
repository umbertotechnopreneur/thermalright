/* VBWR B
 * Project: Thermalright VibeWare
 * File: SharedPython.cs
 * Purpose: Locate the separately installed Python interpreter for application tools.
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 * VBWR E */

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Diagnostics;
using Microsoft.Win32;

namespace ThermalrightVibeWare.Core;

/// <summary>Resolves a shared Python interpreter without a PATH or bundled fallback.</summary>
public static class SharedPython
{
    private const string Download = "https://www.python.org/downloads/windows/";
    private const string WindowsRequirement = "Install shared CPython 3 for this application's architecture from " + Download;

    /// <summary>Returns the architecture required by the current engine's native wheels.</summary>
    public static string RuntimeArchitecture() => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => "x64",
        Architecture.Arm64 => "arm64",
        _ => throw new PlatformNotSupportedException("The theme runtime supports x64 and ARM64 processes only.")
    };

    /// <summary>
    /// Resolves a registered CPython 3 interpreter on Windows or the system interpreter on Linux.
    /// </summary>
    public static string Resolve()
    {
        if (OperatingSystem.IsLinux())
        {
            const string interpreter = "/usr/bin/python3";
            if (!File.Exists(interpreter))
            {
                throw new FileNotFoundException("The shared Python interpreter /usr/bin/python3 is missing. Install the Python version required by this package.");
            }
            return interpreter;
        }
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The theme runtime supports Windows and Linux only.");
        }

        var expectedArchitecture = RuntimeArchitecture();
        var configured = Environment.GetEnvironmentVariable("THERMALRIGHT_VIBEWARE_PYTHON");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (IsCompatibleWindowsExecutable(configured, expectedArchitecture))
            {
                return Path.GetFullPath(configured);
            }
            throw new IOException("THERMALRIGHT_VIBEWARE_PYTHON must name an existing, non-Store Python executable for " + expectedArchitecture + ". " + WindowsRequirement);
        }

        foreach (var candidate in RegisteredWindowsInterpreters())
        {
            if (IsCompatibleWindowsExecutable(candidate, expectedArchitecture))
            {
                return Path.GetFullPath(candidate);
            }
        }
        throw new FileNotFoundException("A registered CPython 3 interpreter for " + expectedArchitecture + " was not found. " + WindowsRequirement);
    }

    [SupportedOSPlatform("windows")]
    private static IEnumerable<string> RegisteredWindowsInterpreters()
    {
        // PEP 514 registrations can belong to the current user or the machine.
        // Read both registry views, but select only PythonCore 3 registrations;
        // PE inspection below chooses the wheel architecture rather than guessing it.
        var candidates = new List<string>();
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var core = root.OpenSubKey(@"Software\Python\PythonCore");
                    if (core is null) { continue; }
                    foreach (var tag in core.GetSubKeyNames().OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
                    {
                        using var registration = core.OpenSubKey(tag);
                        if (registration is null) { continue; }
                        var declaredVersion = registration.GetValue("SysVersion") as string;
                        if (!IsPython3Tag(tag, declaredVersion)) { continue; }
                        using var install = registration.OpenSubKey("InstallPath");
                        if (install is null) { continue; }
                        var executable = install.GetValue("ExecutablePath") as string;
                        if (string.IsNullOrWhiteSpace(executable) && install.GetValue(null) is string directory && !string.IsNullOrWhiteSpace(directory))
                        {
                            executable = Path.Combine(directory, "python.exe");
                        }
                        if (!string.IsNullOrWhiteSpace(executable)) { candidates.Add(executable); }
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
                {
                    // One inaccessible registry view must not prevent inspecting another.
                }
            }
        }
        return candidates.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsPython3Tag(string tag, string? declaredVersion)
    {
        if (!string.IsNullOrWhiteSpace(declaredVersion))
        {
            return declaredVersion == "3" || declaredVersion.StartsWith("3.", StringComparison.Ordinal);
        }
        return tag == "3" || tag.StartsWith("3.", StringComparison.OrdinalIgnoreCase) || tag.StartsWith("3-", StringComparison.OrdinalIgnoreCase);
    }

    [SupportedOSPlatform("windows")]
    private static bool IsCompatibleWindowsExecutable(string candidate, string expectedArchitecture)
    {
        try
        {
            if (!Path.IsPathFullyQualified(candidate) || !File.Exists(candidate)) { return false; }
            var fullPath = Path.GetFullPath(candidate);
            var appDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
            if (!string.Equals(Path.GetExtension(fullPath), ".exe", StringComparison.OrdinalIgnoreCase) ||
                fullPath.StartsWith(appDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                fullPath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(part => string.Equals(part, "WindowsApps", StringComparison.OrdinalIgnoreCase)) ||
                (File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) != 0)
            {
                return false;
            }
            var version = FileVersionInfo.GetVersionInfo(fullPath);
            if (version.FileMajorPart != 3) { return false; }

            // Inspect the PE COFF Machine field. The process architecture must match
            // the app's versioned native wheels even on an emulated ARM64 host.
            using var file = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new BinaryReader(file);
            if (file.Length < 64 || reader.ReadUInt16() != 0x5a4d) { return false; }
            file.Position = 0x3c;
            var peOffset = reader.ReadInt32();
            if (peOffset < 64 || peOffset > file.Length - 6) { return false; }
            file.Position = peOffset;
            if (reader.ReadUInt32() != 0x00004550) { return false; }
            var machine = reader.ReadUInt16();
            return expectedArchitecture == "x64" ? machine == 0x8664 : machine == 0xaa64;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
