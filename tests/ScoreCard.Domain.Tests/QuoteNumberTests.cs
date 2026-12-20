using ScoreCard.Domain.Quotes;

namespace ScoreCard.Domain.Tests;

public class QuoteNumberTests
{
    [Theory]
    [InlineData(2026, 1, "TKF-2026-001")]
    [InlineData(2026, 7, "TKF-2026-007")]
    [InlineData(2026, 999, "TKF-2026-999")]
    [InlineData(2026, 1000, "TKF-2026-1000")]
    [InlineData(2027, 12345, "TKF-2027-12345")]
    public void ToString_AtLeastThreeDigits(int year, int sequence, string expected)
    {
        new QuoteNumber(year, sequence).ToString().ShouldBe(expected);
    }
}
