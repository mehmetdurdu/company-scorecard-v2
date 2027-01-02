using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Expenses;
using ScoreCard.Domain.Expenses;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0007, Requirement 7 (AC-5; G4): the "Kategoriler" window's API.</summary>
public class ExpenseCategoryTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    [Fact]
    public async Task AddRename_NameShownOnPastExpenses()
    {
        var owner = await AsAsync("sahip");
        var window = await CategoriesAsync(owner);
        window.GetProperty("max").GetInt32().ShouldBe(50);
        window.GetProperty("categories").EnumerateArray().Select(c => $"{c.GetProperty("name").GetString()} {c.GetProperty("usage").GetInt32()}")
            .ShouldBe(["Diğer 0", "Kira 3", "Maaş 3", "Ofis 1", "Pazarlama 1", "Yazılım 3"]);

        var added = await AddCategoryAsync(owner, "  Seyahat ");
        added.StatusCode.ShouldBe(HttpStatusCode.OK);
        CategoryNamed(await JsonAsync(added), "Seyahat").GetProperty("usage").GetInt32().ShouldBe(0);

        var rent = CategoryNamed(window, "Kira");
        var renamed = await RenameCategoryAsync(owner, Id(rent), Version(rent), "Ofis kirası");
        renamed.StatusCode.ShouldBe(HttpStatusCode.OK);
        CategoryNamed(await JsonAsync(renamed), "Ofis kirası").GetProperty("usage").GetInt32().ShouldBe(3);

        // The new name on the category's past expenses too: October's and November's Kira.
        foreach (var month in new[] { "2026-10", "2026-11", "2026-12" })
        {
            Rows(await ExpensesAsync(owner, month)).ShouldContain(r => r.Contains(" Ofis kirası Ofis kirası ", StringComparison.Ordinal), month);
        }

        // A case-only rename of the same category is allowed: the name key stays its own.
        var renamedAgain = CategoryNamed(await CategoriesAsync(owner), "Ofis kirası");
        (await RenameCategoryAsync(owner, Id(renamedAgain), Version(renamedAgain), "OFİS KİRASI")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("kira")]
    [InlineData("KİRA")]
    [InlineData(" Kira ")]
    [InlineData("yazılım")]
    [InlineData("YAZILIM")]
    public async Task DuplicateName_TurkishCaseInsensitive_Rejected(string name)
    {
        var owner = await AsAsync("sahip");
        var before = await ExpenseStateAsync(Boreas);

        var refused = await AddCategoryAsync(owner, name);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        FieldErrors(await JsonAsync(refused)).ShouldBe(new Dictionary<string, string> { ["name"] = "Bu adla bir kategori zaten var." });
        var office = CategoryNamed(await CategoriesAsync(owner), "Ofis");
        (await RenameCategoryAsync(owner, Id(office), Version(office), name)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
    }

    [Fact]
    public async Task DuplicateName_DotlessIDiffers_Accepted()
    {
        // "ı" ≠ "i" under the Turkish rule: "Kıra" is not "Kira".
        var owner = await AsAsync("sahip");

        (await AddCategoryAsync(owner, "Kıra")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task NameOver40_Rejected()
    {
        var owner = await AsAsync("sahip");
        var before = await ExpenseStateAsync(Boreas);

        var refused = await AddCategoryAsync(owner, new string('a', 41));
        var empty = await AddCategoryAsync(owner, "   ");

        FieldErrors(await JsonAsync(refused)).ShouldBe(new Dictionary<string, string> { ["name"] = "Kategori adı en çok 40 karakter olabilir." });
        FieldErrors(await JsonAsync(empty)).ShouldBe(new Dictionary<string, string> { ["name"] = "Kategori adı zorunlu." });
        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
        (await AddCategoryAsync(owner, new string('a', 40))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Delete_UnusedOnly_UsedRejectedNothingChanges()
    {
        var owner = await AsAsync("sahip");
        var window = await CategoriesAsync(owner);
        var other = CategoryNamed(window, "Diğer");
        var rent = CategoryNamed(window, "Kira");

        var deleted = await DeleteCategoryAsync(owner, Id(other), Version(other));
        deleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(deleted)).GetProperty("categories").EnumerateArray().ShouldNotContain(c => c.GetProperty("name").GetString() == "Diğer");

        var before = await ExpenseStateAsync(Boreas);
        var refused = await DeleteCategoryAsync(owner, Id(rent), Version(rent));
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(refused);
        Code(problem).ShouldBe("expense-category/in-use");
        problem.GetProperty("title").GetString().ShouldBe("Kullanılan kategori silinemez.");
        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
    }

    [Fact]
    public async Task Limit50()
    {
        var owner = await AsAsync("sahip");
        for (var i = 7; i <= 49; i++)
        {
            (await AddCategoryAsync(owner, $"Kategori {i}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        // At 49, two adds at once: the trigger lets only one through (plan R4, A-5).
        await using var slow = SlowDatabase.On(Fixture.Factory);
        var clients = Enumerable.Range(0, 2).Select(_ => slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") })).ToList();
        var responses = await Task.WhenAll(clients.Select((c, i) => Task.Run(() => AddCategoryAsync(owner with { Client = c }, $"Yarış {i}"))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        var refused = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        Code(await JsonAsync(refused)).ShouldBe("expense-category/limit");
        clients.ForEach(c => c.Dispose());

        var over = await AddCategoryAsync(owner, "Elli bir");
        over.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(over)).GetProperty("title").GetString().ShouldBe("Kurum başına en çok 50 kategori olur.");
        await using var db = ContextFor(Boreas);
        (await db.ExpenseCategories.CountAsync()).ShouldBe(50);
        (await AddCategoryAsync(await AsAsync("sahip", 1), "Ege'de yer var")).StatusCode.ShouldBe(HttpStatusCode.OK); // per organization
    }

    [Fact]
    public async Task Limit50_DatabaseTrigger_RefusesThe51st()
    {
        // The second layer on its own: an insert outside the handler is refused by the trigger.
        await using (var db = ContextFor(Boreas))
        {
            for (var i = 7; i <= 50; i++)
            {
                db.ExpenseCategories.Add(ExpenseCategory.Create(Guid.CreateVersion7(), Boreas, $"K {i}", ApiFixture.Start));
            }

            await db.SaveChangesAsync();
        }

        await using var again = ContextFor(Boreas);
        again.ExpenseCategories.Add(ExpenseCategory.Create(Guid.CreateVersion7(), Boreas, "K 51", ApiFixture.Start));
        var error = await Should.ThrowAsync<DbUpdateException>(() => again.SaveChangesAsync());
        ExpenseAccess.Is(error, ExpenseAccess.CategoryLimitSqlState).ShouldBeTrue();
    }

    [Fact]
    public async Task Events_AddRenameDelete_ActorTimeNames_NotCorrection()
    {
        var finance = await AsAsync("finans");
        var financeId = await UserIdAsync("finans");
        var seeded = (await ExpenseEventsAsync(Boreas)).Count;

        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var added = CategoryNamed(await JsonAsync(await AddCategoryAsync(finance, "Seyahat")), "Seyahat");
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var renamed = CategoryNamed(await JsonAsync(await RenameCategoryAsync(finance, Id(added), Version(added), "Yol")), "Yol");
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        (await DeleteCategoryAsync(finance, Id(renamed), Version(renamed))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var events = (await ExpenseEventsAsync(Boreas)).Skip(seeded).ToList();
        events.Select(e => e.EventType).ShouldBe([ExpenseEvents.CategoryAdded, ExpenseEvents.CategoryRenamed, ExpenseEvents.CategoryDeleted]);
        events.ShouldAllBe(e => e.ActorUserId == financeId && e.EntityId == Id(added) && e.EntityType == ExpenseEvents.CategoryEntityType);
        events.Select(e => e.OccurredAt).ShouldBe([ApiFixture.Start.AddMinutes(1), ApiFixture.Start.AddMinutes(2), ApiFixture.Start.AddMinutes(3)]);
        events.Select(e => ExpenseEvents.ReadCategory(e.Data)).ShouldBe([
            new ExpenseCategoryEventData(null, "Seyahat"),
            new ExpenseCategoryEventData("Seyahat", "Yol"),
            new ExpenseCategoryEventData("Yol", null),
        ]);
        events.ShouldAllBe(e => !e.Data.Contains("pastPeriodCorrection", StringComparison.Ordinal)); // no amount changes (G4)
    }
}
