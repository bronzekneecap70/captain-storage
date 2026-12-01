namespace CaptainStorage.Core.Tests;

public static class ReportsTests
{
    public static void ReportHoldsOnlyWhatTheUserSees()
    {
        var text = Reports.Build("The scan stops at 50 percent.", "0.1.0", "Windows 11", "Drive Space", null);
        Assert.True(text.StartsWith("The scan stops at 50 percent."), "user text first");
        Assert.True(text.Contains("Captain Storage 0.1.0") && text.Contains("Windows 11"), "version lines");
        Assert.True(!text.Contains("Log"), "no log unless ticked");
    }

    public static void LogTailIsCutAtALine()
    {
        var log = string.Join("\n", Enumerable.Range(1, 400).Select(i => $"12:00:00 INFO [scan] line {i}"));
        var tail = Reports.LogTail(log, 300);
        Assert.True(tail.Length <= 300, "length");
        Assert.True(tail.StartsWith("12:00:00"), "starts at a line");
        Assert.True(tail.EndsWith("line 400"), "keeps the newest line");
    }

    public static void ReportNeverPassesTheRelayLimit()
    {
        var text = Reports.Build(new string('x', 9000), "0.1.0", "Windows 11", null, new string('y', 9000));
        Assert.True(text.Length <= Reports.MaxText, "max length");
    }

    public static void TitleIsTheFirstLine()
    {
        Assert.Equal("Scan stops", Reports.Title("Scan stops\nat 50 percent"));
        Assert.Equal("No title", Reports.Title("  "));
        Assert.True(!Reports.CanSend("short"), "too short");
    }
}
