using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Expenses;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Helpers for the expense suites: speak the expenses API like the web app does. The seed (DemoSeeder, spec 0007 G8) on
/// 20.12.2026: Boreas' December = Kira ₺35.000 (1st), Maaş ₺120.000 (5th), Yazılım ₺4.250,50, Pazarlama ₺8.000 and Ofis
/// ₺1.180 (20th) = ₺168.430,50; November's Yazılım corrected to ₺3.900. Ege: Kira ₺22.000 and Maaş ₺65.000 a month.
/// </summary>
public abstract class ExpenseTest(ApiFixture fixture) : TargetTest(fixture)
{
    /// <summary>A seeded category of Boreas (or Ege): 1 Kira, 2 Maaş, 3 Yazılım, 4 Pazarlama, 5 Ofis, 6 Diğer.</summary>
    protected static Guid Category(int position, int organization = 0) => DemoSeeder.ExpenseCategoryId(organization, position);

    /// <summary>A seeded expense of Boreas: 1–3 October, 4–6 November, 7 Kira 1 Dec, 8 Maaş 5 Dec, 9–11 the 20th.</summary>
    protected static Guid BoreasExpense(int position) => DemoSeeder.ExpenseId(0, position);

    protected static async Task<JsonElement> ExpensesAsync(Session session, string? month = null, Guid? categoryId = null)
    {
        var response = await ListExpensesAsync(session, month, categoryId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await JsonAsync(response);
    }

    protected static Task<HttpResponseMessage> ListExpensesAsync(Session session, string? month = null, Guid? categoryId = null)
    {
        var query = new List<string>();
        if (month is not null)
        {
            query.Add($"month={month}");
        }

        if (categoryId is not null)
        {
            query.Add($"categoryId={categoryId}");
        }

        return SendAsync(session, HttpMethod.Get, "/api/expenses" + (query.Count > 0 ? "?" + string.Join('&', query) : string.Empty));
    }

    protected static Task<HttpResponseMessage> AddExpenseAsync(
        Session session, string? date = Today, Guid? categoryId = null, string? description = "Test gideri", string? amount = "100.00") =>
        SendAsync(session, HttpMethod.Post, "/api/expenses", new { date, categoryId = categoryId ?? Category(5), description, amount });

    /// <summary>Adds an expense and returns its row.</summary>
    protected static async Task<JsonElement> AddedAsync(
        Session session, string date = Today, Guid? categoryId = null, string description = "Test gideri", string amount = "100.00")
    {
        var response = await AddExpenseAsync(session, date, categoryId, description, amount);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await JsonAsync(response);
    }

    /// <summary>"Düzenle" → "Kaydet" with the row's values, some replaced, on the row's version (or the one given).</summary>
    protected static Task<HttpResponseMessage> UpdateExpenseAsync(
        Session session, JsonElement row, string? date = null, Guid? categoryId = null, string? description = null, string? amount = null,
        uint? version = null) =>
        SendAsync(session, HttpMethod.Put, $"/api/expenses/{Id(row)}", new
        {
            version = version ?? Version(row),
            date = date ?? row.GetProperty("date").GetString(),
            categoryId = categoryId ?? row.GetProperty("categoryId").GetGuid(),
            description = description ?? row.GetProperty("description").GetString(),
            amount = amount ?? row.GetProperty("amount").GetString(),
        });

    protected static Task<HttpResponseMessage> DeleteExpenseAsync(Session session, Guid id, uint version) =>
        SendWithBodyAsync(session, HttpMethod.Delete, $"/api/expenses/{id}", new { version });

    protected static async Task<JsonElement> CategoriesAsync(Session session) =>
        await JsonAsync(await SendAsync(session, HttpMethod.Get, "/api/expense-categories"));

    protected static Task<HttpResponseMessage> AddCategoryAsync(Session session, string? name) =>
        SendAsync(session, HttpMethod.Post, "/api/expense-categories", new { name });

    protected static Task<HttpResponseMessage> RenameCategoryAsync(Session session, Guid id, uint version, string? name) =>
        SendAsync(session, HttpMethod.Put, $"/api/expense-categories/{id}", new { version, name });

    protected static Task<HttpResponseMessage> DeleteCategoryAsync(Session session, Guid id, uint version) =>
        SendWithBodyAsync(session, HttpMethod.Delete, $"/api/expense-categories/{id}", new { version });

    /// <summary>A category of the window by name.</summary>
    protected static JsonElement CategoryNamed(JsonElement categories, string name) =>
        categories.GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);

