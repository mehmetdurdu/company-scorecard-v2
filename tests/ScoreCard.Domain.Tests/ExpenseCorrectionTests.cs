using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0007, Requirement 6 (AC-4; BR-12; G2): which writes are past-period corrections, and of which months.</summary>
public class ExpenseCorrectionTests
{
    private static readonly DateOnly Today = new(2026, 12, 20);
    private static readonly Guid Category = Guid.CreateVersion7();

    private static ExpenseSnapshot On(int year, int month, int day) => new(new DateOnly(year, month, day), Category, "Kira", 100m);

    private static string[] Periods(ExpenseSnapshot? old, ExpenseSnapshot? @new) =>
        [.. ExpenseCorrection.CorrectedPeriods(old, @new, Today).Select(p => p.ToString())];

    [Fact]
    public void Add_IntoEndedMonth_NotACorrection() => Periods(null, On(2026, 10, 5)).ShouldBeEmpty();

    [Fact]
    public void Change_InCurrentMonth_NotACorrection() => Periods(On(2026, 12, 1), On(2026, 12, 20) with { Amount = 1m }).ShouldBeEmpty();

    [Fact]
    public void Change_InEndedMonth_ThatMonth() => Periods(On(2026, 11, 5), On(2026, 11, 5) with { Amount = 1m }).ShouldBe(["2026-11"]);

    [Fact]
    public void Change_DateAcrossTwoEndedMonths_Both() => Periods(On(2026, 11, 30), On(2026, 10, 1)).ShouldBe(["2026-10", "2026-11"]);

    [Fact]
    public void Change_FromEndedIntoCurrent_TheEndedOne()
    {
        Periods(On(2026, 11, 30), On(2026, 12, 1)).ShouldBe(["2026-11"]);
        Periods(On(2026, 12, 1), On(2026, 11, 30)).ShouldBe(["2026-11"]);
    }

    [Fact]
    public void Delete_EndedMonth_ThatMonth_CurrentMonth_None()
    {
        Periods(On(2025, 12, 31), null).ShouldBe(["2025-12"]);
        Periods(On(2026, 12, 1), null).ShouldBeEmpty();
    }

    [Fact]
    public void January_PreviousDecemberHasEnded() =>
        ExpenseCorrection.CorrectedPeriods(On(2026, 12, 31), null, new DateOnly(2027, 1, 1)).ShouldBe([new Period(2026, 12)]);
}
