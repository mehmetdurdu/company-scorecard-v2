using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0005, Requirement 6 / AC-5: a plan with collected lines — they are locked, templates plan the rest.</summary>
public class CollectionPlanEditTests(ApiFixture fixture) : JobTest(fixture)
{
    /// <summary>₺285.000 in 3 × ₺95.000 from October; October collected in full.</summary>
    private async Task<(Session Owner, System.Text.Json.JsonElement Job)> OctoberCollectedAsync()
    {
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        return (owner, await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "95000")));
    }

    [Fact]
    public async Task Template_OnRemaining_StoredTotalIsTheContract()
    {
        // ₺285.000 − ₺95.000 → 2 × ₺63.333,33 + ₺63.333,34; the collected line is untouched and the template is kept.
        var (owner, job) = await OctoberCollectedAsync();

        var preview = await JsonAsync(await PreviewPlanAsync(owner, Id(job), new { template = "EqualInstallments", installments = 3, firstPeriod = "2027-01" }));

        preview.GetProperty("remaining").GetString().ShouldBe("190000.00");
        var made = preview.GetProperty("lines").EnumerateArray()
            .Select(l => (Period: l.GetProperty("period").GetString()!, Amount: l.GetProperty("amount").GetString()!)).ToList();
        made.ShouldBe([("2027-01", "63333.33"), ("2027-02", "63333.33"), ("2027-03", "63333.34")]);
        preview.GetProperty("total").GetString().ShouldBe("285000.00");

        object[] lines = [Line("2026-10", "95000.00", LineId(job, 0)), .. made.Select(l => Line(l.Period, l.Amount))];
        var response = await SavePlanAsync(owner, job, "EqualInstallments", lines, 3, "2027-01");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = await JsonAsync(response);
        PlanRows(saved).ShouldBe(
        [
            "2026-10 95000.00 Collected", "2027-01 63333.33 Pending", "2027-02 63333.33 Pending", "2027-03 63333.34 Pending",
        ]);
        LineId(saved, 0).ShouldBe(LineId(job, 0));
        PlanLine(saved, 0).GetProperty("collectedOn").GetString().ShouldBe(Today);
        var plan = saved.GetProperty("revenuePlan");
        plan.GetProperty("template").GetString().ShouldBe("EqualInstallments");
        plan.GetProperty("installments").GetInt32().ShouldBe(3);
        plan.GetProperty("firstPeriod").GetString().ShouldBe("2027-01");
        PlanTotals(saved).ShouldBe(("95000.00", "0.00", "190000.00", "285000.00"));
    }

    [Fact]
    public async Task Template_TooManyInstallmentsForTheRemaining_Rejected()
    {
        // The BR-9 bound applies to the remaining amount: ₺0,02 left cannot make 3 lines of at least ₺0,01.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner, "100.00", ("2026-12", "100"));
        job = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "99.98"));

        var preview = await PreviewPlanAsync(owner, Id(job), new { template = "EqualInstallments", installments = 3, firstPeriod = "2027-01" });

        preview.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(preview)).GetProperty("errors").GetProperty("installments")[0].GetString()
            .ShouldBe("Taksit sayısı bu tutar için çok büyük.");
    }

    public static TheoryData<string> LockedChanges => ["removed", "amount", "period", "duplicate", "foreign", "noId"];

    [Theory]
    [MemberData(nameof(LockedChanges))]
    public async Task LockedLine_ChangedRemovedOrRepeated_Rejected_PlanUnchanged(string change)
    {
        var (owner, job) = await OctoberCollectedAsync();
        var collected = LineId(job, 0);
        object[] lines = change switch
        {
            "removed" => [Line("2026-11", "190000"), Line("2026-12", "95000")],
            "amount" => [Line("2026-10", "90000", collected), Line("2026-11", "100000"), Line("2026-12", "95000")],
            "period" => [Line("2026-09", "95000", collected), Line("2026-11", "95000"), Line("2026-12", "95000")],
            "duplicate" => [Line("2026-10", "95000", collected), Line("2026-10", "95000", collected), Line("2026-12", "95000")],
            "foreign" => [Line("2026-10", "95000", collected), Line("2026-11", "95000", LineId(job, 1)), Line("2026-12", "95000")],
            _ => [Line("2026-10", "95000"), Line("2026-11", "95000"), Line("2026-12", "95000")],
        };

        var response = await SavePlanAsync(owner, job, "Manual", lines);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var problem = await JsonAsync(response);
        Code(problem).ShouldBe("job/collected-line-locked");
        problem.GetProperty("title").GetString().ShouldBe("Tahsil edilmiş satır değiştirilemez.");
        var after = await GetJobAsync(owner, Id(job));
        PlanRows(after).ShouldBe(PlanRows(job));
        Version(after).ShouldBe(Version(job));
    }

    [Fact]
    public async Task SamePeriod_CollectedFirst_PositionsRenewed()
    {
        // Whatever order the editor sends, the stored order is by period, a collected line first within it (G1).
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner);
        var split = await JsonAsync(await CollectAsync(owner, job, LineId(job, 1), "30000.50"));

        var saved = await JsonAsync(await SavePlanAsync(owner, split, "Manual",
        [
            Line("2026-12", "95000"), Line("2026-11", "64999.50"), Line("2026-10", "95000"),
            Line("2026-11", "30000.50", LineId(split, 1)),
        ]));

        PlanRows(saved).ShouldBe(
        [
            "2026-10 95000.00 Pending", "2026-11 30000.50 Collected", "2026-11 64999.50 Pending", "2026-12 95000.00 Pending",
        ]);
        LineId(saved, 1).ShouldBe(LineId(split, 1));
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(4);
    }

    [Fact]
    public async Task FullyCollected_NoEdit()
    {
        // "Planın tamamı tahsil edildi": nothing left to plan, so "Planı düzenle" is not offered; collections still are.
        var owner = await AsAsync("sahip");
        var job = await PlannedJobAsync(owner, "285000.00", ("2026-12", "285000"));
        job.GetProperty("canEditPlan").GetBoolean().ShouldBeTrue();

        var collected = await JsonAsync(await CollectAsync(owner, job, LineId(job, 0), "285000"));

        collected.GetProperty("canEditPlan").GetBoolean().ShouldBeFalse();
        collected.GetProperty("canCollect").GetBoolean().ShouldBeTrue();
        PlanTotals(collected).ShouldBe(("285000.00", "0.00", "0.00", "285000.00"));
    }
}
