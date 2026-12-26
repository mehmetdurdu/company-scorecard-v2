using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0005: collect a plan line and undo it through the API (today: 2026-12-20, Istanbul).</summary>
public class CollectionEndpointsTests(ApiFixture fixture) : JobTest(fixture)
{
    [Theory]
    [InlineData("sahip", false)]
    [InlineData("finans", false)]
    [InlineData("sahip", true)]
    [InlineData("finans", true)]
    public async Task FullCollection_LineCollected_DateAndNoteShown(string role, bool completed)
    {
        // AC-1: AKTİF and TAMAMLANDI; the date and the note are stored and shown on the panel.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        if (completed)
        {
            job = await JsonAsync(await TransitionJobAsync(owner, job, "Complete"));
        }

        var response = await CollectAsync(await AsAsync(role), job, LineId(job, 1), "95000", "2026-11-28", "  Havale, Ziraat  ");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var shown = await GetJobAsync(owner, Id(job));
        PlanRows(shown).ShouldBe(["2026-10 95000.00 Pending", "2026-11 95000.00 Collected", "2026-12 95000.00 Pending"]);
        var line = PlanLine(shown, 1);
        line.GetProperty("collectedOn").GetString().ShouldBe("2026-11-28");
        line.GetProperty("note").GetString().ShouldBe("Havale, Ziraat");
        line.GetProperty("overdue").GetBoolean().ShouldBeFalse();
        line.GetProperty("id").GetGuid().ShouldBe(LineId(job, 1));
        PlanLine(shown, 0).GetProperty("collectedOn").ValueKind.ShouldBe(JsonValueKind.Null);
        shown.GetProperty("canCollect").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Partial_SplitsBelow_RemainderCollectableAgain()
    {
        // AC-2: ₺95.000 line, ₺30.000,50 collected → ₺30.000,50 TAHSİL_EDİLDİ on top, ₺64.999,50 BEKLİYOR right below;
        // the total never moves and the remainder can be split and collected again.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var split = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "30000.50"));

        PlanRows(split).ShouldBe(
        [
            "2026-10 30000.50 Collected", "2026-10 64999.50 Pending", "2026-11 95000.00 Pending", "2026-12 95000.00 Pending",
        ]);
        PlanTotals(split).Total.ShouldBe("285000.00");
        LineId(split, 0).ShouldBe(LineId(job, 0)); // the collected part keeps the line

        var again = await JsonAsync(await CollectAsync(owner, split, LineId(split, 1), "4999.50"));
        var last = await JsonAsync(await CollectAsync(owner, again, LineId(again, 2), "60000"));

        PlanRows(last).ShouldBe(
        [
            "2026-10 30000.50 Collected", "2026-10 4999.50 Collected", "2026-10 60000.00 Collected",
            "2026-11 95000.00 Pending", "2026-12 95000.00 Pending",
        ]);
        PlanTotals(last).ShouldBe(("95000.00", "95000.00", "190000.00", "285000.00"));
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(5);
    }

    [Fact]
    public async Task Partial_At120Lines_Rejected_FullAccepted()
    {
        // AC-2 (G1): a split needs a 121st line — refused, nothing changes; a full collection is accepted.
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "120.00");
        var lines = Enumerable.Range(0, 120).Select(i => Line(new Domain.Periods.Period(2027, 1).AddMonths(i).ToString(), "1")).ToArray();
        job = await JsonAsync(await SavePlanAsync(owner, job, "Manual", lines));

        var partial = await CollectAsync(owner, job, LineId(job, 0), "0.50");

        partial.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(partial)).GetProperty("errors").GetProperty("amount")[0].GetString()
            .ShouldBe("Plan en çok 120 satır olabilir; önce planı düzenleyin.");
        (await GetJobAsync(owner, Id(job))).GetProperty("version").GetUInt32().ShouldBe(Version(job));

