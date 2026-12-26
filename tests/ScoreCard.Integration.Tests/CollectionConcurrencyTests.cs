using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0005, Requirements 7 and 10: one collection per version, old versions refused, a cancelled job says so.</summary>
public class CollectionConcurrencyTests(ApiFixture fixture) : JobTest(fixture)
{
    [Fact]
    public async Task StaleVersion_409_NothingChanges()
    {
        // AC-9: the form was opened on a version someone else has since moved.
        var owner = await AsAsync("sahip");
        var finance = await AsAsync("finans");
        var job = await PlannedJobAsync(owner);
        var moved = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000"));

        var collect = await CollectAsync(finance, job, LineId(job, 1), "95000");
        var undo = await UncollectAsync(finance, job, LineId(job, 0));

        foreach (var response in new[] { collect, undo })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            var problem = await JsonAsync(response);
            Code(problem).ShouldBe("job/conflict");
            problem.GetProperty("title").GetString()!.ShouldStartWith("Bu iş siz bakarken değişti");
        }

        var after = await GetJobAsync(owner, Id(job));
        PlanRows(after).ShouldBe(PlanRows(moved));
        Version(after).ShouldBe(Version(moved));
    }

    [Fact]
    public async Task ParallelCollections_OneWins_TotalKept()
    {
        // AC-9: the same line, the same version, eight requests at once — one is written.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            CollectAsync(owner, job, LineId(job, 0), $"{1000 + i}"))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(responses.Length - 1);
        var after = await GetJobAsync(owner, Id(job));
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(4);
        PlanTotals(after).Total.ShouldBe("285000.00");
        PlanRows(after).Count(r => r.EndsWith(" Collected", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task CollectThenOldPlanSave_409()
    {
        // AC-9 (plan R2): the editor opened before a collection cannot overwrite it.
        var owner = await AsAsync("sahip");
        var finance = await AsAsync("finans");
        var job = await PlannedJobAsync(owner); // Finance opens the editor on this version
        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000"));

        var save = await SavePlanAsync(finance, job, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01");

        save.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        Code(await JsonAsync(save)).ShouldBe("job/conflict");
        PlanRows(await GetJobAsync(owner, Id(job))).ShouldBe(PlanRows(collected));
    }

    [Fact]
    public async Task JobCancelledWhileCollecting_CancelledMessage()
    {
        // AC-7 (S-10): the form is open, the job is cancelled — the cancellation is named, not the version.
        var owner = await AsAsync("sahip");
        var finance = await AsAsync("finans");
        var job = await PlannedJobAsync(owner); // Finance opens the form on this version
        (await TransitionJobAsync(owner, job, "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await CollectAsync(finance, job, LineId(job, 0), "95000");

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("job/cancelled");
        problem.GetProperty("title").GetString().ShouldBe("İş iptal edilmiş, tahsilat işlenemez.");
        PlanRows(await GetJobAsync(owner, Id(job))).ShouldBe(PlanRows(job));
    }
}
