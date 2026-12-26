using System.Net;
using System.Net.Http.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0005, AC-10: the Owner and Finance collect and undo; Sales reads; Viewer has no access.</summary>
public class CollectionRbacTests(ApiFixture fixture) : JobTest(fixture)
{
    [Theory]
    [InlineData("sahip", HttpStatusCode.OK)]
    [InlineData("finans", HttpStatusCode.OK)]
    [InlineData("satis", HttpStatusCode.Forbidden)]
    [InlineData("izleyici", HttpStatusCode.Forbidden)]
    public async Task CollectAndUndo_ByRole(string role, HttpStatusCode expected)
    {
        var owner = await AsAsync("sahip");
        var session = await AsAsync(role);
        var job = await GetJobAsync(owner, BoreasJob(1)); // seed: line 1 collected, 2 and 3 pending

        var collect = await CollectAsync(session, job, LineId(job, 1), "71666.66");
        var afterCollect = await GetJobAsync(owner, BoreasJob(1));
        var undo = await UncollectAsync(session, afterCollect, LineId(job, 0));

        collect.StatusCode.ShouldBe(expected);
        undo.StatusCode.ShouldBe(expected);
        var after = await GetJobAsync(owner, BoreasJob(1));
        PlanRows(after).ShouldBe(expected == HttpStatusCode.OK
            ? ["2025-12 71666.66 Pending", "2026-01 71666.66 Collected", "2026-02 71666.68 Pending"]
            : PlanRows(job));
        if (expected != HttpStatusCode.OK)
        {
            Version(after).ShouldBe(Version(job)); // nothing changed
        }
    }

    [Theory]
    [InlineData("sahip", true)]
    [InlineData("finans", true)]
    [InlineData("satis", false)]
    public async Task Panel_CollectionsVisible_ButtonsByRole(string role, bool canCollect)
    {
        // Sales reads the statuses, dates, notes and totals; it never gets the buttons.
        var job = await GetJobAsync(await AsAsync(role), BoreasJob(1));

        PlanLine(job, 0).GetProperty("status").GetString().ShouldBe("Collected");
        PlanLine(job, 0).GetProperty("collectedOn").GetString().ShouldNotBeNull();
        PlanTotals(job).Collected.ShouldBe("71666.66");
        job.GetProperty("canCollect").GetBoolean().ShouldBe(canCollect);
    }

    [Fact]
    public async Task Anonymous_401()
    {
        // Plan R13: real job and line ids, no token.
        var job = await GetJobAsync(await AsAsync("sahip"), BoreasJob(1));
        var client = NewClient();

        var collect = await client.PostAsJsonAsync(
            $"/api/jobs/{Id(job)}/revenue-lines/{LineId(job, 1)}/collect", new { version = Version(job), collectedOn = Today, amount = "1" });
        var undo = await client.PostAsJsonAsync(
            $"/api/jobs/{Id(job)}/revenue-lines/{LineId(job, 0)}/undo-collection", new { version = Version(job) });

        collect.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        undo.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        PlanRows(await GetJobAsync(await AsAsync("sahip"), BoreasJob(1))).ShouldBe(PlanRows(job));
    }
}
