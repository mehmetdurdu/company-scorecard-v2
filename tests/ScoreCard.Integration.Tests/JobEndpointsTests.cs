using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-4, AC-6, AC-7, AC-11 (writes), AC-12: direct jobs, closing, the event log, input rules.</summary>
public class JobEndpointsTests(ApiFixture fixture) : JobTest(fixture)
{
    [Fact]
    public async Task Direct_ExistingAndNewCustomer()
    {
        var owner = await AsAsync("sahip");

        var existing = await OpenDirectForAsync(owner, "vega", "120000.50");
        var created = await JsonAsync(await OpenDirectAsync(owner, new
        {
            newCustomerTitle = "  Yeni Müşteri A.Ş. ",
            newCustomerContact = "ayse@yeni.example",
            title = "Doğrudan sözleşme",
            amount = "1.234.567,00".Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), // the form sends the parsed value
            startDate = "2027-02-01",
        }));

        existing.GetProperty("customerTitle").GetString().ShouldBe("Vega Lojistik A.Ş.");
        existing.GetProperty("contractAmount").GetString().ShouldBe("120000.50");
        existing.GetProperty("sourceQuoteId").ValueKind.ShouldBe(JsonValueKind.Null);
        existing.GetProperty("number").GetString().ShouldBe("İŞ-005");
        created.GetProperty("number").GetString().ShouldBe("İŞ-006");
        created.GetProperty("customerTitle").GetString().ShouldBe("Yeni Müşteri A.Ş.");
        created.GetProperty("contractAmount").GetString().ShouldBe("1234567.00");
        created.GetProperty("startDate").GetString().ShouldBe("2027-02-01"); // a contract starting later is accepted
        created.GetProperty("status").GetString().ShouldBe("Active");
        await using var db = ContextFor(Boreas);
        (await db.Customers.SingleAsync(c => c.Title == "Yeni Müşteri A.Ş.")).Contact.ShouldBe("ayse@yeni.example");
    }

    [Theory]
    [InlineData("  vega lojistik a.ş. ")]
    [InlineData("VEGA LOJİSTİK A.Ş.")]
    [InlineData("Vega Lojıstık A.Ş.")]
    public async Task Direct_TitleVariant_SuggestsExisting(string variant)
    {
        var owner = await AsAsync("sahip");

        var response = await OpenDirectAsync(owner, new { newCustomerTitle = variant, title = "x", amount = "10", startDate = Today });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("customer/duplicate");
        problem.GetProperty("errors").GetProperty("customerTitle")[0].GetString().ShouldBe("Vega Lojistik A.Ş.");
        (await JobCountAsync(Boreas)).ShouldBe(4);
        (await JsonAsync(await OpenDirectAsync(owner, new { newCustomerTitle = "Başka A.Ş.", title = "x", amount = "10", startDate = Today })))
            .GetProperty("number").GetString().ShouldBe("İŞ-005"); // the refused opening burned no number
    }

    [Fact]
    public async Task Transitions_CompleteCancelWithAndWithoutNote_FinalRejected()
    {
        var owner = await AsAsync("sahip");
        var toComplete = await OpenDirectForAsync(owner);
        var toCancelWithNote = await OpenDirectForAsync(owner);
        var toCancel = await OpenDirectForAsync(owner);

        var completed = await JsonAsync(await TransitionJobAsync(owner, toComplete, "Complete"));
        var cancelledWithNote = await JsonAsync(await TransitionJobAsync(owner, toCancelWithNote, "Cancel", "  Müşteri projeyi durdurdu.  "));
        var cancelled = await JsonAsync(await TransitionJobAsync(owner, toCancel, "Cancel"));

        completed.GetProperty("status").GetString().ShouldBe("Completed");
        completed.GetProperty("closedOn").GetString().ShouldBe(Today);
        completed.GetProperty("closedBy").GetString().ShouldBe("Selim Boreas");
        completed.GetProperty("canEdit").GetBoolean().ShouldBeFalse();
        cancelledWithNote.GetProperty("status").GetString().ShouldBe("Cancelled");
        cancelledWithNote.GetProperty("cancelNote").GetString().ShouldBe("Müşteri projeyi durdurdu.");
        cancelled.GetProperty("cancelNote").ValueKind.ShouldBe(JsonValueKind.Null);

        foreach (var (final, action) in new[] { (completed, "Complete"), (completed, "Cancel"), (cancelled, "Complete"), (cancelled, "Cancel") })
        {
            var refused = await TransitionJobAsync(owner, final, action);
            refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            var problem = await JsonAsync(refused);
            Code(problem).ShouldBe("job/closed");
            problem.GetProperty("title").GetString().ShouldBe("İş sonuçlanmış, değiştirilemez.");
        }

        (await GetJobAsync(owner, Id(completed))).GetProperty("status").GetString().ShouldBe("Completed");
        (await GetJobAsync(owner, Id(cancelled))).GetProperty("status").GetString().ShouldBe("Cancelled");
        (await GetJobAsync(owner, BoreasJob(2))).GetProperty("canEdit").GetBoolean().ShouldBeFalse(); // seeded TAMAMLANDI
    }

    [Fact]
    public async Task EveryWrite_AppendsEventWithActorAndTime()
    {
        var owner = await AsAsync("sahip");
        var ownerId = await UserIdAsync("sahip");
        var fromQuote = await JsonAsync(await OpenFromQuoteAsync(owner, AwaitingQuote));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        await TransitionJobAsync(owner, fromQuote, "Cancel", "Erteleme");
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        var direct = await JsonAsync(await OpenDirectAsync(owner, new { newCustomerTitle = "Olay A.Ş.", title = "x", amount = "10", startDate = Today }));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        await TransitionJobAsync(owner, direct, "Complete");

        await using var db = ContextFor(Boreas);
        var (first, second) = (Id(fromQuote), Id(direct));
        var events = await db.EventLog.Where(e => e.EntityId == first || e.EntityId == second).OrderBy(e => e.OccurredAt).ToListAsync();

        events.Select(e => e.EventType).ShouldBe(["job.opened", "job.status-changed", "job.opened", "job.status-changed"]);
        events.ShouldAllBe(e => e.ActorUserId == ownerId && e.TenantId == Boreas && e.EntityType == "job");
        events.Select(e => e.OccurredAt).ShouldBe([ApiFixture.Start, ApiFixture.Start.AddMinutes(5), ApiFixture.Start.AddMinutes(6), ApiFixture.Start.AddMinutes(7)]);
        using (var opened = JsonDocument.Parse(events[0].Data))
        {
            opened.RootElement.GetProperty("number").GetString().ShouldBe("İŞ-005");
            opened.RootElement.GetProperty("sourceQuote").GetString().ShouldBe((await GetQuoteAsync(owner, AwaitingQuote)).GetProperty("number").GetString());
            opened.RootElement.GetProperty("amount").GetDecimal().ShouldBe(380_000m);
        }

        using (var cancelled = JsonDocument.Parse(events[1].Data))
        {
            cancelled.RootElement.GetProperty("from").GetString().ShouldBe("Active");
            cancelled.RootElement.GetProperty("to").GetString().ShouldBe("Cancelled");
            cancelled.RootElement.GetProperty("note").GetString().ShouldBe("Erteleme");
        }

        var customer = direct.GetProperty("customerId").GetGuid();
        (await db.EventLog.CountAsync(e => e.EntityId == customer && e.EventType == "customer.created")).ShouldBe(1);
    }

    public static TheoryData<string, object> InvalidBodies() => new()
    {
        { "title", new { newCustomerTitle = "A.Ş.", title = "  ", amount = "10", startDate = Today } },
        { "title", new { newCustomerTitle = "A.Ş.", title = new string('T', 201), amount = "10", startDate = Today } },
        { "customer", new { title = "x", amount = "10", startDate = Today } },
        { "customerTitle", new { newCustomerTitle = new string('M', 201), title = "x", amount = "10", startDate = Today } },
        { "amount", new { newCustomerTitle = "A.Ş.", title = "x", amount = "0", startDate = Today } },
        { "amount", new { newCustomerTitle = "A.Ş.", title = "x", amount = "-5", startDate = Today } },
        { "amount", new { newCustomerTitle = "A.Ş.", title = "x", amount = "1000000000000", startDate = Today } },
        { "amount", new { newCustomerTitle = "A.Ş.", title = "x", amount = "on bin", startDate = Today } },
        { "amount", new { newCustomerTitle = "A.Ş.", title = "x", amount = "10.555", startDate = Today } },
        { "startDate", new { newCustomerTitle = "A.Ş.", title = "x", amount = "10" } },
        { "startDate", new { newCustomerTitle = "A.Ş.", title = "x", amount = "10", startDate = "1999-12-31" } },
        { "startDate", new { newCustomerTitle = "A.Ş.", title = "x", amount = "10", startDate = "2027-12-21" } },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task InvalidInput_FieldErrors(string field, object body)
    {
        var owner = await AsAsync("sahip");

        var response = await OpenDirectAsync(owner, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("errors").TryGetProperty(field, out var messages).ShouldBeTrue(field);
        messages[0].GetString().ShouldNotBeNullOrWhiteSpace();
        (await JobCountAsync(Boreas)).ShouldBe(4);
    }

    [Fact]
    public async Task InvalidInput_AllFieldErrorsInOneAnswer()
    {
        var owner = await AsAsync("sahip");

        var response = await OpenDirectAsync(owner, new { title = "", amount = "abc" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var fields = (await JsonAsync(response)).GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal);
        fields.ShouldBe(["amount", "customer", "startDate", "title"]);
    }

    [Fact]
    public async Task CancelNote_Limit()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner);

        var tooLong = await TransitionJobAsync(owner, job, "Cancel", new string('n', 2001));
        var atLimit = await TransitionJobAsync(owner, job, "Cancel", "  " + new string('n', 2000) + "  ");

        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(tooLong)).GetProperty("errors").TryGetProperty("note", out _).ShouldBeTrue();
        atLimit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(atLimit)).GetProperty("cancelNote").GetString()!.Length.ShouldBe(2000);
    }

    [Fact]
    public async Task BoundaryValues_Accepted_StoredWithoutLoss()
    {
        var owner = await AsAsync("sahip");

        var max = await JsonAsync(await OpenDirectAsync(owner, new
        {
            newCustomerTitle = new string('M', 200),
            title = new string('T', 200),
            amount = "999999999999.00",
            startDate = "2027-12-20", // today + 365
        }));
        var min = await JsonAsync(await OpenDirectAsync(owner, new { newCustomerTitle = "Küçük A.Ş.", title = "x", amount = 1, startDate = "2000-01-01" }));
        var cents = await JsonAsync(await OpenDirectAsync(owner, new { newCustomerTitle = "Kuruş A.Ş.", title = "x", amount = "1234567.89", startDate = Today }));

        max.GetProperty("contractAmount").GetString().ShouldBe("999999999999.00");
        max.GetProperty("title").GetString()!.Length.ShouldBe(200);
        max.GetProperty("startDate").GetString().ShouldBe("2027-12-20");
        min.GetProperty("contractAmount").GetString().ShouldBe("1.00");
        min.GetProperty("startDate").GetString().ShouldBe("2000-01-01");
        cents.GetProperty("contractAmount").GetString().ShouldBe("1234567.89");
        (await GetJobAsync(owner, Id(cents))).GetProperty("contractAmount").GetString().ShouldBe("1234567.89");
    }

    [Fact]
    public async Task OtherTenantQuoteOrCustomer_NotFound()
    {
        var owner = await AsAsync("sahip");
        var egeOwner = await AsAsync("sahip", 1);
        var egeCustomer = (await JsonAsync(await SendAsync(egeOwner, HttpMethod.Get, "/api/customers?q=körfez"))).GetProperty("options")[0].GetProperty("id").GetGuid();
        var egeJobsBefore = await JobCountAsync(Ege);

        var fromEgeQuote = await OpenFromQuoteAsync(owner, DemoSeeder.QuoteId(1, 2)); // Ege's won quote awaiting its job
        var withEgeCustomer = await OpenDirectAsync(owner, new { customerId = egeCustomer, title = "x", amount = "10", startDate = Today });
        var egeJob = await SendAsync(owner, HttpMethod.Get, $"/api/jobs/{DemoSeeder.JobId(1, 1)}");
        var closeEgeJob = await SendAsync(owner, HttpMethod.Post, $"/api/jobs/{DemoSeeder.JobId(1, 1)}/transitions", new { version = 0, action = "Complete" });

        fromEgeQuote.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        withEgeCustomer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        egeJob.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        closeEgeJob.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreach (var response in new[] { fromEgeQuote, withEgeCustomer, egeJob, closeEgeJob })
        {
            (await response.Content.ReadAsStringAsync()).ShouldNotContain("Ege", Case.Insensitive);
        }

        (await JobCountAsync(Ege)).ShouldBe(egeJobsBefore);
        (await JobCountAsync(Boreas)).ShouldBe(4);
        (await GetQuoteAsync(egeOwner, DemoSeeder.QuoteId(1, 2))).GetProperty("canOpenJob").GetBoolean().ShouldBeTrue();
        (await GetJobAsync(egeOwner, DemoSeeder.JobId(1, 1))).GetProperty("status").GetString().ShouldBe("Active");
    }
}
