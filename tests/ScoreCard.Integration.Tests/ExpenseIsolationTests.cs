using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Domain.Expenses;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Spec 0007, Requirement 14 (AC-11): another organization's expenses and categories are "not found", never listed, never
/// usable — in the database too (plan R3) — and its deleted expense does not show as "deleted" (plan R2).
/// </summary>
public class ExpenseIsolationTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    private static Guid EgeExpense(int position) => DemoSeeder.ExpenseId(1, position);

    [Fact]
    public async Task OtherOrganizationsExpensesAndCategories_NotListed()
    {
        var owner = await AsAsync("sahip");

        foreach (var month in new[] { "2026-10", "2026-11", "2026-12" })
        {
            var list = await ExpensesAsync(owner, month);
            list.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("id").GetGuid())
                .ShouldAllBe(id => Enumerable.Range(1, 11).Select(BoreasExpense).Contains(id));
            list.GetProperty("categories").EnumerateArray().Select(c => c.GetProperty("id").GetGuid())
                .ShouldAllBe(id => Enumerable.Range(1, 6).Select(p => Category(p)).Contains(id));
        }

        (await CategoriesAsync(owner)).GetProperty("categories").GetArrayLength().ShouldBe(6);
        var categories = await SendAsync(owner, HttpMethod.Get, "/api/expense-categories");
        (await categories.Content.ReadAsStringAsync()).ShouldNotContain("Ege", Case.Insensitive);
    }

    [Fact]
    public async Task OtherOrganizationsCategory_NotUsable()
    {
        var owner = await AsAsync("sahip");
        var before = (await ExpenseStateAsync(Boreas), await ExpenseStateAsync(Ege));
        var office = Row(await ExpensesAsync(owner), BoreasExpense(11));

        var add = await AddExpenseAsync(owner, Today, Category(1, organization: 1), "Ege kirası", "1.00");
        var update = await UpdateExpenseAsync(owner, office, categoryId: Category(1, organization: 1));

        foreach (var refused in new[] { add, update })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            FieldErrors(await JsonAsync(refused)).ShouldBe(new Dictionary<string, string> { ["categoryId"] = "Kategori bulunamadı." });
        }

        (await ExpenseStateAsync(Boreas), await ExpenseStateAsync(Ege)).ShouldBe(before);
    }

    [Fact]
    public async Task CompositeKey_OtherOrganizationsCategory_RefusedByDatabase()
    {
        // R3: even outside the application, a Boreas expense cannot point at an Ege category.
        await using var db = ContextFor(Boreas);
        db.Expenses.Add(Expense.Create(
            Guid.CreateVersion7(), Boreas, new ExpenseSnapshot(new DateOnly(2026, 12, 20), Category(1, organization: 1), "Sızma", 1m),
            ApiFixture.Start, await UserIdAsync("sahip")));

        var error = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Application.Expenses.ExpenseAccess.Is(error, "23503").ShouldBeTrue();
    }

    [Fact]
    public async Task FilterByOtherTenantCategory_404()
    {
        // M-1: another organization's category (or a deleted one) as the filter is "not found", and says nothing of Ege.
        var owner = await AsAsync("sahip");
        var other = CategoryNamed(await CategoriesAsync(owner), "Diğer");
        (await DeleteCategoryAsync(owner, Id(other), Version(other))).StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var category in new[] { Category(1, organization: 1), Id(other), Guid.CreateVersion7() })
        {
            var refused = await ListExpensesAsync(owner, "2026-12", category);
            refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            var body = await refused.Content.ReadAsStringAsync();
            body.ShouldNotContain("Ege", Case.Insensitive);
            body.ShouldNotContain("Kira", Case.Insensitive);
            Code(await JsonAsync(refused)).ShouldBe("expense-category/not-found");
        }
    }

    [Fact]
    public async Task OtherOrganizationsDeletedExpense_404_NotDeleted()
    {
        // R2: Ege deletes its own expense; from Boreas that id is "not found", not "Bu gider silinmiş".
        var ege = await AsAsync("sahip", 1);
        var rent = Row(await ExpensesAsync(ege), EgeExpense(5)); // Ege Kira, 1 December
        (await DeleteExpenseAsync(ege, EgeExpense(5), Version(rent))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await DeleteExpenseAsync(ege, EgeExpense(5), Version(rent))).StatusCode.ShouldBe(HttpStatusCode.Conflict); // to Ege: deleted

        var owner = await AsAsync("sahip");
        var update = await SendAsync(owner, HttpMethod.Put, $"/api/expenses/{EgeExpense(5)}",
            new { version = Version(rent), date = Today, categoryId = Category(1), description = "x", amount = "1" });
        var delete = await DeleteExpenseAsync(owner, EgeExpense(5), Version(rent));

        foreach (var refused in new[] { update, delete })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await refused.Content.ReadAsStringAsync()).ShouldNotContain("silinmiş", Case.Insensitive);
        }
    }

    [Fact]
    public async Task OtherOrganizationsExpenseAndCategory_WritesNotFound_NothingChanges()
    {
        var owner = await AsAsync("sahip");
        var ege = await AsAsync("sahip", 1);
        var egeRow = Row(await ExpensesAsync(ege), EgeExpense(5));
        var egeCategory = CategoryNamed(await CategoriesAsync(ege), "Diğer");
        var before = await ExpenseStateAsync(Ege);

        var responses = new[]
        {
            await SendAsync(owner, HttpMethod.Put, $"/api/expenses/{EgeExpense(5)}",
                new { version = Version(egeRow), date = Today, categoryId = Category(1), description = "x", amount = "1" }),
            await DeleteExpenseAsync(owner, EgeExpense(5), Version(egeRow)),
            await RenameCategoryAsync(owner, Id(egeCategory), Version(egeCategory), "Sızma"),
            await DeleteCategoryAsync(owner, Id(egeCategory), Version(egeCategory)),
        };

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound); // its current version, still not found
            (await response.Content.ReadAsStringAsync()).ShouldNotContain("Ege", Case.Insensitive);
        }

        (await ExpenseStateAsync(Ege)).ShouldBe(before);
    }
}