    /// <summary>A row of the list by id.</summary>
    protected static JsonElement Row(JsonElement list, Guid id) =>
        list.GetProperty("rows").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id);

    /// <summary>The list's rows as "date category description amount", in list order.</summary>
    protected static IReadOnlyList<string> Rows(JsonElement list) =>
        list.GetProperty("rows").EnumerateArray()
            .Select(r => $"{r.GetProperty("date").GetString()} {r.GetProperty("categoryName").GetString()} {r.GetProperty("description").GetString()} {r.GetProperty("amount").GetString()}")
            .ToList();

    protected static (string Total, int Count) Totals(JsonElement list) =>
        (list.GetProperty("total").GetString()!, list.GetProperty("count").GetInt32());

    /// <summary>The field errors of a 400, field → first message.</summary>
    protected static IReadOnlyDictionary<string, string> FieldErrors(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value[0].GetString()!, StringComparer.Ordinal);

    /// <summary>The expense and expense-category events of an organization, oldest first (the time, then the id).</summary>
    protected async Task<IReadOnlyList<Domain.Events.EventLogEntry>> ExpenseEventsAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return await db.EventLog.AsNoTracking()
            .Where(e => e.EntityType == ExpenseEvents.EntityType || e.EntityType == ExpenseEvents.CategoryEntityType)
            .OrderBy(e => e.OccurredAt).ThenBy(e => e.Id)
            .ToListAsync();
    }

    /// <summary>The organization's expenses, categories and expense events: what a refused write must leave as it was.</summary>
    protected async Task<string> ExpenseStateAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        var expenses = await db.Expenses.AsNoTracking().OrderBy(e => e.Id)
            .Select(e => $"{e.Id} {e.Date} {e.CategoryId} {e.Description} {e.Amount} {e.Version}").ToListAsync();
        var categories = await db.ExpenseCategories.AsNoTracking().OrderBy(c => c.Id).Select(c => $"{c.Id} {c.Name} {c.Version}").ToListAsync();
        var events = (await ExpenseEventsAsync(tenant)).Count;
        return string.Join('\n', expenses.Concat(categories).Append($"events {events}"));
    }

    protected static async Task<JsonElement> ScorecardAsync(Session session) =>
        await JsonAsync(await SendAsync(session, HttpMethod.Get, "/api/scorecard"));

    /// <summary>The scorecard's expense breakdown as "category amount percent[<]".</summary>
    protected static IReadOnlyList<string> Breakdown(JsonElement scorecard) =>
        scorecard.GetProperty("expenseBreakdown").EnumerateArray()
            .Select(b => $"{b.GetProperty("category").GetString()} {b.GetProperty("amount").GetString()} {b.GetProperty("percent").GetInt64()}"
                         + (b.GetProperty("belowOne").GetBoolean() ? "<" : string.Empty))
            .ToList();

    /// <summary>The income − expense card as "value income expense count".</summary>
    protected static async Task<string> IncomeExpenseCardAsync(Session session)
    {
        var card = await CardAsync(session, "month-income-minus-expense");
        return $"{card.GetProperty("value").GetString()} {card.GetProperty("income").GetString()} {card.GetProperty("expense").GetString()} {card.GetProperty("count").GetInt32()}";
    }

    private static async Task<HttpResponseMessage> SendWithBodyAsync(Session session, HttpMethod method, string url, object body)
    {
        var request = Authorized(method, url, session.AccessToken);
        request.Content = JsonContent.Create(body);
        return await session.Client.SendAsync(request);
    }
}

