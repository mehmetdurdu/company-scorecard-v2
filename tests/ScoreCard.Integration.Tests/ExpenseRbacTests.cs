using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Spec 0007, Requirement 13 (AC-10; S7; docs/security.md RBAC "Gider"): the Owner and Finance read and write expenses
/// and categories; Sales and Viewer are refused everywhere and nothing changes; every role reads the card and breakdown.
/// </summary>
public class ExpenseRbacTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    [Theory]
    [InlineData("sahip", true)]
    [InlineData("finans", true)]
    [InlineData("satis", false)]
    [InlineData("izleyici", false)]
    public async Task ReadAndWrite_ByRole(string role, bool allowed)
    {
        var session = await AsAsync(role);
        var owner = await AsAsync("sahip");
        var list = await ExpensesAsync(owner);
        var office = Row(list, BoreasExpense(11));
        var software = Row(list, BoreasExpense(9));
        var window = await CategoriesAsync(owner);
        var other = CategoryNamed(window, "Diğer");
        var marketing = CategoryNamed(window, "Pazarlama");
        var before = await ExpenseStateAsync(Boreas);

        var responses = new (string Endpoint, HttpResponseMessage Response, HttpStatusCode Allowed)[]
        {
            ("GET /api/expenses", await ListExpensesAsync(session), HttpStatusCode.OK),
            ("GET /api/expense-categories", await SendAsync(session, HttpMethod.Get, "/api/expense-categories"), HttpStatusCode.OK),
            ("POST /api/expenses", await AddExpenseAsync(session, amount: "10.00"), HttpStatusCode.OK),
            ("PUT /api/expenses/{id}", await UpdateExpenseAsync(session, office, amount: "1190.00"), HttpStatusCode.OK),
            ("DELETE /api/expenses/{id}", await DeleteExpenseAsync(session, BoreasExpense(9), Version(software)), HttpStatusCode.NoContent),
            ("POST /api/expense-categories", await AddCategoryAsync(session, "Seyahat"), HttpStatusCode.OK),
            ("PUT /api/expense-categories/{id}", await RenameCategoryAsync(session, Id(marketing), Version(marketing), "Reklam"), HttpStatusCode.OK),
            ("DELETE /api/expense-categories/{id}", await DeleteCategoryAsync(session, Id(other), Version(other)), HttpStatusCode.OK),
        };

        foreach (var (endpoint, response, expected) in responses)
        {
            response.StatusCode.ShouldBe(allowed ? expected : HttpStatusCode.Forbidden, endpoint);
            if (!allowed)
            {
                (await JsonAsync(response)).GetProperty("title").GetString().ShouldBe("Bu işlem için yetkiniz yok.", endpoint);
            }
        }

        if (!allowed)
        {
            (await ExpenseStateAsync(Boreas)).ShouldBe(before); // a refused write changes nothing
        }
    }

    [Fact]
    public async Task Anonymous_Unauthorized()
    {
        var client = NewClient();
        (await client.GetAsync(new Uri("/api/expenses", UriKind.Relative))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync(new Uri("/api/expense-categories", UriKind.Relative))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ScorecardCardAndBreakdown_AllRoles()
    {
        var seen = new List<string>();
        foreach (var role in new[] { "sahip", "satis", "finans", "izleyici" })
        {
            var session = await AsAsync(role);
            var card = await IncomeExpenseCardAsync(session);
            var breakdown = Breakdown(await ScorecardAsync(session));
            card.ShouldBe("-168430.50 0.00 168430.50 5");
            breakdown.Count.ShouldBe(5);
            seen.Add(card + string.Join('|', breakdown));
        }

        seen.Distinct().Count().ShouldBe(1); // the same figures for every role
    }
}
