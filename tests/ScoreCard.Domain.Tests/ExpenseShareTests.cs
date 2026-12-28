using ScoreCard.Domain.Scorecard;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0007, Requirement 9 (AC-7; G1): a category's share is rounded down to a whole percent; under %1 is "&lt;%1".</summary>
public class ExpenseShareTests
{
    [Theory]
    [InlineData(4_250.50, 168_430.50, 2, false)] // %2,5 → %2 (Requirement 9's example)
    [InlineData(120_000, 168_430.50, 71, false)]
    [InlineData(1_180, 168_430.50, 0, true)] // %0,7 → "<%1"
    [InlineData(0.01, 999_999_999_999.99, 0, true)]
    [InlineData(1_684.31, 168_430.50, 1, false)] // just %1
    [InlineData(100, 100, 100, false)]
    public void Of_FloorsToWholePercent(decimal amount, decimal total, long percent, bool belowOne) =>
        ExpenseShare.Of(amount, total).ShouldBe(new Share(percent, belowOne));

    [Fact]
    public void Of_ZeroTotal_NoShare() => ExpenseShare.Of(0m, 0m).ShouldBe(new Share(0, false));

    [Fact]
    public void Of_ZeroAmount_NotBelowOne() => ExpenseShare.Of(0m, 100m).ShouldBe(new Share(0, false));
}