/// <summary>Spec 0007, Requirements 1–6, 11 (AC-1…AC-4): the expenses screen's API.</summary>
public class ExpenseEndpointsTests(ApiFixture fixture) : ExpenseTest(fixture)
{
    [Fact]
    public async Task AddAndList_MonthTotalCount_NewestFirst()
    {
        var finance = await AsAsync("finans");
        var seeded = await ExpensesAsync(finance);
        seeded.GetProperty("month").GetString().ShouldBe("2026-12");
        seeded.GetProperty("today").GetString().ShouldBe(Today);
        Totals(seeded).ShouldBe(("168430.50", 5));
        seeded.GetProperty("categories").EnumerateArray().Select(c => c.GetProperty("name").GetString())
            .ShouldBe(["Diğer", "Kira", "Maaş", "Ofis", "Pazarlama", "Yazılım"]); // Turkish name order

        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var added = await AddedAsync(finance, "2026-12-20", Category(6), "Kargo", "250.25");
        added.GetProperty("categoryName").GetString().ShouldBe("Diğer");
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        await AddedAsync(finance, "2026-12-03", Category(6), "Taksi", "80.00");

        var list = await ExpensesAsync(finance);
        Rows(list).ShouldBe([
            "2026-12-20 Diğer Kargo 250.25", // the same date: the last added first (Requirement 1)
            "2026-12-20 Ofis Ofis malzemeleri 1180.00",
            "2026-12-20 Pazarlama Reklam kampanyası 8000.00",
            "2026-12-20 Yazılım Yazılım abonelikleri 4250.50",
            "2026-12-05 Maaş Maaşlar 120000.00",
            "2026-12-03 Diğer Taksi 80.00",
            "2026-12-01 Kira Ofis kirası 35000.00",
        ]);
        Totals(list).ShouldBe(("168760.75", 7));

        // An earlier month: its own expenses only — November holds the correction (₺3.900).
        var november = await ExpensesAsync(finance, "2026-11");
        Totals(november).ShouldBe(("158900.00", 3));
        Rows(november)[0].ShouldBe("2026-11-20 Yazılım Yazılım abonelikleri 3900.00");
    }

    [Fact]
    public async Task MonthWindow_2000ToCurrent_OtherRejected()
    {
        var owner = await AsAsync("sahip");
        var list = await ExpensesAsync(owner);
        list.GetProperty("earliestMonth").GetString().ShouldBe("2000-01");
        list.GetProperty("currentMonth").GetString().ShouldBe("2026-12");
        Totals(await ExpensesAsync(owner, "2000-01")).ShouldBe(("0.00", 0));

        foreach (var month in new[] { "1999-12", "2027-01", "2026-13", "december", "2026-1" })
        {
            var refused = await ListExpensesAsync(owner, month);
            refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity, month);
            Code(await JsonAsync(refused)).ShouldBe("expense/month-out-of-window");
        }