        var full = await CollectAsync(owner, job, LineId(job, 0), "1");

        full.StatusCode.ShouldBe(HttpStatusCode.OK);
        PlanRows(await JsonAsync(full))[0].ShouldBe("2027-01 1.00 Collected");
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(120);
    }

    [Fact]
    public async Task InvalidInput_FieldErrorsInOneResponse_NothingChanges()
    {
        // AC-3 / Requirement 13: every field at once, under its field; the line and the job stay as they were.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var response = await CollectAsync(owner, job, LineId(job, 0), "95000.01", "2026-12-21", new string('n', 501));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await JsonAsync(response)).GetProperty("errors");
        errors.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ShouldBe(["amount", "collectedOn", "note"]);
        errors.GetProperty("amount")[0].GetString().ShouldBe("Tutar satır tutarını (₺95.000) aşamaz.");
        errors.GetProperty("collectedOn")[0].GetString().ShouldBe("Tahsilat tarihi bugünden sonra olamaz.");
        errors.GetProperty("note")[0].GetString().ShouldBe("Not en çok 500 karakter olabilir.");
        var after = await GetJobAsync(owner, Id(job));
        PlanRows(after).ShouldBe(PlanRows(job));
        Version(after).ShouldBe(Version(job));
    }

    [Theory]
    [InlineData("0", "amount", "Tutar en az ₺0,01 olmalı.")]
    [InlineData("-5", "amount", "Tutar en az ₺0,01 olmalı.")]
    [InlineData("10.555", "amount", "Tutar en fazla iki ondalık hane içerebilir.")]
    [InlineData("abc", "amount", "Tutar bir sayı olmalı.")]
    public async Task InvalidAmount_Rejected(string amount, string field, string message)
    {
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var response = await CollectAsync(owner, job, LineId(job, 0), amount);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("errors").GetProperty(field)[0].GetString().ShouldBe(message);
        PlanRows(await GetJobAsync(owner, Id(job))).ShouldBe(PlanRows(job));
    }

    [Fact]
    public async Task DateBounds_EarliestAndToday_Accepted_Outside_Rejected()
    {
        // AC-3: 01.01.2000 … today, both inclusive; a date before the line's period or the job's start is fine.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var early = await CollectAsync(owner, job, LineId(job, 0), "95000", "1999-12-31");
        var missing = await CollectAsync(owner, job, LineId(job, 0), "95000", null);

        (await JsonAsync(early)).GetProperty("errors").GetProperty("collectedOn")[0].GetString().ShouldBe("Tahsilat tarihi 01.01.2000'den önce olamaz.");
        (await JsonAsync(missing)).GetProperty("errors").GetProperty("collectedOn")[0].GetString().ShouldBe("Tahsilat tarihi zorunlu.");
        var first = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000", "2000-01-01"));
        var second = await JsonAsync(await CollectAsync(owner, first, LineId(first, 1), "95000", Today));
        PlanLine(second, 0).GetProperty("collectedOn").GetString().ShouldBe("2000-01-01");
        PlanLine(second, 1).GetProperty("collectedOn").GetString().ShouldBe(Today);
    }

    [Fact]
    public async Task Tomorrow_Rejected_2330Istanbul_TodayAccepted()
    {
        // AC-3, plan R5: "today" is the organization's (Istanbul, UTC+3). 20:30Z is 23:30 on the 20th there. The clock
        // is set before signing in, so the session's token is fresh at that hour.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 20, 20, 30, 0, TimeSpan.Zero));
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var tomorrow = await CollectAsync(owner, job, LineId(job, 0), "95000", "2026-12-21");
        var today = await CollectAsync(owner, job, LineId(job, 0), "95000", "2026-12-20");

        (await JsonAsync(tomorrow)).GetProperty("errors").GetProperty("collectedOn")[0].GetString()
            .ShouldBe("Tahsilat tarihi bugünden sonra olamaz.");
        today.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Past midnight in Istanbul (21:30Z = 00:30 on the 21st) the 21st is today.
        Fixture.Clock.Advance(TimeSpan.FromHours(1));
        owner = await AsAsync("sahip"); // an hour on: a fresh token
        var afterMidnight = await CollectAsync(owner, await JsonAsync(today), LineId(job, 1), "95000", "2026-12-21");

        afterMidnight.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Undo_BackToPending_NotMerged()
    {
        // AC-4: the line is BEKLİYOR again, date and note gone, amount and period kept; the split stays split.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        var split = await JsonAsync(await CollectAsync(owner, job, LineId(job, 2), "30000.50", note: "Kapora"));

        var response = await UndoAsync(await AsAsync("finans"), split, LineId(split, 2));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var undone = await JsonAsync(response);
        PlanRows(undone).ShouldBe(
        [
            "2026-10 95000.00 Pending", "2026-11 95000.00 Pending", "2026-12 30000.50 Pending", "2026-12 64999.50 Pending",
        ]);
        PlanLine(undone, 2).GetProperty("collectedOn").ValueKind.ShouldBe(JsonValueKind.Null);
        PlanLine(undone, 2).GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        PlanTotals(undone).ShouldBe(("0.00", "190000.00", "285000.00", "285000.00"));
    }

    [Fact]
    public async Task UndoPending_Rejected()
    {
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);

        var response = await UndoAsync(owner, job, LineId(job, 0));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        Code(await JsonAsync(response)).ShouldBe("job/line-not-collected");
        Version(await GetJobAsync(owner, Id(job))).ShouldBe(Version(job));
    }

    [Fact]
    public async Task CollectCollectedLine_Rejected_NothingChanges()
    {
        // AC-4: a collection is never changed in place — undo and collect again.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000", "2026-12-01", "İlk"));

        var response = await CollectAsync(owner, collected, LineId(job, 0), "50000", "2026-12-10", "İkinci");

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("job/line-already-collected");
        problem.GetProperty("title").GetString().ShouldBe("Satır zaten tahsil edilmiş.");
        var after = await GetJobAsync(owner, Id(job));
        PlanRows(after).ShouldBe(PlanRows(collected));
        PlanLine(after, 0).GetProperty("collectedOn").GetString().ShouldBe("2026-12-01");
        PlanLine(after, 0).GetProperty("note").GetString().ShouldBe("İlk");
    }

    [Fact]
    public async Task Totals_CollectedOverdueRemaining()
    {
        // AC-6: Geciken = the GECİKTİ lines (October, November: their month ended before today); Kalan = every pending
        // line, overdue included; collected + remaining = the contract; a collected line is never overdue.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        PlanTotals(job).ShouldBe(("0.00", "190000.00", "285000.00", "285000.00"));

        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "30000.50"));

        PlanTotals(collected).ShouldBe(("30000.50", "159999.50", "254999.50", "285000.00"));
        PlanLine(collected, 0).GetProperty("overdue").GetBoolean().ShouldBeFalse();
        PlanLine(collected, 1).GetProperty("overdue").GetBoolean().ShouldBeTrue();

        // The seed: İŞ-001's oldest line collected, the other two overdue.
        PlanTotals(await GetJobAsync(await AsAsync("satis"), BoreasJob(1))).ShouldBe(("71666.66", "143333.34", "143333.34", "215000.00"));
    }

    [Fact]
    public async Task CompletedJob_CollectAndUndo()
    {
        // AC-7: TAMAMLANDI takes collections and undoes; its plan editor stays closed (0004).
        var owner = await AsAsync("sahip");
        var job = await GetJobAsync(owner, BoreasJob(2)); // seed: ₺37.250,25 collected + ₺37.250,25 pending

        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 1), "37250.25"));
        var undone = await UndoAsync(owner, collected, LineId(collected, 0));

        undone.StatusCode.ShouldBe(HttpStatusCode.OK);
        var after = await JsonAsync(undone);
        PlanRows(after).ShouldBe(["2026-08 37250.25 Pending", "2026-08 37250.25 Collected"]);
        after.GetProperty("canEditPlan").GetBoolean().ShouldBeFalse();
        after.GetProperty("canCollect").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task CancelledJob_Rejected()
    {
        // AC-7: İPTAL — neither collect nor undo; earlier collections stay, read-only.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000"));
        var cancelled = await JsonAsync(await TransitionJobAsync(owner, collected, "Cancel"));

        var collect = await CollectAsync(owner, cancelled, LineId(job, 1), "95000");
        var undo = await UndoAsync(owner, cancelled, LineId(job, 0));

        foreach (var response in new[] { collect, undo })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            var problem = await JsonAsync(response);
            Code(problem).ShouldBe("job/cancelled");
            problem.GetProperty("title").GetString().ShouldBe("İş iptal edilmiş, tahsilat işlenemez.");
        }

        var after = await GetJobAsync(owner, Id(job));
        PlanRows(after).ShouldBe(["2026-10 95000.00 Collected", "2026-11 95000.00 Pending", "2026-12 95000.00 Pending"]);
        after.GetProperty("canCollect").GetBoolean().ShouldBeFalse();
        Version(after).ShouldBe(Version(cancelled));
    }

    [Fact]
    public async Task EveryWrite_AppendsEvent()
    {
        // AC-8: who, when, the line, period, amount, date, note and the remainder line of a split; the undo too.
        var finance = await AsAsync("finans");
        var financeId = await UserIdAsync("finans");
        var job = await PlannedJobAsync(await AsAsync("sahip"));
        var split = await JsonAsync(await CollectAsync(finance, job, LineId(job, 2), "30000.50", "2026-12-15", "Kapora"));
        await UndoAsync(finance, split, LineId(split, 2));

        await using var db = ContextFor(Boreas);
        var events = await db.EventLog
            .Where(e => e.EntityId == Id(job) && (e.EventType == "job.revenue-line-collected" || e.EventType == "job.revenue-line-uncollected"))
            .ToListAsync();
        // One line each; the ids (Guid v7) are not an order within a millisecond (VERIFY round 1, M-1), so by type.
        events = [
            events.Where(e => e.EventType == "job.revenue-line-collected").ShouldHaveSingleItem(),
            events.Where(e => e.EventType == "job.revenue-line-uncollected").ShouldHaveSingleItem(),
        ];
        events.ShouldAllBe(e => e.ActorUserId == financeId && e.OccurredAt == ApiFixture.Start);
        using (var collected = JsonDocument.Parse(events[0].Data))
        {
            var data = collected.RootElement;
            data.GetProperty("lineId").GetGuid().ShouldBe(LineId(job, 2));
            data.GetProperty("period").GetString().ShouldBe("2026-12");
            data.GetProperty("lineAmount").GetDecimal().ShouldBe(95_000m);
            data.GetProperty("amount").GetDecimal().ShouldBe(30_000.50m);
            data.GetProperty("collectedOn").GetString().ShouldBe("2026-12-15");
            data.GetProperty("note").GetString().ShouldBe("Kapora");
            data.GetProperty("remainder").GetProperty("lineId").GetGuid().ShouldBe(LineId(split, 3));
            data.GetProperty("remainder").GetProperty("amount").GetDecimal().ShouldBe(64_999.50m);
        }

        using var undone = JsonDocument.Parse(events[1].Data);
        undone.RootElement.GetProperty("lineId").GetGuid().ShouldBe(LineId(job, 2));
        undone.RootElement.GetProperty("collectedOn").GetString().ShouldBe("2026-12-15");
        undone.RootElement.GetProperty("pastPeriodCorrection").GetBoolean().ShouldBeFalse(); // December: the current month
        (await db.EventLog.CountAsync(e => e.EntityId == Id(job) && e.EventType == "job.past-period-correction")).ShouldBe(0);
    }

    [Fact]
    public async Task UndoPastPeriod_FlaggedCorrection_OverdueCollect_NotFlagged()
    {
        // AC-8 (G3, BR-12): collecting an overdue line is the normal flow; undoing a past-period line lowers a closed
        // month's actual — written once more as a correction naming the period.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000"));

        await using (var db = ContextFor(Boreas))
        {
            (await db.EventLog.CountAsync(e => e.EntityId == Id(job) && e.EventType == "job.past-period-correction")).ShouldBe(0);
        }

        await UndoAsync(owner, collected, LineId(job, 0));

        await using var after = ContextFor(Boreas);
        var events = await after.EventLog.Where(e => e.EntityId == Id(job)).ToListAsync();
        // Both lines of the undo come from one save: their ids (Guid v7, same millisecond) do not order them
        // (VERIFY round 1, M-1) — each is asserted by its type, exactly once.
        var uncollected = events.Where(e => e.EventType == "job.revenue-line-uncollected").ShouldHaveSingleItem();
        var corrected = events.Where(e => e.EventType == "job.past-period-correction").ShouldHaveSingleItem();
        uncollected.OccurredAt.ShouldBe(corrected.OccurredAt);
        using var undone = JsonDocument.Parse(uncollected.Data);
        undone.RootElement.GetProperty("pastPeriodCorrection").GetBoolean().ShouldBeTrue();
        using var correction = JsonDocument.Parse(corrected.Data);
        correction.RootElement.GetProperty("periods").EnumerateArray().Select(p => p.GetString()).ShouldBe(["2026-10"]);
    }

    [Fact]
    public async Task OtherTenantLine_NotFound_NoLeak()
    {
        // AC-11 (plan R12): Boreas never reaches Ege's line — neither by Ege's job nor through its own job's address.
        var owner = await AsAsync("sahip");
        var egeOwner = await AsAsync("sahip", 1);
        var egeJob = await GetJobAsync(egeOwner, DemoSeeder.JobId(1, 1));
        var boreasJob = await GetJobAsync(owner, BoreasJob(1));
        var pending = LineId(egeJob, 1);
        var collected = LineId(egeJob, 0);

        var responses = new[]
        {
            await CollectAsync(owner, egeJob, pending, "1"),
            await UndoAsync(owner, egeJob, collected),
            await CollectAsync(owner, boreasJob, pending, "1"),
            await UndoAsync(owner, boreasJob, collected),
        };

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            var body = await response.Content.ReadAsStringAsync();
            body.ShouldNotContain("Ege", Case.Insensitive);
            body.ShouldNotContain(pending.ToString());
        }

        var egeAfter = await GetJobAsync(egeOwner, Id(egeJob));
        PlanRows(egeAfter).ShouldBe(PlanRows(egeJob));
        Version(egeAfter).ShouldBe(Version(egeJob));
        Version(await GetJobAsync(owner, BoreasJob(1))).ShouldBe(Version(boreasJob));
    }

    [Fact]
    public async Task OtherJobsLine_NotFound()
    {
        // AC-11: a line is collected only through its own job's address.
        var owner = await AsAsync("sahip");
        var active = await GetJobAsync(owner, BoreasJob(1));
        var completed = await GetJobAsync(owner, BoreasJob(2));

        var collect = await CollectAsync(owner, active, LineId(completed, 1), "1");
        var undo = await UndoAsync(owner, active, LineId(completed, 0));
        var unknown = await CollectAsync(owner, active, Guid.CreateVersion7(), "1");

        collect.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        undo.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        PlanRows(await GetJobAsync(owner, BoreasJob(2))).ShouldBe(PlanRows(completed));
        Version(await GetJobAsync(owner, BoreasJob(1))).ShouldBe(Version(active));
    }
}
