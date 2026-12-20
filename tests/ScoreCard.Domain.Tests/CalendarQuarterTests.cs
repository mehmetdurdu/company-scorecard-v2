using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Tests;

public class CalendarQuarterTests
{
    [Theory]
    [InlineData(2026, 1, 1, 1)]
    [InlineData(2026, 3, 31, 1)]
    [InlineData(2026, 4, 1, 2)]
    [InlineData(2026, 9, 30, 3)]
    [InlineData(2026, 10, 1, 4)]
    [InlineData(2026, 12, 31, 4)]
    public void From_Date_ReturnsCalendarQuarter(int year, int month, int day, int expected)
    {
        CalendarQuarter.From(new DateOnly(year, month, day)).Quarter.ShouldBe(expected);
    }

    [Fact]
    public void From_IstanbulDate_ReturnsQuarter()
    {
        // 2026-12-31 21:30 UTC is already 2027-01-01 00:30 in Istanbul (UTC+3): local date decides.
        var istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var quarter = CalendarQuarter.Today(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero), istanbul);

        quarter.ShouldBe(new CalendarQuarter(2027, 1));
        quarter.ToString().ShouldBe("2027 Q1");
    }

    [Fact]
    public void Today_BeforeLocalMidnight_StaysInQuarter()
    {
        var istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var quarter = CalendarQuarter.Today(new DateTimeOffset(2026, 12, 31, 20, 59, 0, TimeSpan.Zero), istanbul);

        quarter.ToString().ShouldBe("2026 Q4");
    }
}