        // R7: 31.12.2026 21:30 UTC is 1 January 2027 in Istanbul — the current month, today and the date bound move.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero));
        owner = await AsAsync("sahip");
        var january = await ExpensesAsync(owner);
        january.GetProperty("month").GetString().ShouldBe("2027-01");
        january.GetProperty("today").GetString().ShouldBe("2027-01-01");
        Totals(january).ShouldBe(("0.00", 0));
        (await AddExpenseAsync(owner, "2027-01-01")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await AddExpenseAsync(owner, "2027-01-02")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CategoryFilter_ListAndTotal()
    {
        var owner = await AsAsync("sahip");
        await AddedAsync(owner, "2026-12-10", Category(2), "Prim", "5000.00");

        var salaries = await ExpensesAsync(owner, "2026-12", Category(2));

        salaries.GetProperty("categoryId").GetGuid().ShouldBe(Category(2));
        Rows(salaries).ShouldBe(["2026-12-10 Maaş Prim 5000.00", "2026-12-05 Maaş Maaşlar 120000.00"]);
        Totals(salaries).ShouldBe(("125000.00", 2));
        Totals(await ExpensesAsync(owner, "2026-12", Category(6))).ShouldBe(("0.00", 0));
        Totals(await ExpensesAsync(owner, "2026-12")).ShouldBe(("173430.50", 6)); // "Tümü": the filter is gone
    }

    [Fact]
    public async Task InvalidInput_FieldErrorsInOneResponse_NothingSaved()
    {
        var owner = await AsAsync("sahip");
        var before = await ExpenseStateAsync(Boreas);

        var all = await SendAsync(owner, HttpMethod.Post, "/api/expenses", new { date = "2026-12-21", categoryId = (Guid?)null, description = " ", amount = "0" });

        all.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        FieldErrors(await JsonAsync(all)).ShouldBe(new Dictionary<string, string>
        {
            ["date"] = "Tarih bugünden sonra olamaz.",
            ["categoryId"] = "Kategori seçin.",
            ["description"] = "Açıklama zorunlu.",
            ["amount"] = "Tutar en az ₺0,01 olmalı.",
        }, ignoreOrder: true);

        var cases = new (string? Date, string? Description, string? Amount, string Field, string Message)[]
        {
            (Today, "x", "-0.01", "amount", "Tutar en az ₺0,01 olmalı."),
            (Today, "x", "1000000000000.00", "amount", "Tutar en fazla ₺999.999.999.999,99 olabilir."),
            (Today, "x", "10.005", "amount", "Tutar en fazla iki ondalık hane içerebilir."),
            (Today, "x", "on bin", "amount", "Tutar bir sayı olmalı."),
            (Today, "x", null, "amount", "Tutar bir sayı olmalı."),
            ("1999-12-31", "x", "1", "date", "Tarih 01.01.2000'den önce olamaz."),
            ("20.12.2026", "x", "1", "date", "Tarih zorunlu."),
            (Today, new string('a', 201), "1", "description", "Açıklama en çok 200 karakter olabilir."),
        };
        foreach (var (date, description, amount, field, message) in cases)
        {
            var refused = await AddExpenseAsync(owner, date, Category(5), description, amount);
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest, $"{field} {amount} {date}");
            FieldErrors(await JsonAsync(refused)).ShouldBe(new Dictionary<string, string> { [field] = message });
        }

        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
    }

    [Fact]
    public async Task Bounds_Accepted()
    {
        var owner = await AsAsync("sahip");

        var smallest = await AddedAsync(owner, "2000-01-01", Category(6), "En küçük", "0.01");
        var largest = await AddedAsync(owner, Today, Category(6), new string('a', 200), "999999999999.99");
        var padded = await AddedAsync(owner, Today, Category(6), "  Kırpılan  ", "1.10");

        smallest.GetProperty("amount").GetString().ShouldBe("0.01");
        largest.GetProperty("amount").GetString().ShouldBe("999999999999.99"); // numeric(14,2): no kuruş lost
        padded.GetProperty("description").GetString().ShouldBe("Kırpılan");
        Totals(await ExpensesAsync(owner, "2000-01")).ShouldBe(("0.01", 1));
        Totals(await ExpensesAsync(owner)).Total.ShouldBe("1000000168431.59");
    }

