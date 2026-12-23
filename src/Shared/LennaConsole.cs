// SPDX-License-Identifier: MIT
/* VBWR B
 * Project: VibeKit
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 * Modified with AI: OpenAI Codex; terminal rendering at the creator's request.
 * Copyright (c) 2026 Umberto Giacobbi
 * VBWR E */

using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VibeKit.Terminal;

/// <summary>Reports whether the portrait was available from the selected local or download source.</summary>
internal enum LennaResult
{
    Displayed,
    InvalidLocalImage,
    DownloadUnavailable
}

/// <summary>Loads and renders the 78 × 78 RGB calibration portrait in terminal cells.</summary>
internal static class LennaConsole
{
    private const int Side = 78;
    private const int PixelBytes = Side * Side * 3;
    private const int DownloadBytes = 17298;
    private const int Columns = 39;
    private const int Rows = 20;
    private const string Shades = " .:-=+*#%@";
    private const string SourceUrl = "https://raw.githubusercontent.com/umbertotechnopreneur/HelpMe/529948d120bebe5ef8b0810fbce7242f275ac4a4/assets/lenna.rgb.gz";
    private const string SourceSha256 = "52252CAC30B1750AF07EB1A5D9DF0CB8F692C15B2877433E56BFD44F9444F35F";

    /// <summary>Gets the shared user data path, or the explicit path supplied by the caller.</summary>
    internal static string AssetPath
    {
        get
        {
            var explicitPath = Environment.GetEnvironmentVariable("VIBEKIT_LENNA_FILE");
            if (!string.IsNullOrWhiteSpace(explicitPath)) return explicitPath;

            var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            return Path.Combine(localData, "VibeKit", "lenna.rgb");
        }
    }

    /// <summary>Prints the portrait, returning a failure code and an explanation when it cannot be read.</summary>
    internal static int Run()
    {
        var result = WriteAsync().GetAwaiter().GetResult();
        if (result == LennaResult.Displayed) return 0;

        Console.Error.WriteLine(result == LennaResult.InvalidLocalImage
            ? $"Could not read the local 78 × 78 RGB Lenna image from '{AssetPath}'."
            : "Could not download Lenna from GitHub. Check your internet connection and try --lenna again.");
        return 1;
    }

    /// <summary>Displays the local portrait, retrieving it once from the archived HelpMe source when needed.</summary>
    internal static async Task<LennaResult> WriteAsync(CancellationToken cancellationToken = default)
    {
        var path = AssetPath;
        var pixels = ReadLocalImage(path);
        if (pixels is null)
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VIBEKIT_LENNA_FILE")))
                return LennaResult.InvalidLocalImage;

            try
            {
                pixels = await DownloadImageAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException ||
                error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return LennaResult.DownloadUnavailable;
            }

            SaveCache(path, pixels);
        }

        Render(pixels);
        return LennaResult.Displayed;
    }

    /// <summary>Reads exactly one raw RGB portrait without allocating based on the file's size.</summary>
    private static byte[]? ReadLocalImage(string path)
    {
        try
        {
            using var image = File.OpenRead(path);
            if (image.Length != PixelBytes) return null;

            var pixels = new byte[PixelBytes];
            image.ReadExactly(pixels);
            return image.ReadByte() == -1 ? pixels : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Fetches and verifies the bounded historical gzip before decoding the portrait.</summary>
    private static async Task<byte[]> DownloadImageAsync(CancellationToken cancellationToken)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = DownloadBytes
        };
        var compressed = await client.GetByteArrayAsync(SourceUrl, cancellationToken).ConfigureAwait(false);
        if (compressed.Length != DownloadBytes || Convert.ToHexString(SHA256.HashData(compressed)) != SourceSha256)
            throw new InvalidDataException("The downloaded Lenna image does not match the archived asset.");

        using var image = new GZipStream(new MemoryStream(compressed, writable: false), CompressionMode.Decompress);
        var pixels = new byte[PixelBytes];
        image.ReadExactly(pixels);
        if (image.ReadByte() != -1) throw new InvalidDataException("The decoded Lenna image has the wrong size.");
        return pixels;
    }

    /// <summary>Publishes a complete cache file so other CLI processes never read partial pixels.</summary>
    private static void SaveCache(string path, byte[] pixels)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var output = new FileStream(temporary, FileMode.CreateNew))
                output.Write(pixels);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // An unavailable cache does not prevent this invocation from displaying the image.
            try { File.Delete(temporary); }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Writes a single color or ASCII portrait without clearing terminal scrollback.</summary>
    private static void Render(ReadOnlySpan<byte> pixels)
    {
        var color = !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null
            && Environment.GetEnvironmentVariable("TERM") != "dumb";
        var output = new StringBuilder().AppendLine("Lenna");

        for (var y = 0; y < Rows; y++)
        {
            var sourceY = (2 * y + 1) * Side / (2 * Rows);
            for (var x = 0; x < Columns; x++)
            {
                var sourceX = (2 * x + 1) * Side / (2 * Columns);
                var offset = (sourceY * Side + sourceX) * 3;
                var red = pixels[offset];
                var green = pixels[offset + 1];
                var blue = pixels[offset + 2];
                if (color)
                    output.Append(CultureInfo.InvariantCulture, $"\u001b[48;2;{red};{green};{blue}m ");
                else
                    output.Append(Shades[(red * 299 + green * 587 + blue * 114) * (Shades.Length - 1) / 255_000]);
            }

            if (color) output.Append("\u001b[0m");
            output.AppendLine();
        }

        Console.Write(output.ToString());
    }
}
