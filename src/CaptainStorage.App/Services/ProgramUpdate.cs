using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using CaptainStorage.Core;

namespace CaptainStorage.App.Services;

/// <summary>A message for the user when the program cannot update itself.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The newest release, as the relay reports it.</summary>
public sealed record ProgramRelease(string Version, string? Sha256, long? Size);

/// <summary>
/// Newer program versions through the family relay (/app/captain-storage/version, /download, /releases).
/// Only after the user's yes: download, SHA-256 check, swap the .exe, start the new copy. The new copy closes the
/// old one (ground rule 14). Nothing about the PC is sent.
/// </summary>
public static class ProgramUpdate
{
    public const string UpdatedArgument = "--updated";
    private const string OldSuffix = ".old";
    private const string TempSuffix = ".update";

    private static string Route => $"{Relay.BaseUrl}/app/{Relay.AppName}";

    public static bool JustUpdated => Environment.GetCommandLineArgs().Contains(UpdatedArgument, StringComparer.OrdinalIgnoreCase);

    public static string DownloadPageUrl => Route + "/releases";

    /// <summary>The newest release, or null when there is none yet. Throws <see cref="UpdateException"/> when the relay cannot be reached.</summary>
    public static async Task<ProgramRelease?> CheckAsync()
    {
        if (Network.WhyOffline is { } why) throw new UpdateException(why);
        string json;
        try
        {
            using var response = await Relay.Http.GetAsync(Route + "/version");
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode) throw new UpdateException("The relay had a problem. Try again later.");
            json = await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new UpdateException("The relay did not answer. Check your internet connection and try again.", ex);
        }
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var version = root.GetProperty("version").GetString() ?? throw new InvalidDataException();
            var sha = root.TryGetProperty("sha256", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()!.ToLowerInvariant() : null;
            long? size = root.TryGetProperty("size", out var z) && z.ValueKind == JsonValueKind.Number ? z.GetInt64() : null;
            return new ProgramRelease(version, sha, size);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            throw new UpdateException("The relay sent a damaged answer. Try again later.", ex);
        }
    }

    public static bool IsNewer(ProgramRelease release) => Versions.IsNewer(release.Version, AppData.Version);

    public static void OpenDownloadPage() => Process.Start(new ProcessStartInfo(DownloadPageUrl) { UseShellExecute = true });

    /// <summary>Downloads, checks and installs the release, then starts the new copy. Throws <see cref="UpdateException"/>; then nothing is changed.</summary>
    public static async Task InstallAsync(ProgramRelease release)
    {
        var exe = Environment.ProcessPath ?? throw new UpdateException("The program cannot find its own file, so it cannot replace it.");
        var dir = Path.GetDirectoryName(exe)!;
        if (release.Sha256 is null)
            throw new UpdateException("The relay gave no checksum for this version, so the download cannot be checked. A file that cannot be checked is never installed.");
        if (!CanWrite(dir))
            throw new UpdateException($"Captain Storage is in a folder that Windows protects ({dir}). Move CaptainStorage.exe to your Desktop or Documents and try again, or use the download page.");

        var temp = exe + TempSuffix;
        try { await DownloadAsync(temp, release); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException(ex is TaskCanceledException
                ? "The download took too long and stopped. Check your internet connection and try again."
                : "The new version did not download. Check your internet connection and try again.", ex);
        }

        // Windows does not let a running program overwrite itself, but it can rename it.
        var old = exe + OldSuffix;
        try
        {
            TryDelete(old);
            File.Move(exe, old);
            try { File.Move(temp, exe); }
            catch { File.Move(old, exe); throw; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException("The program file could not be replaced. Close other copies of Captain Storage and try again, or use the download page.", ex);
        }
        Log.Info("update", $"Version {release.Version} installed; starting the new copy");
        Process.Start(new ProcessStartInfo(exe, UpdatedArgument) { UseShellExecute = true, WorkingDirectory = dir });
    }

    private static async Task DownloadAsync(string temp, ProgramRelease release)
    {
        if (Network.WhyOffline is { } why) throw new UpdateException(why);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("CaptainStorage/" + AppData.Version.Split('-')[0]);
        using var response = await http.GetAsync(Route + "/download", HttpCompletionOption.ResponseHeadersRead);
        if (!response.IsSuccessStatusCode)
            throw new UpdateException("The relay has no download for this version yet. Try again later, or use the download page.");
        await using (var input = await response.Content.ReadAsStreamAsync())
        await using (var output = File.Create(temp))
        using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read));
                sha.AppendData(buffer, 0, read);
            }
            if (Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant() != release.Sha256)
            {
                output.Close();
                TryDelete(temp);
                throw new UpdateException("The download did not pass the check (wrong checksum). It was deleted and nothing was changed.");
            }
        }
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            using (File.Create(Path.Combine(dir, ".captain-write-test"), 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// In the new copy after an update: closes the old copy (it runs from the renamed .old file; ground rule 14),
    /// then removes the two files that the update itself made (the old copy and an unfinished download).
    /// </summary>
    public static void CleanUpAfterUpdate()
    {
        if (Environment.ProcessPath is not { } exe) return;
        _ = Task.Run(async () =>
        {
            CloseOldCopy(exe + OldSuffix);
            for (var i = 0; i < 10 && (File.Exists(exe + OldSuffix) || File.Exists(exe + TempSuffix)); i++)
            {
                TryDelete(exe + OldSuffix);
                TryDelete(exe + TempSuffix);
                await Task.Delay(1000);
            }
        });
    }

    private static void CloseOldCopy(string oldExe)
    {
        var me = Environment.ProcessId;
        // A renamed program keeps its process name, so the old copy has the same name as this one.
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath!)))
        {
            using (p)
            {
                try
                {
                    if (p.Id == me || !string.Equals(p.MainModule?.FileName, oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                    Log.Info("update", "Closing the old version");
                    p.CloseMainWindow();
                    if (!p.WaitForExit(4000)) p.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    Log.Warn("update", "Could not close the old version: " + ex.GetType().Name);
                }
            }
        }
    }
}
