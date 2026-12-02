using System.IO;

namespace CaptainStorage.App.Services;

/// <summary>
/// The program log: one text file per day in the program's own folder (logs\captain-yyyy-MM-dd.log), kept for 7 days.
/// It holds what the program did and every error, so a problem can be found later. It never holds personal data: no file names, and
/// the user folder, user name and PC name are replaced before a line is written. Nothing is sent anywhere.
/// </summary>
public static class Log
{
    public static string Folder { get; } = Path.Combine(AppData.Folder, "logs");

    private const int KeepDays = 7;
    private static readonly object Lock = new();

    private static readonly (string Value, string Mark)[] Private = new[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%"),
            (Environment.UserName, "<user>"),
            (Environment.MachineName, "<pc>"),
        }
        .Where(p => p.Item1.Length >= 3)
        .OrderByDescending(p => p.Item1.Length)
        .ToArray();

    private static string TodayFile => Path.Combine(Folder, $"captain-{DateTime.Now:yyyy-MM-dd}.log");

    public static void Info(string area, string message) => Write("INFO ", area, message);

    public static void Warn(string area, string message) => Write("WARN ", area, message);

    /// <summary>Logs the error type and where it happened. The message is left out: it can hold a file name.</summary>
    public static void Error(string area, Exception ex)
    {
        var text = new System.Text.StringBuilder();
        for (var e = ex; e is not null; e = e.InnerException)
            text.Append(e.GetType().FullName).Append('\n').Append(e.StackTrace).Append('\n');
        Write("ERROR", area, text.ToString());
    }

    /// <summary>Removes the user folder, user name and PC name from a text.</summary>
    public static string Clean(string text)
    {
        foreach (var (value, mark) in Private)
            text = text.Replace(value, mark, StringComparison.OrdinalIgnoreCase);
        return text;
    }

    private static void Write(string level, string area, string message)
    {
        try
        {
            var line = $"{DateTime.Now:HH:mm:ss.fff} {level} [{area}] {Clean(message)}{Environment.NewLine}";
            lock (Lock)
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(TodayFile, line);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* a log must never break the program */ }
    }

    /// <summary>Deletes log files older than 7 days. Called once at start.</summary>
    public static void CleanUpOldFiles()
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var file in Directory.GetFiles(Folder, "captain-*.log"))
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeepDays)) File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The newest log file, or null.</summary>
    public static string? Newest()
    {
        try
        {
            return Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "captain-*.log").OrderByDescending(f => f, StringComparer.Ordinal).FirstOrDefault()
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
