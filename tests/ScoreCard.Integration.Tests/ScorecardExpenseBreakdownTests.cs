using System.Globalization;
using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Spec 0007, Requirement 9 (AC-7; G1): "Gider dağılımı" — this month's expenses by category, largest first, a tie by
/// name in Turkish order; the share rounded down, under %1 "&lt;%1"; its total is the card's expense.
/// </summary>
public class ScorecardExpenseBreakdownTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    private static decimal Sum(IEnumerable<string> breakdown) =>
        breakdown.Sum(b => decimal.Parse(b.Split(' ')[^2], CultureInfo.InvariantCulture));

    [Fact]
    public async Task Seeded_ByAmount_FlooredShares_TotalIsTheCardsExpense()
    {
        var owner = await AsAsync("sahip");
        var scorecard = await ScorecardAsync(owner);

        var breakdown = Breakdown(scorecard);

        breakdown.ShouldBe([
            "Maaş 120000.00 71",
            "Kira 35000.00 20",
            "Pazarlama 8000.00 4",
            "Yazılım 4250.50 2", // %2,5 → %2 (Requirement 9's example)
            "Ofis 1180.00 0<", // %0,7 → "<%1"
        ]);
        var card = scorecard.GetProperty("heroCards").EnumerateArray().Single(c => c.GetProperty("key").GetString() == "month-income-minus-expense");
        Sum(breakdown).ShouldBe(decimal.Parse(card.GetProperty("expense").GetString()!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task EqualAmounts_ByNameInTurkishOrder()
    {
        var owner = await AsAsync("sahip");
        foreach (var name in new[] { "Dergi", "Çay" })
        {
            (await AddCategoryAsync(owner, name)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var window = await CategoriesAsync(owner);
        await AddedAsync(owner, Today, Id(CategoryNamed(window, "Dergi")), "Dergi", "1180.00");
        await AddedAsync(owner, Today, Id(CategoryNamed(window, "Çay")), "Çay", "1180.00");
        await AddedAsync(owner, Today, Category(6), "Diğer", "1180.00");

        // "Ç" comes after "C" and before "D" in Turkish (ordinal would put it last).
        Breakdown(await ScorecardAsync(owner)).Skip(4).ShouldBe(["Çay 1180.00 0<", "Dergi 1180.00 0<", "Diğer 1180.00 0<", "Ofis 1180.00 0<"]);
    }

    [Fact]
    public async Task OtherMonths_NotCounted()
    {
        var owner = await AsAsync("sahip");
        await AddedAsync(owner, "2026-11-30", Category(6), "Kasım sonu", "99999.00");

        Breakdown(await ScorecardAsync(owner)).ShouldNotContain(b => b.StartsWith("Diğer", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoExpense_Empty()
    {
        var owner = await AsAsync("sahip");
        foreach (var row in (await ExpensesAsync(owner)).GetProperty("rows").EnumerateArray().ToList())
        {
            (await DeleteExpenseAsync(owner, Id(row), Version(row))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        Breakdown(await ScorecardAsync(owner)).ShouldBeEmpty();
    }

    [Fact]
    public async Task OwnOrganizationOnly()
    {
        var ege = await AsAsync("sahip", 1);

        Breakdown(await ScorecardAsync(ege)).ShouldBe(["Maaş 65000.00 74", "Kira 22000.00 25"]);
        Sum(Breakdown(await ScorecardAsync(await AsAsync("sahip")))).ShouldBe(168_430.50m);
    }
}
