using System.Text.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-9 and AC-11 (list): the all-time header, the status filter, the order, and only the own organization.</summary>
public class JobListQueryTests(ApiFixture fixture) : JobTest(fixture)
{
    private static string[] Numbers(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("number").GetString()!)];

    private static void ShouldHaveSummary(JsonElement list, string activeTotal, int active, int completed, int cancelled)
    {
        var summary = list.GetProperty("summary");
        summary.GetProperty("activeTotal").GetString().ShouldBe(activeTotal);
        summary.GetProperty("active").GetInt32().ShouldBe(active);
        summary.GetProperty("completed").GetInt32().ShouldBe(completed);
        summary.GetProperty("cancelled").GetInt32().ShouldBe(cancelled);
    }

    [Fact]
    public async Task Summary_AllTime_SameForEveryFilter()
    {
        var owner = await AsAsync("sahip");

        foreach (var status in new string?[] { null, "Active", "All", "Completed", "Cancelled" })
        {
            ShouldHaveSummary(await ListAsync(owner, status), "455000.00", 2, 1, 1); // 215.000 + 240.000
        }

        (await ListAsync(owner)).GetProperty("today").GetString().ShouldBe(Today); // the forms' default start date

    }

    [Fact]
    public async Task Filter_AndOrder_ActiveFirstThenFinal_NewestOnTop()
    {
        var owner = await AsAsync("sahip");

        Numbers(await ListAsync(owner)).ShouldBe(["İŞ-004", "İŞ-001"]); // default: Aktif
        Numbers(await ListAsync(owner, "Active")).ShouldBe(["İŞ-004", "İŞ-001"]);
        Numbers(await ListAsync(owner, "All")).ShouldBe(["İŞ-004", "İŞ-001", "İŞ-003", "İŞ-002"]);
        Numbers(await ListAsync(owner, "Completed")).ShouldBe(["İŞ-002"]);
        Numbers(await ListAsync(owner, "Cancelled")).ShouldBe(["İŞ-003"]);
    }

    [Fact]
    public async Task Items_CarrySourceQuoteOrDirect()
    {
        var owner = await AsAsync("sahip");

        var items = (await ListAsync(owner, "All")).GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("number").GetString()!);

        items["İŞ-001"].GetProperty("sourceQuoteNumber").GetString().ShouldBe("TKF-2025-001");
        items["İŞ-001"].GetProperty("customerTitle").GetString().ShouldBe("Atlas Tekstil A.Ş.");
        items["İŞ-001"].GetProperty("contractAmount").GetString().ShouldBe("215000.00");
        items["İŞ-001"].GetProperty("address").GetString().ShouldBe("IS-001");
        items["İŞ-004"].GetProperty("sourceQuoteNumber").ValueKind.ShouldBe(JsonValueKind.Null); // "teklifsiz"
        items["İŞ-002"].GetProperty("contractAmount").GetString().ShouldBe("74500.50");
        items["İŞ-002"].GetProperty("status").GetString().ShouldBe("Completed");
    }

    [Fact]
    public async Task ActiveTotal_NoCentLost_FinalJobsNotCounted()
    {
        var owner = await AsAsync("sahip");
        await OpenDirectForAsync(owner, amount: "1.10");
        await OpenDirectForAsync(owner, amount: "2.20");
        var third = await OpenDirectForAsync(owner, amount: "1000.01");
        await TransitionJobAsync(owner, third, "Complete");

        ShouldHaveSummary(await ListAsync(owner), "455003.30", 4, 2, 1);
        Numbers(await ListAsync(owner))[0].ShouldBe("İŞ-006"); // the newest active one on top
    }

    [Fact]
    public async Task RevenuePlanFlag_MatchesSeed()
    {
        // Spec 0004, Requirement 15 replaces 0003's "no plan in this slice" (R-02, human decision 2026-12-26):
        // AKTİF from a quote and TAMAMLANDI have a plan; İPTAL and the AKTİF direct job have none.
        var owner = await AsAsync("sahip");
        var expected = new Dictionary<int, bool> { [1] = true, [2] = true, [3] = false, [4] = false };

        foreach (var (position, hasPlan) in expected)
        {
            (await GetJobAsync(owner, BoreasJob(position))).GetProperty("hasRevenuePlan").GetBoolean().ShouldBe(hasPlan, $"job {position}");
        }

        var listed = (await ListAsync(owner, "All")).GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("id").GetGuid(), i => i.GetProperty("hasRevenuePlan").GetBoolean());
        foreach (var (position, hasPlan) in expected)
        {
            listed[BoreasJob(position)].ShouldBe(hasPlan, $"list, job {position}");
        }
    }

    [Fact]
    public async Task OtherTenant_NotCounted()
    {
        var boreas = await AsAsync("sahip");
        var ege = await AsAsync("sahip", 1);
        await OpenDirectForAsync(boreas, amount: "999999.00");

        var list = await ListAsync(ege, "All");

        ShouldHaveSummary(list, "278500.00", 2, 1, 0); // 146.500 + 132.000
        Numbers(list).ShouldBe(["İŞ-003", "İŞ-001", "İŞ-002"]);
        list.GetRawText().ShouldNotContain("Boreas");
        list.GetRawText().ShouldNotContain("Vega");
    }
}
