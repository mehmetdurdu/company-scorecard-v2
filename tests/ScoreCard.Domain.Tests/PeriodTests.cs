using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Tests;

public class PeriodTests
{
    [Theory]
    [InlineData("2026-11", 1, "2026-12")]
    [InlineData("2026-12", 1, "2027-01")]
    [InlineData("2026-12", 13, "2028-01")]
    [InlineData("2027-01", -1, "2026-12")]
    [InlineData("2026-10", 120, "2036-10")]
    public void AddMonths_CrossesYears(string from, int months, string expected)
    {
        Period.TryParse(from)!.Value.AddMonths(months).ToString().ShouldBe(expected);
    }

    [Theory]
    [InlineData("2026-1")]
    [InlineData("2026-13")]
    [InlineData("2026-00")]
    [InlineData("26-10-1")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_NotAPeriod_Null(string? text)
    {
        Period.TryParse(text).ShouldBeNull();
    }

    [Fact]
    public void Ordering_FollowsTheCalendar()
    {
        var periods = new[] { new Period(2027, 1), new Period(2026, 12), new Period(2026, 2) };

        periods.Order().Select(p => p.ToString()).ShouldBe(["2026-02", "2026-12", "2027-01"]);
        (new Period(2026, 12) < new Period(2027, 1)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("2026-11-30", false)] // the month's last day: still the current month
    [InlineData("2026-12-01", true)]
    [InlineData("2026-11-01", false)]
    public void IsOverOn_OnlyAfterTheLastDay(string today, bool over)
    {
        new Period(2026, 11).IsOverOn(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(over);
    }

    [Fact]
    public void LastDay_LeapFebruary()
    {
        new Period(2028, 2).LastDay.ShouldBe(new DateOnly(2028, 2, 29));
    }
}
