using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using CaptainStorage.Core;

namespace CaptainStorage.App.Services;

/// <summary>A message for the user when the program cannot update itself.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The newest release on GitHub: its version, the .exe download and the .exe checksum.</summary>
public sealed record ProgramRelease(string Version, string? Sha256, long? Size, string? DownloadUrl);

/// <summary>
/// Newer program versions from the GitHub Releases of the public code repository. Only after the user's yes:
/// download, SHA-256 check, swap the .exe, start the new copy. The new copy closes the old one (ground rule 14).
/// Only the request is sent: nothing about the PC, no file names.
/// </summary>
public static class ProgramUpdate
{
    public const string UpdatedArgument = "--updated";
    private const string OldSuffix = ".old";
    private const string TempSuffix = ".update";

    private const string Repository = "bronzekneecap70/captain-storage";
    private const string ExeName = "CaptainStorage.exe";
    private const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";

    public static bool JustUpdated => Environment.GetCommandLineArgs().Contains(UpdatedArgument, StringComparer.OrdinalIgnoreCase);

    public static string DownloadPageUrl => "https://github.com/" + Repository + "/releases/latest";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CaptainStorage/" + AppData.Version.Split('-')[0]);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    /// <summary>The newest release, or null when there is none yet. Throws <see cref="UpdateException"/> when GitHub cannot be reached.</summary>
    public static async Task<ProgramRelease?> CheckAsync()
    {
        if (Network.WhyOffline is { } why) throw new UpdateException(why);
        try
        {
            string json;
            using (var response = await Http.GetAsync(LatestApi))
            {
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
                if (!response.IsSuccessStatusCode)
                    throw new UpdateException("GitHub did not answer the update check. Try again later.");
                json = await response.Content.ReadAsStringAsync();
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var version = (root.GetProperty("tag_name").GetString() ?? throw new InvalidDataException()).TrimStart('v', 'V');
            JsonElement? exe = null, sum = null;
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString();
                if (string.Equals(name, ExeName, StringComparison.OrdinalIgnoreCase)) exe = asset;
                else if (string.Equals(name, ExeName + ".sha256", StringComparison.OrdinalIgnoreCase)) sum = asset;
            }
            if (exe is not { } e) return new ProgramRelease(version, null, null, null);

            // The checksum: GitHub's own digest of the file, or the .sha256 file of the release.
            string? sha = e.TryGetProperty("digest", out var d) && d.GetString() is { } digest && digest.StartsWith("sha256:", StringComparison.Ordinal)
                ? digest[7..].ToLowerInvariant()
                : null;
            if (sha is null && sum is { } s && s.GetProperty("browser_download_url").GetString() is { } sumUrl)
            {
                var text = await Http.GetStringAsync(sumUrl);
                var match = System.Text.RegularExpressions.Regex.Match(text.ToLowerInvariant(), "[0-9a-f]{64}");
                sha = match.Success ? match.Value : null;
            }
            long? size = e.TryGetProperty("size", out var z) && z.ValueKind == JsonValueKind.Number ? z.GetInt64() : null;
            return new ProgramRelease(version, sha, size, e.GetProperty("browser_download_url").GetString());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new UpdateException("GitHub did not answer. Check your internet connection and try again.", ex);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            throw new UpdateException("GitHub sent a damaged answer. Try again later.", ex);
        }
    }

    public static bool IsNewer(ProgramRelease release) => Versions.IsNewer(release.Version, AppData.Version);

    public static void OpenDownloadPage() => Process.Start(new ProcessStartInfo(DownloadPageUrl) { UseShellExecute = true });

    /// <summary>Downloads, checks and installs the release, then starts the new copy. Throws <see cref="UpdateException"/>; then nothing is changed.</summary>
    public static async Task InstallAsync(ProgramRelease release)
    {
        var exe = Environment.ProcessPath ?? throw new UpdateException("The program cannot find its own file, so it cannot replace it.");
        var dir = Path.GetDirectoryName(exe)!;
        if (release.DownloadUrl is null)
            throw new UpdateException("This version has no program file yet. Try again later, or use the download page.");
        if (release.Sha256 is null)
            throw new UpdateException("This version has no checksum, so the download cannot be checked. A file that cannot be checked is never installed. Use the download page.");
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
        using var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
        if (!response.IsSuccessStatusCode)
            throw new UpdateException("GitHub has no download for this version yet. Try again later, or use the download page.");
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
        var exe = Environment.ProcessPath!;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
        {
            using (p)
            {
                try
                {
                    // Windows may still report the path the old copy started from (before the rename), so both count.
                    var path = p.MainModule?.FileName;
                    if (p.Id == me || !(string.Equals(path, oldExe, StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(path, exe, StringComparison.OrdinalIgnoreCase))) continue;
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
