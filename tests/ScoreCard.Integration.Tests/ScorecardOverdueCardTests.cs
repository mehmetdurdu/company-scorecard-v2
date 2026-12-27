using System.Net;
using System.Text.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Spec 0006, Requirement 8 (AC-7, AC-11): the "Geciken tahsilat" card — GECİKTİ lines (BEKLİYOR, period over; BR-5) of
/// jobs that are not cancelled (G4). Seeded on 20.12.2026: Boreas' AKTİF job has 2026-01 ₺71.666,66 and 2026-02
/// ₺71.666,68 pending, its TAMAMLANDI job the 2026-08 remainder ₺37.250,25; Ege 2026-01 ₺48.833,33, 2026-02 ₺48.833,34 and
/// the 2026-09 remainder ₺20.625.
/// </summary>
public class ScorecardOverdueCardTests(ApiFixture fixture) : TargetTest(fixture)
{
    private const string Key = "overdue-collections";

    private static async Task<string> OverdueAsync(Session session)
    {
        var card = await CardAsync(session, Key);
        return $"{card.GetProperty("value").GetString()} · {card.GetProperty("count").GetInt32()} satır · {card.GetProperty("subCount").GetInt32()} iş";
    }

    private static Guid PendingLine(JsonElement job, string period) =>
        job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray()
            .First(l => l.GetProperty("status").GetString() == "Pending" && l.GetProperty("period").GetString() == period)
            .GetProperty("id").GetGuid();

    [Fact]
    public async Task Seeded_TotalLinesAndJobs_ToTheKurus()
    {
        (await OverdueAsync(await AsAsync("sahip"))).ShouldBe("180583.59 · 3 satır · 2 iş");
        (await OverdueAsync(await AsAsync("sahip", 1))).ShouldBe("118291.67 · 3 satır · 2 iş");
    }

    [Fact]
    public async Task CancelledJob_NotCounted()
    {
        var owner = await AsAsync("sahip");
        (await TransitionJobAsync(owner, await GetJobAsync(owner, BoreasJob(1)), "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await OverdueAsync(owner)).ShouldBe("37250.25 · 1 satır · 1 iş"); // G4: its BEKLİYOR lines leave the card
    }

    [Fact]
    public async Task CollectedAndCurrentPeriod_NotCounted()
    {
        var owner = await AsAsync("sahip");
        var job = await GetJobAsync(owner, BoreasJob(1));
        (await CollectAsync(owner, job, PendingLine(job, "2026-01"), "71666.66")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await OverdueAsync(owner)).ShouldBe("108916.93 · 2 satır · 2 iş"); // TAHSİL_EDİLDİ leaves

        await PlannedJobAsync(owner, "3000.01", ("2026-11", "1000.01"), ("2026-12", "2000"));

        (await OverdueAsync(owner)).ShouldBe("109916.94 · 3 satır · 3 iş"); // November is late; December is the current month
    }

    [Fact]
    public async Task PartialCollection_RemainderStaysLate()
    {
        var owner = await AsAsync("sahip");
        var job = await GetJobAsync(owner, BoreasJob(1));
        (await CollectAsync(owner, job, PendingLine(job, "2026-02"), "0.01")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await OverdueAsync(owner)).ShouldBe("180583.58 · 3 satır · 2 iş");
    }

    [Fact]
    public async Task UndoCollection_LateAgain()
    {
        // Plan R1 b: the overdue card follows a collection's undo (ScorecardPipelineCardTests keeps the other two cards).
        var owner = await AsAsync("sahip");
        var job = await GetJobAsync(owner, BoreasJob(1));
        var undone = await UndoAsync(owner, job, LineId(job, 0)); // the seeded 2025-12 collection

        undone.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await OverdueAsync(owner)).ShouldBe("252250.25 · 4 satır · 2 iş");
    }

    [Fact]
    public async Task NoneLate_ZeroCard()
    {
        var ege = await AsAsync("sahip", 1);
        (await TransitionJobAsync(ege, await GetJobAsync(ege, DemoSeederJob(1)), "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var completed = await GetJobAsync(ege, DemoSeederJob(2));
        (await CollectAsync(ege, completed, PendingLine(completed, "2026-09"), "20625")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var card = await CardAsync(ege, Key);

        (await OverdueAsync(ege)).ShouldBe("0.00 · 0 satır · 0 iş"); // "₺0" and "Geciken tahsilat yok" (I-1)
        card.GetProperty("value").ValueKind.ShouldBe(JsonValueKind.String);
    }

    [Fact]
    public async Task OwnOrganizationOnly()
    {
        var boreas = await AsAsync("sahip");
        var ege = await AsAsync("sahip", 1);
        var before = await OverdueAsync(boreas);

        (await TransitionJobAsync(ege, await GetJobAsync(ege, DemoSeederJob(1)), "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await OverdueAsync(boreas)).ShouldBe(before);
        (await OverdueAsync(ege)).ShouldBe("20625.00 · 1 satır · 1 iş");
    }

    private static Guid DemoSeederJob(int position) => ScoreCard.Infrastructure.Seed.DemoSeeder.JobId(1, position);
}