    [Fact]
    public async Task Update_NewValuesEverywhere()
    {
        var owner = await AsAsync("sahip");
        var office = Row(await ExpensesAsync(owner), BoreasExpense(11)); // Ofis ₺1.180, 20.12

        var updated = await UpdateExpenseAsync(owner, office, date: "2026-12-18", categoryId: Category(6), description: "Kırtasiye", amount: "1180.40");

        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = await JsonAsync(updated);
        Version(row).ShouldNotBe(Version(office));
        var list = await ExpensesAsync(owner);
        Rows(list).ShouldContain("2026-12-18 Diğer Kırtasiye 1180.40");
        Totals(list).ShouldBe(("168430.90", 5));
        (await IncomeExpenseCardAsync(owner)).ShouldBe("-168430.90 0.00 168430.90 5");
        Breakdown(await ScorecardAsync(owner)).ShouldContain("Diğer 1180.40 0<");
        Breakdown(await ScorecardAsync(owner)).ShouldNotContain(b => b.StartsWith("Ofis ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Update_Unchanged_NoEvent()
    {
        var owner = await AsAsync("sahip");
        var rent = Row(await ExpensesAsync(owner), BoreasExpense(7));
        var before = await ExpenseStateAsync(Boreas);

        var same = await UpdateExpenseAsync(owner, rent, description: "  Ofis kirası ");

        same.StatusCode.ShouldBe(HttpStatusCode.OK);
        Version(await JsonAsync(same)).ShouldBe(Version(rent));
        (await ExpenseStateAsync(Boreas)).ShouldBe(before);
    }

    [Fact]
    public async Task Delete_GoneFromListTotalCardBreakdown()
    {
        var owner = await AsAsync("sahip");
        var marketing = Row(await ExpensesAsync(owner), BoreasExpense(10)); // Pazarlama ₺8.000

        var deleted = await DeleteExpenseAsync(owner, BoreasExpense(10), Version(marketing));

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var list = await ExpensesAsync(owner);
        list.GetProperty("rows").EnumerateArray().ShouldNotContain(r => r.GetProperty("id").GetGuid() == BoreasExpense(10));
        Totals(list).ShouldBe(("160430.50", 4));
        Totals(await ExpensesAsync(owner, "2026-12", Category(4))).ShouldBe(("0.00", 0));
        (await IncomeExpenseCardAsync(owner)).ShouldBe("-160430.50 0.00 160430.50 4");
        Breakdown(await ScorecardAsync(owner)).ShouldNotContain(b => b.StartsWith("Pazarlama", StringComparison.Ordinal));
        await using var db = ContextFor(Boreas);
        (await db.Expenses.AnyAsync(e => e.Id == BoreasExpense(10))).ShouldBeFalse(); // for good (G3)
    }

    [Fact]
    public async Task Events_AddChangeDelete_OldNewActor_PastPeriodFlagged()
    {
        var finance = await AsAsync("finans");
        var financeId = await UserIdAsync("finans");
        var seeded = (await ExpenseEventsAsync(Boreas)).Count;

        // A first entry into an ended month (October) is not a correction (Requirement 6).
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var october = await AddedAsync(finance, "2026-10-15", Category(6), "Eski fatura", "500.00");
        // A change in the current month is not one either.
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var office = Row(await ExpensesAsync(finance), BoreasExpense(11));
        (await UpdateExpenseAsync(finance, office, amount: "1200.00")).StatusCode.ShouldBe(HttpStatusCode.OK);
        // A date moved from October into November touches both ended months.
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        (await UpdateExpenseAsync(finance, october, date: "2026-11-02")).StatusCode.ShouldBe(HttpStatusCode.OK);
        // Deleting November's Kira: a correction of November.
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var rent = Row(await ExpensesAsync(finance, "2026-11"), BoreasExpense(4));
        (await DeleteExpenseAsync(finance, BoreasExpense(4), Version(rent))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var events = (await ExpenseEventsAsync(Boreas)).Skip(seeded).ToList();
        events.Select(e => e.EventType).ShouldBe([ExpenseEvents.Added, ExpenseEvents.Changed, ExpenseEvents.Changed, ExpenseEvents.Deleted]);
        events.ShouldAllBe(e => e.ActorUserId == financeId);
        events.Select(e => e.OccurredAt).ShouldBe([.. Enumerable.Range(1, 4).Select(m => ApiFixture.Start.AddMinutes(m))]);
        var data = events.Select(e => ExpenseEvents.Read(e.Data)).ToList();

        data[0].Old.ShouldBeNull();
        data[0].New!.ShouldBe(new ExpenseEventValues(new DateOnly(2026, 10, 15), Category(6), "Diğer", "Eski fatura", 500m));
        data[0].PastPeriodCorrection.ShouldBeFalse();

        data[1].Old!.Amount.ShouldBe(1180m);
        data[1].New!.Amount.ShouldBe(1200m);
        data[1].PastPeriodCorrection.ShouldBeFalse();
        data[1].CorrectedPeriods.ShouldBeEmpty();

        data[2].Old!.Date.ShouldBe(new DateOnly(2026, 10, 15));
        data[2].New!.Date.ShouldBe(new DateOnly(2026, 11, 2));
        data[2].PastPeriodCorrection.ShouldBeTrue();
        data[2].CorrectedPeriods.ShouldBe(["2026-10", "2026-11"]);

        data[3].Old!.ShouldBe(new ExpenseEventValues(new DateOnly(2026, 11, 1), Category(1), "Kira", "Ofis kirası", 35_000m));
        data[3].New.ShouldBeNull();
        data[3].CorrectedPeriods.ShouldBe(["2026-11"]);
        data.ShouldAllBe(d => !d.Seed);
    }
}
