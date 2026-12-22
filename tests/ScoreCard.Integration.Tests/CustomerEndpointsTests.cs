using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-2 (and the customer half of AC-10): one customer per title per organization.</summary>
public class CustomerEndpointsTests(ApiFixture fixture) : QuoteTest(fixture)
{
    [Fact]
    public async Task OpenQuote_NewCustomer_ThenSameTitleVariants_SuggestExisting()
    {
        var sales = await AsAsync("satis");

        var created = await OpenAsync(sales, new { newCustomerTitle = "  Işık Enerji A.Ş. ", newCustomerContact = "Ayşe Işık", title = "Pano", amount = "1500" });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(created)).GetProperty("customerTitle").GetString().ShouldBe("Işık Enerji A.Ş.");

        foreach (var variant in new[] { "IŞIK ENERJİ A.Ş.", "ışık enerji a.ş.", "   Işık Enerji A.Ş.   ", "IŞIK ENERJI A.Ş." })
        {
            var duplicate = await OpenAsync(sales, new { newCustomerTitle = variant, title = "Pano 2", amount = "1500" });
            duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict, variant);
            var problem = await JsonAsync(duplicate);
            Code(problem).ShouldBe("customer/duplicate");
            problem.GetProperty("errors").GetProperty("customerTitle")[0].GetString().ShouldBe("Işık Enerji A.Ş.");

            var search = await JsonAsync(await SendAsync(sales, HttpMethod.Get, $"/api/customers?q={Uri.EscapeDataString(variant)}"));
            search.GetProperty("exactMatch").GetProperty("title").GetString().ShouldBe("Işık Enerji A.Ş.");
        }

        await using var db = ContextFor(Boreas);
        (await db.Customers.CountAsync(c => c.Title.StartsWith("Işık"))).ShouldBe(1);
    }

    [Fact]
    public async Task Search_MatchesPart_IgnoringCase_WithQuoteCount()
    {
        var sales = await AsAsync("satis");

        var result = await JsonAsync(await SendAsync(sales, HttpMethod.Get, "/api/customers?q=kuzey"));

        var titles = result.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("title").GetString()).ToList();
        titles.ShouldBe(["Kuzey Enerji A.Ş.", "Kuzey Gıda San. Tic. A.Ş."]);
        result.GetProperty("options")[0].GetProperty("quoteCount").GetInt32().ShouldBe(1);
        result.GetProperty("exactMatch").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public async Task Customers_OtherTenant_InvisibleAndNotUsable()
    {
        var boreas = await AsAsync("sahip");
        var ege = await AsAsync("sahip", 1);
        var egeCustomer = (await JsonAsync(await SendAsync(ege, HttpMethod.Get, "/api/customers?q=körfez")))
            .GetProperty("options")[0].GetProperty("id").GetGuid();

        var search = await JsonAsync(await SendAsync(boreas, HttpMethod.Get, "/api/customers?q=körfez"));
        var open = await OpenAsync(boreas, new { customerId = egeCustomer, title = "x", amount = "10" });
        var sameTitle = await OpenAsync(boreas, new { newCustomerTitle = "Körfez Enerji A.Ş.", title = "x", amount = "10" });

        search.GetProperty("options").GetArrayLength().ShouldBe(0);
        open.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        sameTitle.StatusCode.ShouldBe(HttpStatusCode.OK); // titles are unique per organization only
    }
}
