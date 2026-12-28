using System.Net;
using System.Text.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Spec 0007, Requirement 8 (AC-6; S1, G7): "Bu ay gelir − gider" — this month's collected lines (counted in their
/// period, a cancelled job's too) minus this month's expenses (organization calendar), to the kuruş. The seed's December:
/// no income, ₺168.430,50 of expenses.
/// </summary>
public class ScorecardIncomeExpenseCardTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    /// <summary>A direct job whose plan has <paramref name="lines"/>, each collected in full today (spec 0005).</summary>
    private static async Task<JsonElement> CollectedJobAsync(Session owner, string customer, params (string Period, string Amount)[] lines)
    {
        var total = lines.Sum(l => decimal.Parse(l.Amount, System.Globalization.CultureInfo.InvariantCulture));
        var opened = await OpenDirectForAsync(owner, customer, total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        var planned = await SavePlanAsync(owner, opened, "Manual", [.. lines.Select(l => Line(l.Period, l.Amount))]);
        planned.StatusCode.ShouldBe(HttpStatusCode.OK);
        var job = await JsonAsync(planned);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray()
                .First(l => l.GetProperty("status").GetString() == "Pending");
            var response = await CollectAsync(owner, job, line.GetProperty("id").GetGuid(), line.GetProperty("amount").GetString()!);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            job = await JsonAsync(response);
        }

        return job;
    }

    private static async Task DeleteDecemberAsync(Session owner)
    {
        foreach (var row in (await ExpensesAsync(owner)).GetProperty("rows").EnumerateArray().ToList())
        {
            (await DeleteExpenseAsync(owner, Id(row), Version(row))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task Seeded_NoIncome_NegativeDifference()
    {
        var owner = await AsAsync("sahip");

        (await IncomeExpenseCardAsync(owner)).ShouldBe("-168430.50 0.00 168430.50 5");
    }

    [Fact]
    public async Task Income_ThisMonthsPeriodOnly_CollectionDateIgnored()
    {
        // Collected today (December) all three — only the December period counts; October's and November's do not.
        var owner = await AsAsync("sahip");
        await CollectedJobAsync(owner, "vega", ("2026-10", "10000"), ("2026-11", "20000"), ("2026-12", "95000.25"), ("2027-01", "1000"));

        (await IncomeExpenseCardAsync(owner)).ShouldBe("-73430.25 95000.25 168430.50 5");
    }

    [Fact]
    public async Task CancelledJobsCollection_StillCounts()
    {
        // 0006 G2: the cash came in — a collected line of a job cancelled later counts.
        var owner = await AsAsync("sahip");
        var job = await CollectedJobAsync(owner, "vega", ("2026-12", "200000"), ("2027-02", "1000"));
        (await TransitionJobAsync(owner, job, "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await IncomeExpenseCardAsync(owner)).ShouldBe("31569.50 200000.00 168430.50 5"); // plus: no sign in the API, "+" on screen
    }

    [Fact]
    public async Task IncomeEqualsExpense_Zero()
    {
        var owner = await AsAsync("sahip");
        await CollectedJobAsync(owner, "vega", ("2026-12", "168430.50"));

        (await IncomeExpenseCardAsync(owner)).ShouldBe("0.00 168430.50 168430.50 5");
    }

    [Fact]
    public async Task NoExpense_ExpenseZero_CountZero()
    {
        var owner = await AsAsync("sahip");
        await DeleteDecemberAsync(owner);
        (await IncomeExpenseCardAsync(owner)).ShouldBe("0.00 0.00 0.00 0"); // nothing in, nothing out

        await CollectedJobAsync(owner, "vega", ("2026-12", "5000"));
        (await IncomeExpenseCardAsync(owner)).ShouldBe("5000.00 5000.00 0.00 0");
    }

    [Fact]
    public async Task Kurus_NoLoss()
    {
        var owner = await AsAsync("sahip");
        await AddedAsync(owner, Today, Category(6), "Bir kuruş", "0.01");
        await CollectedJobAsync(owner, "vega", ("2026-12", "1.03")); // a contract is ₺1 at least

        (await IncomeExpenseCardAsync(owner)).ShouldBe("-168429.48 1.03 168430.51 6");
    }

    [Fact]
    public async Task MonthBoundary_PreviousMonthsLastDayAndNextMonth_NotCounted_IstanbulCalendar()
    {
        var owner = await AsAsync("sahip");
        await AddedAsync(owner, "2026-11-30", Category(6), "Kasım sonu", "700.00");
        (await IncomeExpenseCardAsync(owner)).ShouldBe("-168430.50 0.00 168430.50 5");

        // 31.12.2026 21:30 UTC is 1 January 2027 in Istanbul: a January expense, then the card in January…
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero));
        owner = await AsAsync("sahip");
        await AddedAsync(owner, "2027-01-01", Category(6), "Ocak", "500.00");
        (await IncomeExpenseCardAsync(owner)).ShouldBe("-500.00 0.00 500.00 1"); // December's last day does not count

        // …and back at 23:59 on 31 December in Istanbul (20:59 UTC): the January expense does not count.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 20, 59, 0, TimeSpan.Zero));
        owner = await AsAsync("sahip");
        (await IncomeExpenseCardAsync(owner)).ShouldBe("-168430.50 0.00 168430.50 5");
    }

    [Fact]
    public async Task OwnOrganizationOnly()
    {
        var ege = await AsAsync("sahip", 1);
        await CollectedJobAsync(ege, "körfez", ("2026-12", "40000"));
        await AddedAsync(ege, Today, Category(6, organization: 1), "Ege gideri", "13000.00");

        (await IncomeExpenseCardAsync(ege)).ShouldBe("-60000.00 40000.00 100000.00 3");
        (await IncomeExpenseCardAsync(await AsAsync("sahip"))).ShouldBe("-168430.50 0.00 168430.50 5");
    }
}
