namespace CaptainStorage.Core;

/// <summary>Bug reports and feature requests. The user sees the whole text and clicks Send; nothing goes out by itself.</summary>
public static class Reports
{
    /// <summary>The relay accepts at most 6000 characters. The log part gets what is left after the user's text.</summary>
    public const int MaxText = 6000;

    public const int MaxLogPart = 2500;

    /// <summary>The text that is sent. It holds only what the user can see in the box.</summary>
    public static string Build(string userText, string version, string windows, string? page, string? log)
    {
        var lines = new List<string>
        {
            userText.Trim(),
            "",
            $"Program: Captain Storage {version}",
            $"Windows: {windows}",
        };
        if (!string.IsNullOrWhiteSpace(page)) lines.Add($"Page: {page}");
        if (!string.IsNullOrWhiteSpace(log))
        {
            lines.Add("");
            lines.Add("Log (last lines):");
            lines.Add(LogTail(log, MaxLogPart));
        }
        var text = string.Join("\n", lines);
        return text.Length <= MaxText ? text : text[..MaxText];
    }

    /// <summary>The end of a log, cut at a line start, at most <paramref name="max"/> characters.</summary>
    public static string LogTail(string log, int max)
    {
        log = log.Replace("\r\n", "\n").TrimEnd();
        if (log.Length <= max) return log;
        var tail = log[^max..];
        var firstBreak = tail.IndexOf('\n');
        return firstBreak >= 0 && firstBreak < tail.Length - 1 ? tail[(firstBreak + 1)..] : tail;
    }

    /// <summary>A short title for the inbox: the first line of the user's text.</summary>
    public static string Title(string userText)
    {
        var first = userText.Trim().Split('\n')[0].Trim();
        if (first.Length < 3) first = "No title";
        return first.Length <= 80 ? first : first[..77] + "...";
    }

    /// <summary>Send is allowed when the user wrote at least a few words.</summary>
    public static bool CanSend(string userText) => userText.Trim().Length >= 10;
}
