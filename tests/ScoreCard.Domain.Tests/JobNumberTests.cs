using ScoreCard.Domain.Jobs;

namespace ScoreCard.Domain.Tests;

public class JobNumberTests
{
    [Theory]
    [InlineData(1, "İŞ-001", "IS-001")]
    [InlineData(7, "İŞ-007", "IS-007")]
    [InlineData(999, "İŞ-999", "IS-999")]
    [InlineData(1000, "İŞ-1000", "IS-1000")]
    [InlineData(12345, "İŞ-12345", "IS-12345")]
    public void DisplayAndAddress_AtLeastThreeDigits(int sequence, string display, string address)
    {
        var number = new JobNumber(sequence);

        number.ToString().ShouldBe(display);
        number.ToAddress().ShouldBe(address);
        JobNumber.TryParseAddress(address, out var parsed).ShouldBeTrue();
        parsed.ShouldBe(number);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("İŞ-007")]
    [InlineData("is-007")]
    [InlineData("IS-7")]
    [InlineData("IS-0007")]
    [InlineData("IS-000")]
    [InlineData("IS-00a")]
    [InlineData("IS--01")]
    [InlineData("TKF-2026-007")]
    public void TryParseAddress_OnlyCanonicalForm(string? text)
    {
        JobNumber.TryParseAddress(text, out _).ShouldBeFalse();
    }

    [Fact]
    public void Sequence_StartsAtOne()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new JobNumber(0));
    }
}
