using ScoreCard.Domain.Targets;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0006, Requirement 5 (AC-4): which periods are over, and what a past-period correction is (plan L-2).</summary>
public class TargetPeriodTests
{
    private static readonly DateOnly Today = new(2026, 11, 15);

    [Theory]
    [InlineData(2026, 10, true)]
    [InlineData(2025, 12, true)]
    [InlineData(2026, 11, false)] // the current month is not over
    [InlineData(2026, 12, false)]
    [InlineData(2027, 1, false)]
    public void IsEnded_Month(int year, int month, bool expected) =>
        TargetPeriod.OfMonth(year, month).IsEnded(Today).ShouldBe(expected);

    [Theory]
    [InlineData(2026, 3, true)]
    [InlineData(2025, 4, true)]
    [InlineData(2026, 4, false)] // the current quarter is not over
    [InlineData(2027, 1, false)]
    public void IsEnded_Quarter(int year, int quarter, bool expected) =>
        TargetPeriod.OfQuarter(year, quarter).IsEnded(Today).ShouldBe(expected);

    [Fact]
    public void IsEnded_FirstDayOfMonth_PreviousMonthIsOver()
    {
        TargetPeriod.OfMonth(2026, 12).IsEnded(new DateOnly(2027, 1, 1)).ShouldBeTrue();
        TargetPeriod.OfQuarter(2026, 4).IsEnded(new DateOnly(2027, 1, 1)).ShouldBeTrue();
        TargetPeriod.OfMonth(2026, 12).IsEnded(new DateOnly(2026, 12, 31)).ShouldBeFalse();
    }

    [Fact]
    public void IsPastPeriodCorrection_ChangeOrRemovalOfAnEndedPeriod()
    {
        var october = TargetPeriod.OfMonth(2026, 10);
        october.IsPastPeriodCorrection(80_000m, Today).ShouldBeTrue(); // changed or removed
        october.IsPastPeriodCorrection(null, Today).ShouldBeFalse(); // a first entry is not a correction (L-2)
        TargetPeriod.OfMonth(2026, 11).IsPastPeriodCorrection(80_000m, Today).ShouldBeFalse();
        TargetPeriod.OfQuarter(2026, 3).IsPastPeriodCorrection(0m, Today).ShouldBeTrue();
    }

    [Fact]
    public void ToString_MonthAndQuarter()
    {
        TargetPeriod.OfMonth(2026, 1).ToString().ShouldBe("2026-01");
        TargetPeriod.OfQuarter(2026, 4).ToString().ShouldBe("2026-Q4");
    }
}
