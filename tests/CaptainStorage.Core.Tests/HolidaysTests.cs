namespace CaptainStorage.Core.Tests;

public static class HolidaysTests
{
    public static void CostumeShowsFromAWeekBeforeToADayAfter()
    {
        Assert.Equal(Holiday.Halloween, Holidays.Active(new DateOnly(2026, 10, 24)), "7 days before");
        Assert.Equal(Holiday.None, Holidays.Active(new DateOnly(2026, 10, 23)), "8 days before");
        Assert.Equal(Holiday.Halloween, Holidays.Active(new DateOnly(2026, 11, 1)), "1 day after");
        Assert.Equal(Holiday.None, Holidays.Active(new DateOnly(2026, 11, 2)), "2 days after");
    }

    public static void NearerHolidayWins()
    {
        Assert.Equal(Holiday.Christmas, Holidays.Active(new DateOnly(2026, 12, 26)), "day after Christmas");
        Assert.Equal(Holiday.NewYear, Holidays.Active(new DateOnly(2026, 12, 30)), "near New Year");
    }

    public static void MovingHolidays()
    {
        Assert.Equal(new DateOnly(2027, 3, 28), Holidays.EasterSunday(2027), "Easter 2027");
        Assert.Equal(new DateOnly(2026, 11, 26), Holidays.FourthThursdayOfNovember(2026), "Thanksgiving 2026");
    }
}
