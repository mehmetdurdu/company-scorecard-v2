using ScoreCard.Domain.Targets;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0006, Requirement 4 (AC-3; BR-7): months' total, manual quarter first, the difference, the year.</summary>
public class TargetRollupTests
{
    private static decimal?[] Months(params decimal?[] first)
    {
        var months = new decimal?[12];
        first.CopyTo(months, 0);
        return months;
    }

    private static readonly decimal?[] NoQuarters = new decimal?[4];

    [Fact]
    public void MonthsTotal_OnlyMonthsWithATarget()
    {
        var q1 = TargetRollup.Of(Months(80_000m, null, 70_000m), NoQuarters).Quarters[0];
        q1.MonthsTotal.ShouldBe(150_000m);
        q1.Target.ShouldBe(150_000m);
        q1.Manual.ShouldBeNull();
        q1.Difference.ShouldBeNull();
    }

    [Fact]
    public void MonthsTotal_QuarterWithoutTargets_IsNone()
    {
        var rollup = TargetRollup.Of(Months(80_000m), NoQuarters);
        rollup.Quarters[1].MonthsTotal.ShouldBeNull();
        rollup.Quarters[1].Target.ShouldBeNull();
    }

    [Fact]
    public void ZeroIsATarget_EmptyIsNot()
    {
        var q1 = TargetRollup.Of(Months(0m), NoQuarters).Quarters[0];
        q1.MonthsTotal.ShouldBe(0m);
        q1.Target.ShouldBe(0m);
    }

    [Fact]
    public void Manual_IsTheTarget_DifferenceShown()
    {
        var months = new decimal?[12];
        months[9] = months[10] = months[11] = 80_000m;
        var q4 = TargetRollup.Of(months, [null, null, null, 250_000m]).Quarters[3];
        q4.Target.ShouldBe(250_000m);
        q4.MonthsTotal.ShouldBe(240_000m);
        q4.Difference.ShouldBe(10_000m);
    }

    [Fact]
    public void Manual_BelowTheMonths_NegativeDifference() =>
        TargetRollup.Of(Months(100m, 100m, 100m), [200m, null, null, null]).Quarters[0].Difference.ShouldBe(-100m);

    [Fact]
    public void Manual_EqualToTheMonths_NoDifference() =>
        TargetRollup.Of(Months(100m, 100m, 100m), [300m, null, null, null]).Quarters[0].Difference.ShouldBeNull();

    [Fact]
    public void Manual_Cleared_RevertsToTheMonths()
    {
        var months = Months(100m, 100m, 100m);
        TargetRollup.Of(months, [500m, null, null, null]).Quarters[0].Target.ShouldBe(500m);
        TargetRollup.Of(months, NoQuarters).Quarters[0].Target.ShouldBe(300m);
    }

    [Fact]
    public void Manual_WithoutMonthTargets_NoDifference()
    {
        // Plan A-3: a manual quarter target with no month total has no difference, so no warning and no card note.
        var q2 = TargetRollup.Of(Months(), [null, 90_000m, null, null]).Quarters[1];
        q2.Target.ShouldBe(90_000m);
        q2.MonthsTotal.ShouldBeNull();
        q2.Difference.ShouldBeNull();
    }

    [Fact]
    public void Year_IsTheSumOfQuarterTargets()
    {
        var months = Enumerable.Repeat<decimal?>(80_000m, 12).ToArray();
        TargetRollup.Of(months, NoQuarters).Target.ShouldBe(960_000m);
        TargetRollup.Of(months, [null, null, null, 250_000m]).Target.ShouldBe(970_000m);
    }

    [Fact]
    public void Year_NoQuarterTarget_IsNone() => TargetRollup.Of(Months(), NoQuarters).Target.ShouldBeNull();

    [Fact]
    public void Year_KeepsKurus() =>
        TargetRollup.Of(Months(0.01m, 0.02m), [null, null, null, 999_999_999_999.99m]).Target.ShouldBe(1_000_000_000_000.02m);
}
