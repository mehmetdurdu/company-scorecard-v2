using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0004: set, edit and read a job's revenue plan through the API (today: 2026-12-20, Istanbul).</summary>
public class RevenuePlanEndpointsTests(ApiFixture fixture) : JobTest(fixture)
{
    [Theory]
    [InlineData("sahip")]
    [InlineData("finans")]
    public async Task OneTime_SinglePendingLine_NoteGone(string role)
    {
        var owner = await AsAsync("sahip");
        var writer = await AsAsync(role);
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        job.GetProperty("hasRevenuePlan").GetBoolean().ShouldBeFalse();

        var response = await SavePlanAsync(writer, job, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = await JsonAsync(response);
        saved.GetProperty("hasRevenuePlan").GetBoolean().ShouldBeTrue();
        var plan = saved.GetProperty("revenuePlan");
        plan.GetProperty("template").GetString().ShouldBe("OneTime");
        plan.GetProperty("total").GetString().ShouldBe("285000.00");
        var line = plan.GetProperty("lines")[0];
        line.GetProperty("period").GetString().ShouldBe("2027-01");
        line.GetProperty("amount").GetString().ShouldBe("285000.00");
        line.GetProperty("status").GetString().ShouldBe("Pending");
        line.GetProperty("overdue").GetBoolean().ShouldBeFalse();
        var listed = (await ListAsync(owner)).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == Id(job));
        listed.GetProperty("hasRevenuePlan").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task EqualInstallments_SumEqualsContract()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "775000.00");
        var preview = await JsonAsync(await PreviewPlanAsync(owner, Id(job), new { template = "EqualInstallments", installments = 6, firstPeriod = "2026-10" }));
        var lines = preview.GetProperty("lines").EnumerateArray()
            .Select(l => Line(l.GetProperty("period").GetString()!, l.GetProperty("amount").GetString()!)).ToArray();

        var saved = await JsonAsync(await SavePlanAsync(owner, job, "EqualInstallments", lines, 6, "2026-10"));

