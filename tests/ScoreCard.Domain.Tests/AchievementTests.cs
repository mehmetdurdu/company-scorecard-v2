using ScoreCard.Domain.Scorecard;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0006, Requirement 7 and G3 (AC-6): the percentage rounds down and may pass 100; none for ₺0 or none.</summary>
public class AchievementTests
{
    [Theory]
    [InlineData("172250", "250000", 68L)] // %68,9 → %68
    [InlineData("280000", "250000", 112L)]
    [InlineData("250000", "250000", 100L)]
    [InlineData("249999.99", "250000", 99L)] // "%100" never shows before the target is met
    [InlineData("0", "250000", 0L)]
    public void Percent_RoundsDown(string actual, string target, long expected) =>
        Achievement.Percent(Dec(actual), Dec(target)).ShouldBe(expected);

    [Fact]
    public void Percent_ZeroTarget_None() => Achievement.Percent(100m, 0m).ShouldBeNull();

    [Fact]
    public void Percent_NoTarget_None() => Achievement.Percent(100m, null).ShouldBeNull();

    [Fact]
    public void Percent_OneKurusTarget_DoesNotOverflow() =>
        Achievement.Percent(999_999_999_999.99m * 4, 0.01m).ShouldBe(39_999_999_999_999_600L); // plan L-5

    private static decimal Dec(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
}
