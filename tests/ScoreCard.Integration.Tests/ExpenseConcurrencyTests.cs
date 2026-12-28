using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0007, Requirement 12 (AC-9; G6): a write on an old or deleted expense is refused; of two at once, one wins.</summary>
public class ExpenseConcurrencyTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    [Fact]
    public async Task StaleVersion_409_NothingChanges()
    {
        var owner = await AsAsync("sahip");
        var finance = await AsAsync("finans");
        var opened = Row(await ExpensesAsync(owner), BoreasExpense(11)); // the form is open on this version
        (await UpdateExpenseAsync(finance, opened, amount: "1500.00")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var before = await ExpenseStateAsync(Boreas);

        var stale = await UpdateExpenseAsync(owner, opened, amount: "2000.00");
        var staleDelete = await DeleteExpenseAsync(owner, BoreasExpense(11), Version(opened));

        foreach (var refused in new[] { stale, staleDelete })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            var problem = await JsonAsync(refused);
            Code(problem).ShouldBe("expense/conflict");
            problem.GetProperty("title").GetString()!.ShouldStartWith("Bu gider siz bakarken değişti");
        }

        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
        Row(await ExpensesAsync(owner), BoreasExpense(11)).GetProperty("amount").GetString().ShouldBe("1500.00");
    }

    [Fact]
    public async Task Deleted_409Deleted()
    {
        var owner = await AsAsync("sahip");
        var opened = Row(await ExpensesAsync(owner), BoreasExpense(11));
        (await DeleteExpenseAsync(owner, BoreasExpense(11), Version(opened))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var before = await ExpenseStateAsync(Boreas);

        foreach (var refused in new[] { await UpdateExpenseAsync(owner, opened, amount: "1.00"), await DeleteExpenseAsync(owner, BoreasExpense(11), Version(opened)) })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            var problem = await JsonAsync(refused);
            Code(problem).ShouldBe("expense/deleted");
            problem.GetProperty("title").GetString().ShouldBe("Bu gider silinmiş.");
        }

        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
    }

    [Fact]
    public async Task ParallelUpdates_OneWins_TotalsConsistent()
    {
        var owner = await AsAsync("sahip");
        var opened = Row(await ExpensesAsync(owner), BoreasExpense(11));
        var events = (await ExpenseEventsAsync(Boreas)).Count;
        await using var slow = SlowDatabase.On(Fixture.Factory);
        var clients = Enumerable.Range(0, 4).Select(_ => slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") })).ToList();

        var responses = await Task.WhenAll(clients.Select((c, i) => Task.Run(() =>
            UpdateExpenseAsync(owner with { Client = c }, opened, amount: $"{2000 + i}.00"))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(responses.Length - 1);
        clients.ForEach(c => c.Dispose());
        var amount = Row(await ExpensesAsync(owner), BoreasExpense(11)).GetProperty("amount").GetString()!;
        var total = (167_250.50m + decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture))
            .ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        Totals(await ExpensesAsync(owner)).Total.ShouldBe(total); // the winner's amount only, everywhere
        (await IncomeExpenseCardAsync(owner)).ShouldBe($"-{total} 0.00 {total} 5");
        (await ExpenseEventsAsync(Boreas)).Count.ShouldBe(events + 1);
    }

    [Fact]
    public async Task ParallelDeleteAndUpdate_SecondGetsDeleted()
    {
        // A-1: the delete wins (it runs first); the update, lost to it, answers "Bu gider silinmiş" — not "değişti".
        var owner = await AsAsync("sahip");
        var opened = Row(await ExpensesAsync(owner), BoreasExpense(11));
        await using var slow = SlowDatabase.On(Fixture.Factory);
        using var deleter = slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var updater = slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        var delete = Task.Run(() => DeleteExpenseAsync(owner with { Client = deleter }, BoreasExpense(11), Version(opened)));
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        var update = Task.Run(() => UpdateExpenseAsync(owner with { Client = updater }, opened, amount: "9.99"));
        var responses = await Task.WhenAll(delete, update);

        responses[0].StatusCode.ShouldBe(HttpStatusCode.NoContent);
        responses[1].StatusCode.ShouldBe(HttpStatusCode.Conflict);
        Code(await JsonAsync(responses[1])).ShouldBe("expense/deleted");
        await using var db = ContextFor(Boreas);
        (await db.Expenses.AnyAsync(e => e.Id == BoreasExpense(11))).ShouldBeFalse();
    }

    [Fact]
    public async Task CategoryDeleteVsExpenseAdd_OneWins()
    {
        // R3: both read "unused / exists" before either writes (SlowDatabase); the key lets only one through, and a
        // category in use is never deleted.
        var owner = await AsAsync("sahip");
        var other = CategoryNamed(await CategoriesAsync(owner), "Diğer");
        await using var slow = SlowDatabase.On(Fixture.Factory);
        using var adder = slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var deleter = slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        var responses = await Task.WhenAll(
            Task.Run(() => AddExpenseAsync(owner with { Client = adder }, Today, Id(other), "Yarış", "10.00")),
            Task.Run(() => DeleteCategoryAsync(owner with { Client = deleter }, Id(other), Version(other))));

        var (add, delete) = (responses[0], responses[1]);
        (add.StatusCode == HttpStatusCode.OK ^ delete.StatusCode == HttpStatusCode.OK).ShouldBeTrue($"add {add.StatusCode}, delete {delete.StatusCode}");
        await using var db = ContextFor(Boreas);
        var categoryLeft = await db.ExpenseCategories.AnyAsync(c => c.Id == Id(other));
        var expenses = await db.Expenses.CountAsync(e => e.CategoryId == Id(other));
        if (add.StatusCode == HttpStatusCode.OK)
        {
            delete.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            Code(await JsonAsync(delete)).ShouldBe("expense-category/in-use");
            categoryLeft.ShouldBeTrue();
            expenses.ShouldBe(1);
        }
        else
        {
            add.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            FieldErrors(await JsonAsync(add)).ShouldBe(new Dictionary<string, string> { ["categoryId"] = "Kategori bulunamadı." });
            categoryLeft.ShouldBeFalse();
            expenses.ShouldBe(0);
        }
    }
}
