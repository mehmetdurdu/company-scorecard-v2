using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-1, AC-4, AC-5, AC-6, AC-10, AC-11 over HTTP.</summary>
public class QuoteEndpointsTests(ApiFixture fixture) : QuoteTest(fixture)
{
    [Fact]
    public async Task OpenQuote_ExistingCustomer_DraftR0NumberedOwnedBySales()
    {
        var sales = await AsAsync("satis");
        var salesId = await UserIdAsync("satis");
        var customers = await JsonAsync(await SendAsync(sales, HttpMethod.Get, "/api/customers?q=VEGA"));
        var customer = customers.GetProperty("options")[0];

        var response = await OpenAsync(sales, new
        {
            customerId = customer.GetProperty("id").GetGuid(),
            title = "Konveyör hattı genişletme",
            amount = "250000.50",
            scopeNote = "İki hat, montaj dahil.",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var quote = await JsonAsync(response);
        quote.GetProperty("number").GetString().ShouldBe("TKF-2026-007"); // six seeded quotes before it
        quote.GetProperty("status").GetString().ShouldBe("Draft");
        quote.GetProperty("currentRevision").GetString().ShouldBe("R0");
        quote.GetProperty("currentAmount").GetString().ShouldBe("250000.50");
        quote.GetProperty("ownerUserId").GetGuid().ShouldBe(salesId);
        quote.GetProperty("customerTitle").GetString().ShouldBe("Vega Lojistik A.Ş.");
        quote.GetProperty("validUntil").GetString().ShouldBe("2027-01-19"); // default: today + 30
        quote.GetProperty("canEdit").GetBoolean().ShouldBeTrue();

        var pipeline = await JsonAsync(await SendAsync(sales, HttpMethod.Get, "/api/quotes"));
        pipeline.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(Id(quote)); // open first, latest change first
    }

    [Fact]
    public async Task OpenQuote_SalesNamingAnotherOwner_Forbidden()
    {
        var sales = await AsAsync("satis");
        var owner = await UserIdAsync("sahip");

        var response = await OpenAsync(sales, new { newCustomerTitle = "Yeni A.Ş.", title = "x", amount = "10", ownerUserId = owner });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OpenQuote_OwnerAssignsSales_AndCannotAssignFinance()
    {
        var owner = await AsAsync("sahip");
        var quote = await OpenForAsync(owner, owner: await UserIdAsync("satis"));
        quote.GetProperty("ownerName").GetString().ShouldBe("Aslı Demir");

        var finance = await OpenAsync(owner, new { newCustomerTitle = "Başka A.Ş.", title = "x", amount = "10", ownerUserId = await UserIdAsync("finans") });
        finance.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(finance)).GetProperty("errors").TryGetProperty("ownerUserId", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task AddRevision_InDraftAndInRevision_NextNumberBecomesCurrent_PreviousKept()
    {
        var owner = await AsAsync("sahip");
        var quote = await OpenForAsync(owner, amount: "100000.00");

        var r1 = await ReviseAsync(owner, quote, "95000.25", "İndirim");
        r1.StatusCode.ShouldBe(HttpStatusCode.OK);
        var revised = await JsonAsync(r1);
        revised.GetProperty("currentRevision").GetString().ShouldBe("R1");
        revised.GetProperty("currentAmount").GetString().ShouldBe("95000.25");
        var chain = revised.GetProperty("revisions").EnumerateArray().ToList();
        chain.Select(r => r.GetProperty("label").GetString()).ShouldBe(["R0", "R1"]);
        chain[0].GetProperty("amount").GetString().ShouldBe("100000.00");

        // Seeded quote 3 is REVİZYONDA at R2.
        var inRevision = await GetQuoteAsync(owner, BoreasQuote(3));
        var r3 = await JsonAsync(await ReviseAsync(owner, inRevision, "1800000"));
        r3.GetProperty("currentRevision").GetString().ShouldBe("R3");
        r3.GetProperty("revisions").GetArrayLength().ShouldBe(4);
    }

    [Fact]
    public async Task AddRevision_SentOrFinal_Rejected_QuoteUnchanged()
    {
        var owner = await AsAsync("sahip");
        var sent = await GetQuoteAsync(owner, BoreasQuote(4));
        var won = await GetQuoteAsync(owner, BoreasQuote(1));

        var toSent = await ReviseAsync(owner, sent, "1000");
        var toWon = await ReviseAsync(owner, won, "1000");

        toSent.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        Code(await JsonAsync(toSent)).ShouldBe("quote/revision-not-allowed");
        toWon.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(toWon);
        Code(problem).ShouldBe("quote/closed");
        problem.GetProperty("title").GetString().ShouldBe("Teklif sonuçlanmış, değiştirilemez.");
        (await GetQuoteAsync(owner, BoreasQuote(4))).GetProperty("revisions").GetArrayLength().ShouldBe(1);
        (await GetQuoteAsync(owner, BoreasQuote(1))).GetProperty("revisions").GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task Win_ShowsAwaitingJob_NoJobCreated()
    {
        var owner = await AsAsync("sahip");
        var quote = await OpenForAsync(owner);
        var sent = await JsonAsync(await TransitionAsync(owner, quote, "Send"));

        var response = await TransitionAsync(owner, sent, "Win");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var won = await JsonAsync(response);
        won.GetProperty("status").GetString().ShouldBe("Won"); // the panel shows "İş açılışı bekliyor" for Won
        won.GetProperty("canEdit").GetBoolean().ShouldBeFalse();
        won.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null); // awaiting a job (spec 0003): "İş aç" opens it
        won.GetProperty("canOpenJob").GetBoolean().ShouldBeTrue();
        await using var db = ContextFor(Boreas);
        var wonId = won.GetProperty("id").GetGuid();
        (await db.Jobs.CountAsync(j => j.SourceQuoteId == wonId)).ShouldBe(0); // winning opens no job by itself (B-13)
    }

    [Fact]
    public async Task Transition_InvalidOrLossWithoutReason_Rejected_QuoteUnchanged()
    {
        var owner = await AsAsync("sahip");
        var draft = await OpenForAsync(owner);

        var win = await TransitionAsync(owner, draft, "Win");
        win.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        Code(await JsonAsync(win)).ShouldBe("quote/invalid-transition");

        var sent = await JsonAsync(await TransitionAsync(owner, draft, "Send"));
        var lose = await TransitionAsync(owner, sent, "Lose");
        lose.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(lose)).GetProperty("errors").TryGetProperty("lossReason", out _).ShouldBeTrue();

        var unchanged = await GetQuoteAsync(owner, Id(draft));
        unchanged.GetProperty("status").GetString().ShouldBe("Sent");
        unchanged.GetProperty("version").GetUInt32().ShouldBe(Version(sent));

        var lost = await JsonAsync(await TransitionAsync(owner, sent, "Lose", "Competitor"));
        lost.GetProperty("lossReason").GetString().ShouldBe("Competitor");
        var again = await TransitionAsync(owner, lost, "StartRevision");
        Code(await JsonAsync(again)).ShouldBe("quote/closed");
    }

    [Fact]
    public async Task EveryWrite_AppendsEventWithActorAndTime()
    {
        var owner = await AsAsync("sahip");
        var ownerId = await UserIdAsync("sahip");
        var salesId = await UserIdAsync("satis");
        var sales = await AsAsync("satis");
        // The Owner opens a quote for Sales: the actor of each event is whoever acted, never the responsible user.
        var quote = await OpenForAsync(owner, owner: salesId);
        Fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        quote = await JsonAsync(await ReviseAsync(owner, quote, "90000"));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        quote = await JsonAsync(await TransitionAsync(sales, quote, "Send"));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        quote = await JsonAsync(await ReassignAsync(owner, quote, ownerId));

        await using var db = ContextFor(Boreas);
        var quoteId = Id(quote);
        var events = await db.EventLog.Where(e => e.EntityId == quoteId).OrderBy(e => e.OccurredAt).ToListAsync();

        events.Select(e => e.EventType).ShouldBe(["quote.opened", "quote.revision-added", "quote.status-changed", "quote.owner-changed"]);
        events.Select(e => e.ActorUserId).ShouldBe([ownerId, ownerId, salesId, ownerId]);
        events.ShouldAllBe(e => e.TenantId == Boreas);
        events[0].OccurredAt.ShouldBe(ApiFixture.Start);
        events[1].OccurredAt.ShouldBe(ApiFixture.Start.AddMinutes(5));
        events[3].OccurredAt.ShouldBe(ApiFixture.Start.AddMinutes(7));
        using var change = JsonDocument.Parse(events[2].Data);
        change.RootElement.GetProperty("from").GetString().ShouldBe("Draft");
        change.RootElement.GetProperty("to").GetString().ShouldBe("Sent");
    }

    [Fact]
    public async Task Owner_FromOtherTenant_NotFound()
    {
        var owner = await AsAsync("sahip");
        var egeSales = await UserIdAsync("satis", 1);

        var open = await OpenAsync(owner, new { newCustomerTitle = "Sınır A.Ş.", title = "x", amount = "10", ownerUserId = egeSales });
        var reassign = await ReassignAsync(owner, await GetQuoteAsync(owner, BoreasQuote(4)), egeSales);

        open.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        reassign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetQuoteAsync(owner, BoreasQuote(4))).GetProperty("ownerUserId").GetGuid().ShouldBe(await UserIdAsync("satis"));
    }

    public static TheoryData<string, object> InvalidBodies => new()
    {
        { "title", new { newCustomerTitle = "A", title = "", amount = "10" } },
        { "title", new { newCustomerTitle = "A", title = new string('x', 201), amount = "10" } },
        { "customer", new { title = "x", amount = "10" } },
        { "customerTitle", new { newCustomerTitle = new string('x', 201), title = "x", amount = "10" } },
        { "customerContact", new { newCustomerTitle = "A", newCustomerContact = new string('x', 201), title = "x", amount = "10" } },
        { "amount", new { newCustomerTitle = "A", title = "x", amount = "0" } },
        { "amount", new { newCustomerTitle = "A", title = "x", amount = "-5" } },
        { "amount", new { newCustomerTitle = "A", title = "x", amount = "1000000000000" } },
        { "amount", new { newCustomerTitle = "A", title = "x", amount = "on bin" } },
        { "amount", new { newCustomerTitle = "A", title = "x", amount = "10.555" } },
        { "scopeNote", new { newCustomerTitle = "A", title = "x", amount = "10", scopeNote = new string('x', 2001) } },
        { "validUntil", new { newCustomerTitle = "A", title = "x", amount = "10", validUntil = "2026-12-19" } },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task InvalidInput_FieldErrors(string field, object body)
    {
        var owner = await AsAsync("sahip");

        var response = await OpenAsync(owner, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("errors").TryGetProperty(field, out var messages).ShouldBeTrue(field);
        messages[0].GetString().ShouldNotBeNullOrWhiteSpace();
        await using var db = ContextFor(Boreas);
        (await db.Quotes.CountAsync()).ShouldBe(7); // nothing saved, no number burned (the seed holds 7 since spec 0003)
    }

    [Fact]
    public async Task BoundaryValues_Accepted_StoredWithoutLoss()
    {
        var owner = await AsAsync("sahip");

        var max = await OpenAsync(owner, new
        {
            newCustomerTitle = new string('M', 200),
            newCustomerContact = "  " + new string('c', 200) + "  ",
            title = new string('T', 200),
            amount = "999999999999.00",
            scopeNote = new string('n', 2000),
            validUntil = "2026-12-20",
        });
        var min = await OpenAsync(owner, new { newCustomerTitle = "Küçük A.Ş.", title = "x", amount = 1 });
        var cents = await OpenAsync(owner, new { newCustomerTitle = "Kuruş A.Ş.", title = "x", amount = "1234567.89" });

        max.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(max)).GetProperty("currentAmount").GetString().ShouldBe("999999999999.00");
        (await JsonAsync(min)).GetProperty("currentAmount").GetString().ShouldBe("1.00");
        (await JsonAsync(cents)).GetProperty("currentAmount").GetString().ShouldBe("1234567.89");
        await using var db = ContextFor(Boreas);
        (await db.Customers.SingleAsync(c => c.Title == new string('M', 200))).Contact.ShouldBe(new string('c', 200));
        (await db.Customers.SingleAsync(c => c.Title == "Küçük A.Ş.")).Contact.ShouldBeNull();
    }

    [Fact]
    public async Task AddRevision_NotANumber_FieldError()
    {
        var owner = await AsAsync("sahip");
        var quote = await OpenForAsync(owner);

        var response = await ReviseAsync(owner, quote, "yüz bin");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("errors").GetProperty("amount")[0].GetString().ShouldBe("Tutar bir sayı olmalı.");
    }

    [Fact]
    public async Task GetQuote_ExpiredOpenQuote_FlaggedExpired()
    {
        var owner = await AsAsync("sahip");

        var expired = await GetQuoteAsync(owner, BoreasQuote(5)); // seeded: valid until three days ago
        var fresh = await GetQuoteAsync(owner, BoreasQuote(4));

        expired.GetProperty("expired").GetBoolean().ShouldBeTrue();
        fresh.GetProperty("expired").GetBoolean().ShouldBeFalse();
    }
}
