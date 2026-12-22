using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-3 (concurrent conversions), AC-5 (concurrent numbers, end to end), AC-8 (stale version).</summary>
public class JobConcurrencyTests(ApiFixture fixture) : JobTest(fixture)
{
    [Fact]
    public async Task ParallelConversions_OneJob()
    {
        var owner = await AsAsync("sahip"); // one signed-in Owner, many tabs: parallel requests with one token

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => OpenFromQuoteAsync(owner, AwaitingQuote))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(responses.Length - 1);
        foreach (var refused in responses.Where(r => r.StatusCode == HttpStatusCode.Conflict))
        {
            Code(await JsonAsync(refused)).ShouldBe("job/quote-converted");
        }

        await using var db = ContextFor(Boreas);
        (await db.Jobs.CountAsync(j => j.SourceQuoteId == AwaitingQuote)).ShouldBe(1);
    }

    [Fact]
    public async Task ParallelDirectOpenings_DistinctNumbers()
    {
        var owner = await AsAsync("sahip");

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => Task.Run(() =>
            OpenDirectAsync(owner, new { newCustomerTitle = $"Paralel {i} A.Ş.", title = "x", amount = "10", startDate = Today }))));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK);
        var numbers = await Task.WhenAll(responses.Select(async r => (await JsonAsync(r)).GetProperty("number").GetString()!));
        numbers.Order(StringComparer.Ordinal).ShouldBe(Enumerable.Range(5, 10).Select(n => $"İŞ-{n:D3}"));
    }

    [Theory]
    [InlineData("Complete")]
    [InlineData("Cancel")]
    public async Task StaleVersion_Returns409_JobUnchanged(string second)
    {
        var owner = await AsAsync("sahip");
        var other = await AsAsync("sahip");
        var seenByOwner = await GetJobAsync(owner, BoreasJob(4));
        var seenByOther = await GetJobAsync(other, BoreasJob(4));
        (await TransitionJobAsync(other, seenByOther, "Complete")).EnsureSuccessStatusCode();

        var stale = await TransitionJobAsync(owner, seenByOwner, second, second == "Cancel" ? "geç kalan" : null);

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await JsonAsync(stale);
        Code(problem).ShouldBe("job/conflict");
        problem.GetProperty("title").GetString()!.ShouldStartWith("Bu iş siz bakarken değişti");
        var now = await GetJobAsync(owner, BoreasJob(4));
        now.GetProperty("status").GetString().ShouldBe("Completed");
        now.GetProperty("cancelNote").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }
}
