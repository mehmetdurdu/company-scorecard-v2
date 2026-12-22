using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-9: docs/security.md RBAC matrix, "Teklif" column. Every refused attempt leaves the quote as it was.</summary>
public class QuoteRbacTests(ApiFixture fixture) : QuoteTest(fixture)
{
    [Theory]
    [InlineData("sahip")]
    [InlineData("satis")]
    [InlineData("finans")]
    public async Task Read_OwnerSalesFinance_SeeEveryQuote(string role)
    {
        var session = await AsAsync(role);

        var pipeline = await SendAsync(session, HttpMethod.Get, "/api/quotes?status=All");
        var ownersQuote = await SendAsync(session, HttpMethod.Get, $"/api/quotes/{BoreasQuote(3)}");

        pipeline.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(pipeline)).GetProperty("items").GetArrayLength().ShouldBe(6);
        ownersQuote.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Viewer_EveryQuoteFunction_Forbidden()
    {
        var viewer = await AsAsync("izleyici");
        var id = BoreasQuote(4);
        var body = new { version = 1, amount = "10", action = "Send", ownerUserId = Guid.NewGuid() };

        var calls = new (HttpMethod Method, string Url, object? Body)[]
        {
            (HttpMethod.Get, "/api/quotes", null),
            (HttpMethod.Get, $"/api/quotes/{id}", null),
            (HttpMethod.Post, "/api/quotes", new { newCustomerTitle = "A", title = "x", amount = "10" }),
            (HttpMethod.Post, $"/api/quotes/{id}/revisions", body),
            (HttpMethod.Post, $"/api/quotes/{id}/transitions", body),
            (HttpMethod.Put, $"/api/quotes/{id}/owner", body),
            (HttpMethod.Get, "/api/customers?q=a", null),
            (HttpMethod.Get, "/api/users/assignable", null),
        };

        foreach (var (method, url, payload) in calls)
        {
            (await SendAsync(viewer, method, url, payload)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {url}");
        }
    }

    [Fact]
    public async Task Finance_EveryWrite_Forbidden_QuoteUnchanged()
    {
        var finance = await AsAsync("finans");
        var quote = await GetQuoteAsync(finance, BoreasQuote(6));
        quote.GetProperty("canEdit").GetBoolean().ShouldBeFalse();

        (await OpenAsync(finance, new { newCustomerTitle = "A", title = "x", amount = "10" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReviseAsync(finance, quote, "10")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TransitionAsync(finance, quote, "Send")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReassignAsync(finance, quote, await UserIdAsync("sahip"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(finance, HttpMethod.Get, "/api/customers?q=a")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await GetQuoteAsync(finance, BoreasQuote(6))).GetProperty("version").GetUInt32().ShouldBe(Version(quote));
    }

    [Fact]
    public async Task Sales_WritesOwnQuote_NotAnothers()
    {
        var sales = await AsAsync("satis");
        var own = await GetQuoteAsync(sales, BoreasQuote(6));       // TASLAK, Sales
        var owners = await GetQuoteAsync(sales, BoreasQuote(3));    // REVİZYONDA, Owner
        owners.GetProperty("canEdit").GetBoolean().ShouldBeFalse();

        (await ReviseAsync(sales, own, "90000")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReviseAsync(sales, owners, "10")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TransitionAsync(sales, owners, "Send")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var after = await GetQuoteAsync(sales, BoreasQuote(3));
        after.GetProperty("version").GetUInt32().ShouldBe(Version(owners));
        after.GetProperty("currentRevision").GetString().ShouldBe("R2");
    }

    [Fact]
    public async Task Reassign_OwnerOnly_OpenQuotesOnly()
    {
        var owner = await AsAsync("sahip");
        var sales = await AsAsync("satis");
        var ownerId = await UserIdAsync("sahip");
        var own = await GetQuoteAsync(sales, BoreasQuote(6));

        (await ReassignAsync(sales, own, ownerId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        own.GetProperty("canReassign").GetBoolean().ShouldBeFalse();

        var reassigned = await ReassignAsync(owner, await GetQuoteAsync(owner, BoreasQuote(6)), ownerId);
        reassigned.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(reassigned)).GetProperty("ownerName").GetString().ShouldBe("Selim Boreas");

        var won = await ReassignAsync(owner, await GetQuoteAsync(owner, BoreasQuote(1)), await UserIdAsync("satis"));
        won.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        Code(await JsonAsync(won)).ShouldBe("quote/closed");
    }

    [Fact]
    public async Task Owner_WritesAnyQuote()
    {
        var owner = await AsAsync("sahip");
        var salesQuote = await GetQuoteAsync(owner, BoreasQuote(6));

        salesQuote.GetProperty("canEdit").GetBoolean().ShouldBeTrue();
        (await TransitionAsync(owner, salesQuote, "Send")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
