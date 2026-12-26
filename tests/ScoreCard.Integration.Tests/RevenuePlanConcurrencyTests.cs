using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0004, Requirements 8 and 10: one plan per save, old versions refused, closed jobs say so.</summary>
public class RevenuePlanConcurrencyTests(ApiFixture fixture) : JobTest(fixture)
{
    [Fact]
    public async Task StaleVersion_409_PlanUnchanged()
    {
        var owner = await AsAsync("sahip");
        var finance = await AsAsync("finans");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        await SavePlanAsync(finance, job, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01");

        var stale = await SavePlanAsync(owner, job, "OneTime", [Line("2027-05", "285000")], firstPeriod: "2027-05");

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        Code(await JsonAsync(stale)).ShouldBe("job/conflict");
        PlanLines(await GetJobAsync(owner, Id(job))).ShouldBe([("2027-01", "285000.00")]);
    }

    [Fact]
    public async Task FrozenClock_SecondEditOnOldVersion_409()
    {
        // The clock never moves in this test: the same body saved twice changes nothing but the plan's revision —
        // still the job row changes, so a third save on the first version is refused (plan R2, round 1 M-2).
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        var lines = new[] { Line("2026-12", "95000"), Line("2027-01", "95000"), Line("2027-02", "95000") };
        var set = await JsonAsync(await SavePlanAsync(owner, job, "EqualInstallments", lines, 3, "2026-12"));

        var edited = await SavePlanAsync(owner, set, "EqualInstallments", lines, 3, "2026-12");
        var onOld = await SavePlanAsync(owner, set, "EqualInstallments", lines, 3, "2026-12");

        edited.StatusCode.ShouldBe(HttpStatusCode.OK);
        Version(await JsonAsync(edited)).ShouldNotBe(Version(set));
        onOld.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ParallelFirstSetups_OnePlan()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            SavePlanAsync(owner, job, "OneTime", [Line($"2027-{i + 1:D2}", "285000")], firstPeriod: $"2027-{i + 1:D2}"))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(responses.Length - 1);
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(1);
    }

    [Fact]
    public async Task JobClosedWhileEditing_ClosedMessage()
    {
        var owner = await AsAsync("sahip");
        var finance = await AsAsync("finans");
        var job = await OpenDirectForAsync(owner, amount: "285000.00"); // Finance opens the editor on this version
        (await TransitionJobAsync(owner, job, "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await SavePlanAsync(finance, job, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01");

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("job/closed");
        problem.GetProperty("title").GetString().ShouldBe("İş sonuçlanmış, değiştirilemez.");
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(0);
    }
}