        PlanLines(saved).ShouldBe(
        [
            ("2026-10", "129166.66"), ("2026-11", "129166.66"), ("2026-12", "129166.66"),
            ("2027-01", "129166.66"), ("2027-02", "129166.66"), ("2027-03", "129166.70"),
        ]);
        saved.GetProperty("revenuePlan").GetProperty("total").GetString().ShouldBe("775000.00");
        saved.GetProperty("revenuePlan").GetProperty("template").GetString().ShouldBe("EqualInstallments");
        saved.GetProperty("revenuePlan").GetProperty("installments").GetInt32().ShouldBe(6);
    }

    [Fact]
    public async Task Preview_Template_MakesLines_AndCountErrors()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "1.00");

        var hundred = await PreviewPlanAsync(owner, Id(job), new { template = "EqualInstallments", installments = 100, firstPeriod = "2027-01" });
        var tooMany = await PreviewPlanAsync(owner, Id(job), new { template = "EqualInstallments", installments = 101, firstPeriod = "2027-01" });
        var outOfRange = await PreviewPlanAsync(owner, Id(job), new { template = "EqualInstallments", installments = 121, firstPeriod = "2027-01" });

        (await JsonAsync(hundred)).GetProperty("lines").GetArrayLength().ShouldBe(100);
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(tooMany)).GetProperty("errors").GetProperty("installments")[0].GetString().ShouldBe("Taksit sayısı bu tutar için çok büyük.");
        (await JsonAsync(outOfRange)).GetProperty("errors").GetProperty("installments")[0].GetString().ShouldBe("Taksit sayısı 2 ile 120 arasında olmalı.");
    }

    [Fact]
    public async Task Preview_Lines_TotalAndDifferenceFromTheApi()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");

        var over = await JsonAsync(await PreviewPlanAsync(owner, Id(job), new { lines = new[] { Line("2026-12", "100000"), Line("2027-01", "190000") } }));
        var equal = await JsonAsync(await PreviewPlanAsync(owner, Id(job), new { lines = new[] { Line("2026-12", "95000"), Line("2027-01", "190000") } }));

        over.GetProperty("total").GetString().ShouldBe("290000.00");
        over.GetProperty("difference").GetString().ShouldBe("5000.00");
        over.GetProperty("equal").GetBoolean().ShouldBeFalse();
        over.GetProperty("message").GetString().ShouldBe("Satırların toplamı sözleşme tutarından ₺5.000 fazla.");
        equal.GetProperty("equal").GetBoolean().ShouldBeTrue();
        equal.GetProperty("difference").GetString().ShouldBe("0.00");
    }

    [Fact]
    public async Task Manual_AddRemoveEdit_SamePeriodTwice()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");

        var saved = await JsonAsync(await SavePlanAsync(owner, job, "Manual",
            [Line("2027-02", "85000"), Line("2026-12", "100000"), Line("2026-12", "100000.00")]));

        PlanLines(saved).ShouldBe([("2026-12", "100000.00"), ("2026-12", "100000.00"), ("2027-02", "85000.00")]);
        saved.GetProperty("revenuePlan").GetProperty("template").GetString().ShouldBe("Manual");
    }

    [Theory]
    [InlineData("284999.99", "₺0,01 eksik")]
    [InlineData("285000.01", "₺0,01 fazla")]
    [InlineData("280000", "₺5.000 eksik")]
    public async Task TotalMismatch_Rejected_PlanUnchanged(string amount, string expected)
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");

        var response = await SavePlanAsync(owner, job, "Manual", [Line("2026-12", amount)]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("revenue-plan/total-mismatch");
        problem.GetProperty("errors").GetProperty("total")[0].GetString().ShouldBe($"Satırların toplamı sözleşme tutarından {expected}.");
        (await GetJobAsync(owner, Id(job))).GetProperty("hasRevenuePlan").GetBoolean().ShouldBeFalse();
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(0);
    }

    [Fact]
    public async Task InvalidLines_FieldErrorsInOneResponse()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");

        var response = await SavePlanAsync(owner, job, "Manual",
        [
            Line("2026-12", "0"), Line("2026-12", "-1"), Line("2026-12", "10.555"), Line("2026-12", "abc"),
            Line("1999-12", "1"), Line("2037-01", "1"), Line("x", "1"),
        ]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var fields = (await JsonAsync(response)).GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal);
        fields.ShouldBe(
        [
            "lines[0].amount", "lines[1].amount", "lines[2].amount", "lines[3].amount",
            "lines[4].period", "lines[5].period", "lines[6].period",
        ]);
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public async Task LineCount_OutOfRange_Rejected(int count)
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "121.00");
        var lines = Enumerable.Range(0, count).Select(i => Line(new Period(2027, 1).AddMonths(i).ToString(), "1")).ToArray();

        var response = await SavePlanAsync(owner, job, "Manual", lines);

        (await JsonAsync(response)).GetProperty("errors").GetProperty("lines")[0].GetString().ShouldBe("Plan en az 1, en çok 120 satır içerir.");
    }

    [Fact]
    public async Task BoundaryValues_Accepted_StoredWithoutLoss()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "119.01");
        // 120 lines: Ocak 2000 (the earliest) · ₺0,01, 118 × ₺1, and the start month + 120 (Aralık 2036) · ₺1.
        var lines = Enumerable.Range(0, 118).Select(i => Line(new Period(2027, 1).AddMonths(i).ToString(), "1"))
            .Prepend(Line("2000-01", "0.01"))
            .Append(Line("2036-12", "1"))
            .ToArray();

        var saved = await JsonAsync(await SavePlanAsync(owner, job, "Manual", lines));

        PlanLines(saved).Count.ShouldBe(120);
        PlanLines(saved)[0].ShouldBe(("2000-01", "0.01"));
        PlanLines(saved)[^1].ShouldBe(("2036-12", "1.00"));
        saved.GetProperty("revenuePlan").GetProperty("total").GetString().ShouldBe("119.01");
    }

    [Fact]
    public async Task Edit_ReplacesAllLines()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        var first = await JsonAsync(await SavePlanAsync(owner, job, "EqualInstallments",
            [Line("2026-12", "95000"), Line("2027-01", "95000"), Line("2027-02", "95000")], 3, "2026-12"));

        var edited = await JsonAsync(await SavePlanAsync(owner, first, "OneTime", [Line("2027-06", "285000")], firstPeriod: "2027-06"));

        PlanLines(edited).ShouldBe([("2027-06", "285000.00")]);
        edited.GetProperty("revenuePlan").GetProperty("template").GetString().ShouldBe("OneTime");
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(1);
    }

    [Fact]
    public async Task UnchangedEqualPlan_SavedAgain_KeepsTemplate()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        var lines = new[] { Line("2026-12", "95000"), Line("2027-01", "95000"), Line("2027-02", "95000") };
        var first = await JsonAsync(await SavePlanAsync(owner, job, "EqualInstallments", lines, 3, "2026-12"));

        var again = await JsonAsync(await SavePlanAsync(owner, first, "EqualInstallments", lines, 3, "2026-12"));

        again.GetProperty("revenuePlan").GetProperty("template").GetString().ShouldBe("EqualInstallments");
    }

    [Fact]
    public async Task FailedSave_ThroughTheApi_OldPlanIntact()
    {
        // VERIFY 0004, M-1: the save itself is all or nothing. A trigger makes the new line's insert fail inside the
        // handler's write; the old line, the job's version and the event log are as they were (Requirement 5, AC-6).
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        var set = await JsonAsync(await SavePlanAsync(owner, job, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01"));
        int eventsBefore;
        await using (var db = ContextFor(Boreas))
        {
            eventsBefore = await db.EventLog.CountAsync(e => e.EntityId == Id(job));
        }

        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await Exec(connection, $"""
            CREATE FUNCTION fail_plan_line() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'plan line insert refused (test)'; END $$;
            CREATE TRIGGER fail_plan_line BEFORE INSERT ON revenue_lines FOR EACH ROW
            WHEN (NEW.job_id = '{Id(job)}') EXECUTE FUNCTION fail_plan_line();
            """);
        HttpResponseMessage failed;
        try
        {
            failed = await SavePlanAsync(owner, set, "Manual", [Line("2027-02", "185000"), Line("2027-03", "100000")]);
        }
        finally
        {
            await Exec(connection, "DROP TRIGGER fail_plan_line ON revenue_lines; DROP FUNCTION fail_plan_line();");
        }

        // 500, and only 500: the request passed every rule and failed inside the write. A 400/409/422 would mean it
        // never reached the write, and this test would no longer prove the save is all or nothing (round 3, L-2).
        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var after = await GetJobAsync(owner, Id(job));
        PlanLines(after).ShouldBe([("2027-01", "285000.00")]);
        Version(after).ShouldBe(Version(set));
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(1);
        await using (var db = ContextFor(Boreas))
        {
            (await db.EventLog.CountAsync(e => e.EntityId == Id(job))).ShouldBe(eventsBefore);
        }
    }

    private static async Task Exec(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task FailedSave_OldPlanIntact()
    {
        // The save's shape — old lines removed, new ones added, the job row changed — fails as a whole when the
        // job row was changed meanwhile: nothing of it is kept (Requirement 5: all or nothing).
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        await SavePlanAsync(owner, job, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01");

        await using var db = ContextFor(Boreas, await UserIdAsync("sahip"));
        var tracked = await db.Jobs.SingleAsync(j => j.Id == Id(job));
        var stored = await db.RevenueLines.Where(l => l.JobId == tracked.Id).ToListAsync();
        var change = tracked.SetRevenuePlan(AllocationTemplate.Manual, null, null,
            [new PlanLineInput(new Period(2027, 2), 285_000m)], [.. stored.Select(l => l.ToPlanLine())],
            new DateOnly(2026, 12, 20), ApiFixture.Start, Guid.Empty).Value;
        db.RevenueLines.RemoveRange(stored);
        db.RevenueLines.AddRange(RevenueLine.For(tracked, change.Lines));
        await using (var other = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await other.OpenAsync();
            await using var bump = new NpgsqlCommand("UPDATE jobs SET title = title WHERE id = @id", other);
            bump.Parameters.AddWithValue("id", tracked.Id);
            await bump.ExecuteNonQueryAsync();
        }

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());

        PlanLines(await GetJobAsync(owner, Id(job))).ShouldBe([("2027-01", "285000.00")]);
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(1);
    }

    [Fact]
    public async Task EveryWrite_AppendsEventWithActorLinesAndFlag()
    {
        var finance = await AsAsync("finans");
        var financeId = await UserIdAsync("finans");
        var job = await OpenDirectForAsync(await AsAsync("sahip"), amount: "300000.00");

        // First plan, past periods included (October, November): never a correction (G3).
        var first = await JsonAsync(await SavePlanAsync(finance, job, "EqualInstallments",
            [Line("2026-10", "100000"), Line("2026-11", "100000"), Line("2026-12", "100000")], 3, "2026-10"));
        // Only the current month and the future: not a correction.
        var future = await JsonAsync(await SavePlanAsync(finance, first, "Manual",
            [Line("2026-10", "100000"), Line("2026-11", "100000"), Line("2026-12", "50000"), Line("2027-01", "50000")]));
        // November changes: a past-period correction.
        await SavePlanAsync(finance, future, "Manual",
            [Line("2026-10", "100000"), Line("2026-11", "90000"), Line("2026-12", "60000"), Line("2027-01", "50000")]);

        await using var db = ContextFor(Boreas);
        var events = await db.EventLog.Where(e => e.EntityId == Id(job) && e.EventType != "job.opened")
            .OrderBy(e => e.Id).ToListAsync();
        events.Select(e => e.EventType).ShouldBe(
            ["job.revenue-plan-set", "job.revenue-plan-changed", "job.revenue-plan-changed", "job.past-period-correction"]);
        events.ShouldAllBe(e => e.ActorUserId == financeId);
        events.ShouldAllBe(e => e.OccurredAt == ApiFixture.Start); // "ne zaman" (VERIFY 0004, L-2): the clock never moved
        Flag(events[0].Data).ShouldBeFalse();
        Flag(events[1].Data).ShouldBeFalse();
        Flag(events[2].Data).ShouldBeTrue();
        using (var changed = JsonDocument.Parse(events[2].Data))
        {
            changed.RootElement.GetProperty("before").GetArrayLength().ShouldBe(4);
            changed.RootElement.GetProperty("after")[1].GetProperty("amount").GetDecimal().ShouldBe(90_000m);
        }

        using var correction = JsonDocument.Parse(events[3].Data);
        correction.RootElement.GetProperty("periods").EnumerateArray().Select(p => p.GetString()).ShouldBe(["2026-11"]);
    }

    [Fact]
    public async Task FinalJob_Rejected_PlanUnchanged()
    {
        var owner = await AsAsync("sahip");
        var job = await OpenDirectForAsync(owner, amount: "285000.00");
        var completed = await JsonAsync(await TransitionJobAsync(owner, job, "Complete"));
        var seededCompleted = await GetJobAsync(owner, BoreasJob(2));

        var withoutPlan = await SavePlanAsync(owner, completed, "OneTime", [Line("2027-01", "285000")], firstPeriod: "2027-01");
        var withPlan = await SavePlanAsync(owner, seededCompleted, "Manual", [Line("2027-01", seededCompleted.GetProperty("contractAmount").GetString()!)]);
        var preview = await PreviewPlanAsync(owner, Id(completed), new { template = "OneTime" });

        foreach (var response in new[] { withoutPlan, withPlan, preview })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            Code(await JsonAsync(response)).ShouldBe("job/closed");
        }

        (await LineCountAsync(Boreas, Id(job))).ShouldBe(0);
        PlanLines(await GetJobAsync(owner, BoreasJob(2))).ShouldBe(PlanLines(seededCompleted));
        completed.GetProperty("canEditPlan").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task OtherTenantJob_NotFound()
    {
        var owner = await AsAsync("sahip");
        var egeJob = await GetJobAsync(await AsAsync("sahip", 1), DemoJob(1, 1));

        var save = await SavePlanAsync(owner, egeJob, "OneTime", [Line("2027-01", "1")], firstPeriod: "2027-01");
        var preview = await PreviewPlanAsync(owner, Id(egeJob), new { template = "OneTime" });

        save.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        preview.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await save.Content.ReadAsStringAsync()).ShouldNotContain("Ege", Case.Insensitive);
    }

    private static Guid DemoJob(int organization, int position) => ScoreCard.Infrastructure.Seed.DemoSeeder.JobId(organization, position);

    private static bool Flag(string data)
    {
        using var document = JsonDocument.Parse(data);
        return document.RootElement.GetProperty("pastPeriodCorrection").GetBoolean();
    }
}
