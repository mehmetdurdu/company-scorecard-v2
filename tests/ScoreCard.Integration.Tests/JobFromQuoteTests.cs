using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-1…AC-3: "İş aç" on a won quote — the quote's customer and last amount, once per quote.</summary>
public class JobFromQuoteTests(ApiFixture fixture) : JobTest(fixture)
{
    [Fact]
    public async Task FromWonQuote_ActiveNumberedWithQuoteCustomerAndLastRevisionAmount()
    {
        var owner = await AsAsync("sahip");
        var quoteBefore = await GetQuoteAsync(owner, AwaitingQuote);

        var response = await OpenFromQuoteAsync(owner, AwaitingQuote);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var job = await JsonAsync(response);
        job.GetProperty("number").GetString().ShouldBe("İŞ-005"); // the seed holds İŞ-001…004
        job.GetProperty("address").GetString().ShouldBe("IS-005");
        job.GetProperty("status").GetString().ShouldBe("Active");
        job.GetProperty("contractAmount").GetString().ShouldBe("380000.00"); // R1, not R0's 395.000
        job.GetProperty("customerTitle").GetString().ShouldBe("Vega Lojistik A.Ş.");
        job.GetProperty("customerId").GetGuid().ShouldBe(quoteBefore.GetProperty("customerId").GetGuid());
        job.GetProperty("title").GetString().ShouldBe("Depo otomasyonu — Faz 1");
        job.GetProperty("sourceQuoteId").GetGuid().ShouldBe(AwaitingQuote);
        job.GetProperty("sourceQuoteNumber").GetString().ShouldBe(quoteBefore.GetProperty("number").GetString());
        job.GetProperty("startDate").GetString().ShouldBe(Today);
        job.GetProperty("hasRevenuePlan").GetBoolean().ShouldBeFalse();
        job.GetProperty("canEdit").GetBoolean().ShouldBeTrue();

        var quoteAfter = await GetQuoteAsync(owner, AwaitingQuote);
        quoteAfter.GetProperty("status").GetString().ShouldBe("Won"); // stays KAZANILDI
        quoteAfter.GetProperty("version").GetUInt32().ShouldBe(quoteBefore.GetProperty("version").GetUInt32()); // the quote is untouched
        quoteAfter.GetProperty("job").GetProperty("number").GetString().ShouldBe("İŞ-005"); // "İş açıldı: İŞ-005"
        quoteAfter.GetProperty("job").GetProperty("address").GetString().ShouldBe("IS-005");
        quoteAfter.GetProperty("canOpenJob").GetBoolean().ShouldBeFalse();
        (await ListAsync(owner)).GetProperty("items")[0].GetProperty("number").GetString().ShouldBe("İŞ-005"); // newest on top
    }

    [Fact]
    public async Task Pipeline_WonQuote_AwaitingUntilItsJobOpens()
    {
        // verify 0003 round 1, L-1: the list's "KAZANILDI · iş bekliyor" follows the quote's job (Req. 11).
        var owner = await AsAsync("sahip");
        static async Task<bool> HasJobAsync(Session session, Guid quote)
        {
            var list = await JsonAsync(await SendAsync(session, HttpMethod.Get, "/api/quotes?status=All"));
            return list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == quote).GetProperty("hasJob").GetBoolean();
        }

