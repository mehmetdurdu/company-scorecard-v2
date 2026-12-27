using ScoreCard.Domain.Jobs;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0005, Requirement 3 and G1, G2: the collection's field rules.</summary>
public class CollectionTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private const decimal Line = 95_000m;

    private static string[] Fields(decimal? amount, DateOnly? date, string? note = null) =>
        CollectionRules.Check(Line, amount, date, note, Today)?.FieldErrors?.Keys.Order(StringComparer.Ordinal).ToArray() ?? [];

    [Theory]
    [InlineData("0.01")]
    [InlineData("94999.99")]
    [InlineData("95000")]
    [InlineData("30000.50")]
    public void Bounds_AmountFromOneKurusToTheLine_Accepted(string amount) =>
        Fields(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), Today).ShouldBeEmpty();

    [Theory]
    [InlineData("95000.01")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("10.005")]
    public void Bounds_AmountOutOfRange_Rejected(string amount) =>
        Fields(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), Today).ShouldBe(["amount"]);

    [Fact]
    public void Bounds_AmountNotANumber_Rejected() => Fields(null, Today).ShouldBe(["amount"]);

    [Fact]
    public void Bounds_OverTheLine_SaysTheLineAmount() =>
        CollectionRules.Check(Line, 95_000.01m, Today, null, Today)!.FieldErrors!["amount"][0]
            .ShouldBe("Tutar satır tutarını (₺95.000) aşamaz.");

    [Fact]
    public void Bounds_DateFrom2000ToToday_Accepted()
    {
        Fields(1m, new DateOnly(2000, 1, 1)).ShouldBeEmpty();
        Fields(1m, Today).ShouldBeEmpty();
        Fields(1m, new DateOnly(2026, 1, 1)).ShouldBeEmpty(); // before the job's start: an advance payment is fine
    }

    [Fact]
    public void Bounds_DateTomorrowOrBefore2000OrMissing_Rejected()
    {
        CollectionRules.Check(Line, 1m, Today.AddDays(1), null, Today)!.FieldErrors!["collectedOn"][0]
            .ShouldBe("Tahsilat tarihi bugünden sonra olamaz.");
        Fields(1m, new DateOnly(1999, 12, 31)).ShouldBe(["collectedOn"]);
        Fields(1m, null).ShouldBe(["collectedOn"]);
    }

    [Fact]
    public void Bounds_Note500_Accepted_501_Rejected()
    {
        Fields(1m, Today, new string('a', 500)).ShouldBeEmpty();
        Fields(1m, Today, new string('a', 501)).ShouldBe(["note"]);
        CollectionRules.Note("   ").ShouldBeNull();
        CollectionRules.Note("  EFT  ").ShouldBe("EFT");
    }

    [Fact]
    public void Bounds_EveryInvalidFieldInOneAnswer() =>
        Fields(0m, Today.AddDays(1), new string('a', 501)).ShouldBe(["amount", "collectedOn", "note"]);

    [Fact]
    public void Room_At120Lines_PartialRejected_FullAccepted()
    {
        CollectionRules.CheckRoom(120, Line, 1m)!.FieldErrors!["amount"][0]
            .ShouldBe("Plan en çok 120 satır olabilir; önce planı düzenleyin.");
        CollectionRules.CheckRoom(120, Line, Line).ShouldBeNull();
        CollectionRules.CheckRoom(119, Line, 1m).ShouldBeNull();
    }
}
