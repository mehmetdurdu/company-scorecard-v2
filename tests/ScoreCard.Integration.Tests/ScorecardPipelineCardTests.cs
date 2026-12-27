using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-13: the scorecard's "Açık teklif hattı" card (S-12).</summary>
public class ScorecardPipelineCardTests(ApiFixture fixture) : QuoteTest(fixture)
{
    private static async Task<JsonElement> CardAsync(Session session)
    {
        var response = await SendAsync(session, HttpMethod.Get, "/api/scorecard");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await JsonAsync(response)).GetProperty("heroCards").EnumerateArray()
            .Single(c => c.GetProperty("key").GetString() == "open-pipeline");
    }

    [Fact]
    public async Task Card_OpenTotal_CountAndInRevision_OwnOrganizationOnly()
    {
        var boreas = await CardAsync(await AsAsync("izleyici")); // every role reads the scorecard
        var ege = await CardAsync(await AsAsync("sahip", 1));

        boreas.GetProperty("value").GetString().ShouldBe("2304150.50");
        boreas.GetProperty("count").GetInt32().ShouldBe(4);
        boreas.GetProperty("subCount").GetInt32().ShouldBe(1);
        ege.GetProperty("value").GetString().ShouldBe("231000.00");
        ege.GetProperty("count").GetInt32().ShouldBe(2);
        ege.GetProperty("subCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task JobsDoNotChangeScorecard()
    {
        // Spec 0003, Requirement 7 / AC-9: opening, completing and cancelling jobs moves no scorecard figure.
        var owner = await AsAsync("sahip");
        var before = (await JsonAsync(await SendAsync(owner, HttpMethod.Get, "/api/scorecard"))).GetRawText();

        var job = await JsonAsync(await SendAsync(owner, HttpMethod.Post, $"/api/quotes/{BoreasQuote(1)}/job", new { startDate = "2026-12-20" }));
        await SendAsync(owner, HttpMethod.Post, $"/api/jobs/{Id(job)}/transitions", new { version = Version(job), action = "Complete" });
        var direct = await JsonAsync(await SendAsync(owner, HttpMethod.Post, "/api/jobs", new { newCustomerTitle = "Karne A.Ş.", title = "x", amount = "500000", startDate = "2026-12-01" }));
        await SendAsync(owner, HttpMethod.Post, $"/api/jobs/{Id(direct)}/transitions", new { version = Version(direct), action = "Cancel" });

        job.GetProperty("number").GetString().ShouldBe("İŞ-005");
        (await JsonAsync(await SendAsync(owner, HttpMethod.Get, "/api/scorecard"))).GetRawText().ShouldBe(before);
    }

    [Fact]
    public async Task RevenuePlanDoesNotChangeScorecard()
    {
        // Spec 0004, Requirement 11 / AC-13: setting and editing a plan moves no scorecard figure.
        var owner = await AsAsync("sahip");
        var before = (await JsonAsync(await SendAsync(owner, HttpMethod.Get, "/api/scorecard"))).GetRawText();
        var direct = await JsonAsync(await SendAsync(owner, HttpMethod.Post, "/api/jobs", new { newCustomerTitle = "Plan A.Ş.", title = "x", amount = "300000", startDate = "2026-12-01" }));

        var set = await JsonAsync(await SendAsync(owner, HttpMethod.Put, $"/api/jobs/{Id(direct)}/revenue-plan", new
        {
            version = Version(direct),
            template = "Manual",
            lines = new[] { new { period = "2026-11", amount = "100000" }, new { period = "2026-12", amount = "200000" } },
        }));
        await SendAsync(owner, HttpMethod.Put, $"/api/jobs/{Id(set)}/revenue-plan", new
        {
            version = Version(set),
            template = "OneTime",
            firstPeriod = "2026-12",
            lines = new[] { new { period = "2026-12", amount = "300000" } },
        });

        set.GetProperty("hasRevenuePlan").GetBoolean().ShouldBeTrue();
        (await JsonAsync(await SendAsync(owner, HttpMethod.Get, "/api/scorecard"))).GetRawText().ShouldBe(before);
    }

    [Fact]
    public async Task CollectionDoesNotChangePipelineOrTargetCard()
    {
        // Spec 0005, Requirement 5: a collection (full and split) and its undo leave the pipeline card as it was. Spec 0006
        // (plan R1 b, R-02, MehmetDurdu25, 2026-12-27; L-1): the Q4 target card too — both lines are outside Q4 and a line
        // counts in its period; the overdue card does change, proven in ScorecardOverdueCardTests.
        var owner = await AsAsync("sahip");
        var before = await PipelineAndTargetCardsAsync(owner);
        var jobId = ScoreCard.Infrastructure.Seed.DemoSeeder.JobId(0, 1);
        var job = await JsonAsync(await SendAsync(owner, HttpMethod.Get, $"/api/jobs/{jobId}"));
        var lines = job.GetProperty("revenuePlan").GetProperty("lines");

        var split = await JsonAsync(await SendAsync(owner, HttpMethod.Post, $"/api/jobs/{jobId}/revenue-lines/{lines[1].GetProperty("id").GetGuid()}/collect",
            new { version = Version(job), collectedOn = "2026-12-20", amount = "1000" }));
        var undone = await SendAsync(owner, HttpMethod.Post, $"/api/jobs/{jobId}/revenue-lines/{lines[0].GetProperty("id").GetGuid()}/undo-collection",
            new { version = Version(split) });

        undone.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        (await PipelineAndTargetCardsAsync(owner)).ShouldBe(before);
    }

    private static async Task<string> PipelineAndTargetCardsAsync(Session session)
    {
        var cards = (await JsonAsync(await SendAsync(session, HttpMethod.Get, "/api/scorecard"))).GetProperty("heroCards").EnumerateArray()
            .Where(c => c.GetProperty("key").GetString() is "open-pipeline" or "target-vs-actual")
            .Select(c => c.GetRawText());
        return string.Join("\n", cards);
    }

    [Fact]
    public async Task Card_FollowsLatestRevision()
    {
        var owner = await AsAsync("sahip");
        var draft = await GetQuoteAsync(owner, BoreasQuote(6));
        (await ReviseAsync(owner, draft, "100000")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await CardAsync(owner)).GetProperty("value").GetString().ShouldBe("2317750.50"); // 86.400 → 100.000
    }

    [Fact]
    public async Task Card_NoOpenQuotes_NoData()
    {
        await using (var db = ContextFor(Ege))
        {
            // Close Ege's open quotes through the domain, as users would.
            var open = await db.Quotes.Include(q => q.Revisions)
                .Where(q => q.Status == Domain.Quotes.QuoteStatus.Draft || q.Status == Domain.Quotes.QuoteStatus.Sent)
                .ToListAsync();
            foreach (var quote in open)
            {
                quote.Apply(Domain.Quotes.QuoteAction.Abandon, null, new DateOnly(2026, 12, 20), ApiFixture.Start).IsSuccess.ShouldBeTrue();
            }

            await db.SaveChangesAsync();
        }

        var card = await CardAsync(await AsAsync("sahip", 1));

        card.GetProperty("value").ValueKind.ShouldBe(JsonValueKind.Null); // "Henüz veri yok"
        card.GetProperty("count").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
