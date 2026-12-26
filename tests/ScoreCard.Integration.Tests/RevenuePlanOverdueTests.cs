using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0004, AC-8 / BR-5: GECİKTİ is computed with the organization's today (Europe/Istanbul, UTC+3).</summary>
public class RevenuePlanOverdueTests(ApiFixture fixture) : JobTest(fixture)
{
    [Fact]
    public async Task LastDayOfMonth_2330Istanbul_NotOverdue()
    {
        Fixture.Clock.Set(new DateTimeOffset(2026, 11, 30, 20, 30, 0, TimeSpan.Zero)); // 30.11.2026 23:30 İstanbul
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "300000.00");
        var saved = await SavePlanAsync(owner, job, "EqualInstallments",
            [Line("2026-10", "100000"), Line("2026-11", "100000"), Line("2026-12", "100000")], 3, "2026-10");
        saved.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);

        var lastEvening = Overdue(await GetJobAsync(owner, Id(job)));
        Fixture.Clock.Set(new DateTimeOffset(2026, 11, 30, 21, 0, 0, TimeSpan.Zero)); // 01.12.2026 00:00 İstanbul
        var nextMorning = Overdue(await GetJobAsync(await AsAsync("sahip"), Id(job))); // a fresh sign-in: tokens live 15 min

        lastEvening.ShouldBe([true, false, false]); // the current month's line is never overdue
        nextMorning.ShouldBe([true, true, false]);
    }

    [Fact]
    public async Task Overdue_IsALabel_StatusStaysPending()
    {
        var owner = await AsAsync("sahip");

        var job = await GetJobAsync(owner, BoreasJob(1)); // seeded plan, its periods in the past

        var lines = job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray().ToList();
        lines.ShouldContain(l => l.GetProperty("overdue").GetBoolean());
        // Spec 0005, Requirement 14 (R-02, MehmetDurdu25, 2026-12-26): the seed collects the oldest line. GECİKTİ stays a
        // label: every overdue line is still Pending, and a collected line is never overdue.
        lines.Where(l => l.GetProperty("overdue").GetBoolean())
            .ShouldAllBe(l => l.GetProperty("status").GetString() == "Pending");
        lines.ShouldContain(l => l.GetProperty("status").GetString() == "Collected");
        lines.Where(l => l.GetProperty("status").GetString() == "Collected")
            .ShouldAllBe(l => !l.GetProperty("overdue").GetBoolean());
    }

    private static bool[] Overdue(System.Text.Json.JsonElement job) =>
        [.. job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("overdue").GetBoolean())];
}