        (await HasJobAsync(owner, AwaitingQuote)).ShouldBeFalse();
        (await OpenFromQuoteAsync(owner, AwaitingQuote)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await HasJobAsync(owner, AwaitingQuote)).ShouldBeTrue();
        (await HasJobAsync(await AsAsync("satis"), AwaitingQuote)).ShouldBeTrue(); // a reader sees it too
    }

    [Fact]
    public async Task FromWonQuote_TitleMayChange_StartDateInPast()
    {
        var owner = await AsAsync("sahip");

        var job = await JsonAsync(await OpenFromQuoteAsync(owner, AwaitingQuote, new { title = "  Depo otomasyonu — sözleşme ", startDate = "2026-11-01" }));

        job.GetProperty("title").GetString().ShouldBe("Depo otomasyonu — sözleşme");
        job.GetProperty("startDate").GetString().ShouldBe("2026-11-01");
    }

    [Fact]
    public async Task RequestAmountAndCustomer_Ignored()
    {
        var owner = await AsAsync("sahip");
        var otherCustomer = (await JsonAsync(await SendAsync(owner, HttpMethod.Get, "/api/customers?q=kuzey"))).GetProperty("options")[0].GetProperty("id").GetGuid();

        var job = await JsonAsync(await OpenFromQuoteAsync(owner, AwaitingQuote, new
        {
            startDate = Today,
            amount = "1.00",
            contractAmount = "1.00",
            customerId = otherCustomer,
            newCustomerTitle = "Sahte A.Ş.",
        }));

        job.GetProperty("contractAmount").GetString().ShouldBe("380000.00");
        job.GetProperty("customerTitle").GetString().ShouldBe("Vega Lojistik A.Ş.");
        await using var db = ContextFor(Boreas);
        (await db.Customers.AnyAsync(c => c.Title == "Sahte A.Ş.")).ShouldBeFalse();
    }

    [Theory]
    [InlineData(2)] // KAYBEDİLDİ
    [InlineData(3)] // REVİZYONDA
    [InlineData(4)] // GÖNDERİLDİ
    [InlineData(6)] // TASLAK
    public async Task NotWonQuote_Rejected_NoJob(int position)
    {
        var owner = await AsAsync("sahip");

        var response = await OpenFromQuoteAsync(owner, BoreasQuote(position));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("job/quote-not-won");
        problem.GetProperty("title").GetString().ShouldBe("Bu teklif kazanılmış değil.");
        (await JobCountAsync(Boreas)).ShouldBe(4);
    }

    [Fact]
    public async Task AbandonedQuote_Rejected_NoJob()
    {
        var owner = await AsAsync("sahip");
        var quote = await OpenForAsync(owner);
        await TransitionAsync(owner, quote, "Abandon");

        var response = await OpenFromQuoteAsync(owner, Id(quote));

        Code(await JsonAsync(response)).ShouldBe("job/quote-not-won");
        (await JobCountAsync(Boreas)).ShouldBe(4);
    }

    [Fact]
    public async Task SecondRequest_ConflictWithExistingNumber()
    {
        var owner = await AsAsync("sahip");
        (await OpenFromQuoteAsync(owner, AwaitingQuote)).EnsureSuccessStatusCode();

        var again = await OpenFromQuoteAsync(owner, AwaitingQuote);
        var seeded = await OpenFromQuoteAsync(owner, BoreasQuote(7)); // the seed's quote that is İŞ-001

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await JsonAsync(again);
        Code(problem).ShouldBe("job/quote-converted");
        problem.GetProperty("title").GetString().ShouldBe("Bu teklif zaten bir işe dönüştü: İŞ-005.");
        problem.GetProperty("errors").GetProperty("job")[0].GetString().ShouldBe("İŞ-005");
        (await JsonAsync(seeded)).GetProperty("errors").GetProperty("job")[0].GetString().ShouldBe("İŞ-001");
        (await JobCountAsync(Boreas)).ShouldBe(5);
    }

    [Fact]
    public async Task CancelledJob_QuoteNotConvertedAgain()
    {
        var owner = await AsAsync("sahip");
        var job = await JsonAsync(await OpenFromQuoteAsync(owner, AwaitingQuote));
        (await TransitionJobAsync(owner, job, "Cancel", "Müşteri vazgeçti")).EnsureSuccessStatusCode();

        var again = await OpenFromQuoteAsync(owner, AwaitingQuote);

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await JsonAsync(again)).GetProperty("errors").GetProperty("job")[0].GetString().ShouldBe("İŞ-005");
        (await GetQuoteAsync(owner, AwaitingQuote)).GetProperty("status").GetString().ShouldBe("Won");
        (await GetQuoteAsync(owner, AwaitingQuote)).GetProperty("canOpenJob").GetBoolean().ShouldBeFalse();
        (await JobCountAsync(Boreas)).ShouldBe(5);
    }

    [Theory]
    [InlineData("title", "{\"title\":\"   \",\"startDate\":\"2026-12-20\"}")]
    [InlineData("startDate", "{}")]
    [InlineData("startDate", "{\"startDate\":\"1999-12-31\"}")]
    [InlineData("startDate", "{\"startDate\":\"2027-12-21\"}")]
    public async Task InvalidInput_FieldError_NoNumberBurned(string field, string body)
    {
        var owner = await AsAsync("sahip");

        var response = await OpenFromQuoteAsync(owner, AwaitingQuote, JsonDocument.Parse(body).RootElement);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(field);
        (await JsonAsync(await OpenFromQuoteAsync(owner, AwaitingQuote))).GetProperty("number").GetString().ShouldBe("İŞ-005");
    }
}
