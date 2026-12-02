namespace CaptainStorage.Core.Tests;

public static class QuotesTests
{
    private static IEnumerable<string> CaptainLines() =>
        CaptainQuotes.Idle
            .Concat(Enum.GetValues<Holiday>().Select(CaptainQuotes.Holiday))
            .Concat(Enum.GetValues<Holiday>().SelectMany(CaptainQuotes.HolidayExtras))
            .Concat(new[]
            {
                CaptainQuotes.DrivesPage(true), CaptainQuotes.DrivesPage(false), CaptainQuotes.FilesEmpty, CaptainQuotes.FilesPage,
                CaptainQuotes.FoldersEmpty, CaptainQuotes.FoldersPage, CaptainQuotes.ScanStart(@"C:\"),
                CaptainQuotes.ScanDone(10L << 30, 3, 5L << 30), CaptainQuotes.ScanDone(10L << 30, 0, 0),
                CaptainQuotes.ScanStopped, CaptainQuotes.Moved(1, 1L << 30), CaptainQuotes.Moved(3, 3L << 30),
                CaptainQuotes.NothingMoved, CaptainQuotes.NothingTicked, CaptainQuotes.GamesLooking, CaptainQuotes.GamesPage(0, 0),
                CaptainQuotes.GamesPage(3, 1), CaptainQuotes.GamesPage(3, 0), CaptainQuotes.GameUninstall,
            });

    public static void TheCaptainSpeaksInTheFirstPerson()
    {
        foreach (var line in CaptainLines())
        {
            Assert.True(!line.StartsWith("Captain", StringComparison.OrdinalIgnoreCase) &&
                        !line.Contains("the Captain", StringComparison.OrdinalIgnoreCase) &&
                        !line.Contains("Gigabeard", StringComparison.OrdinalIgnoreCase), $"third person: {line}");
        }
    }

    public static void LinesFitTheBubble()
    {
        foreach (var line in CaptainLines().Concat(CaptainQuotes.Parrot))
            Assert.True(line.Length is > 5 and <= 120, $"length {line.Length}: {line}");
    }

    public static void ParrotOnlySquawks()
    {
        foreach (var line in CaptainQuotes.Parrot.Concat(Enum.GetValues<Holiday>().Select(CaptainQuotes.HolidayParrot).OfType<string>()))
            Assert.True(line.StartsWith("Squawk!"), $"parrot line: {line}");
    }

    public static void EveryHolidayHasLines()
    {
        foreach (var holiday in Enum.GetValues<Holiday>().Where(h => h != Holiday.None))
        {
            Assert.True(CaptainQuotes.Holiday(holiday) != CaptainQuotes.Catchphrase, $"{holiday} line");
            Assert.Equal(3, CaptainQuotes.HolidayExtras(holiday).Count, $"{holiday} extras");
        }
    }
}
