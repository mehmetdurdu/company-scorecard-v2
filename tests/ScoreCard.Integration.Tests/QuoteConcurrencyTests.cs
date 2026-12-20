using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-7 and the concurrency half of AC-4: a write based on an old version never lands.</summary>
public class QuoteConcurrencyTests(ApiFixture fixture) : QuoteTest(fixture)
{
    [Fact]
    public async Task StaleVersion_Returns409_QuoteUnchanged()
    {
        var owner = await AsAsync("sahip");
        var sales = await AsAsync("satis");
        var seenBySales = await GetQuoteAsync(sales, BoreasQuote(6));
        var current = await JsonAsync(await ReviseAsync(owner, await GetQuoteAsync(owner, BoreasQuote(6)), "80000"));

        var revision = await ReviseAsync(sales, seenBySales, "70000");
        var transition = await TransitionAsync(sales, seenBySales, "Send");
        var reassign = await ReassignAsync(owner, seenBySales, await UserIdAsync("sahip"));

        foreach (var response in new[] { revision, transition, reassign })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            var problem = await JsonAsync(response);
            Code(problem).ShouldBe("quote/conflict");
            problem.GetProperty("title").GetString().ShouldBe("Bu teklif siz bakarken değişti. Güncel hali görüp yeniden deneyin.");
        }

        var after = await GetQuoteAsync(owner, BoreasQuote(6));
        after.GetProperty("version").GetUInt32().ShouldBe(Version(current));
        after.GetProperty("currentAmount").GetString().ShouldBe("80000.00");
        after.GetProperty("status").GetString().ShouldBe("Draft");
        after.GetProperty("ownerName").GetString().ShouldBe("Aslı Demir");
    }

    [Fact]
    public async Task ParallelRevisions_DistinctNumbers()
    {
        var owner = await AsAsync("sahip");
        var quote = await GetQuoteAsync(owner, BoreasQuote(6));

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => ReviseAsync(owner, quote, $"{1000 + i}")));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK).ShouldAllBe(r => r.StatusCode == HttpStatusCode.Conflict);
        await using var db = ContextFor(Boreas);
        var quoteId = BoreasQuote(6);
        var numbers = await db.QuoteRevisions.Where(r => r.QuoteId == quoteId).Select(r => r.Number).OrderBy(n => n).ToListAsync();
        numbers.ShouldBe([0, 1]);
    }
}
