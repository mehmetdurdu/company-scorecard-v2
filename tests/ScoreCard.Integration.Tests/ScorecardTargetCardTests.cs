using System.Net;
using System.Text.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Spec 0006, Requirement 7 (AC-6, AC-11): the "Q4 hedefi → gerçekleşen" card. Today 20.12.2026; Boreas' seeded Q4 target is
/// its manual ₺240.000 (months' total ₺230.000), Ege's the months' total ₺175.000; no Q4 line is collected by the seed.
/// </summary>
public class ScorecardTargetCardTests(ApiFixture fixture) : TargetTest(fixture)
{
    private const string Key = "target-vs-actual";

    private static string? Field(JsonElement card, string name) => Text(card.GetProperty(name));

    private static long? Percent(JsonElement card) =>
        card.GetProperty("percent").ValueKind == JsonValueKind.Null ? null : card.GetProperty("percent").GetInt64();

    /// <summary>A job with the given (period, amount) lines; every line collected in full today.</summary>
    private static Task<JsonElement> CollectedJobAsync(Session owner, params (string Period, string Amount)[] lines) =>
        CollectedJobForAsync(owner, "vega", lines);

    /// <summary>As <see cref="CollectedJobAsync"/>, for a customer found by <paramref name="customer"/> (Ege: "körfez").</summary>
    protected static async Task<JsonElement> CollectedJobForAsync(Session owner, string customer, params (string Period, string Amount)[] lines)
    {
        var total = lines.Sum(l => decimal.Parse(l.Amount, System.Globalization.CultureInfo.InvariantCulture));
        var opened = await OpenDirectForAsync(owner, customer, total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        var planned = await SavePlanAsync(owner, opened, "Manual", [.. lines.Select(l => Line(l.Period, l.Amount))]);
        planned.StatusCode.ShouldBe(HttpStatusCode.OK);
        var job = await JsonAsync(planned);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray()
                .First(l => l.GetProperty("status").GetString() == "Pending");
            var response = await CollectAsync(owner, job, line.GetProperty("id").GetGuid(), line.GetProperty("amount").GetString()!);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            job = await JsonAsync(response);
        }

        return job;
    }

    [Fact]
    public async Task ManualTarget_NoActualYet_ZeroPercent_WithNote()
    {
        var card = await CardAsync(await AsAsync("sahip"), Key);
        Field(card, "value").ShouldBe("0.00");
        Field(card, "target").ShouldBe("240000.00");
        Percent(card).ShouldBe(0);
        Field(card, "monthsTotal").ShouldBe("230000.00"); // "elle hedef · aylar toplamı ₺230.000"
    }

    [Fact]
    public async Task MonthsTotalTarget_NoNote()
    {
        var card = await CardAsync(await AsAsync("sahip", 1), Key);
        Field(card, "target").ShouldBe("175000.00");
        card.GetProperty("monthsTotal").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Actual_CountsTheQuartersPeriodsOnly_RoundsDown()
    {
        // Q4 lines count (₺172.250); September and January 2027 lines collected today do not: a line counts in its period.
        var owner = await AsAsync("sahip");
        var targets = await GetTargetsAsync(owner);
        await SaveChangedAsync(owner, targets, (_, q) => q[3] = "250000");
        await CollectedJobAsync(owner, ("2026-09", "50000"), ("2026-10", "100000"), ("2026-12", "72250"), ("2027-01", "40000"));

        var card = await CardAsync(owner, Key);

        Field(card, "value").ShouldBe("172250.00");
        Field(card, "target").ShouldBe("250000.00");
        Percent(card).ShouldBe(68); // %68,9 → %68 (G3)
    }

    [Fact]
    public async Task OverTarget_PercentAbove100()
    {
        var owner = await AsAsync("sahip");
        await CollectedJobAsync(owner, ("2026-10", "95000"), ("2026-11", "95000"), ("2026-12", "95000"));

        var card = await CardAsync(owner, Key);

        Field(card, "value").ShouldBe("285000.00");
        Percent(card).ShouldBe(118);
    }

    [Fact]
    public async Task CancelledJobsCollection_StillCounts()
    {
        // G2: the cash came in — a collected line of a job cancelled later counts.
        var owner = await AsAsync("sahip");
        var job = await CollectedJobAsync(owner, ("2026-11", "24000"), ("2027-02", "1000"));
        (await TransitionJobAsync(owner, job, "Cancel")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var card = await CardAsync(owner, Key);

        Field(card, "value").ShouldBe("24000.00");
        Percent(card).ShouldBe(10);
    }

    [Fact]
    public async Task ZeroTarget_NoPercent()
    {
        var owner = await AsAsync("sahip");
        await SaveChangedAsync(owner, await GetTargetsAsync(owner), (_, q) => q[3] = "0");
        await CollectedJobAsync(owner, ("2026-12", "5000"));

        var card = await CardAsync(owner, Key);

        Field(card, "target").ShouldBe("0.00");
        Field(card, "value").ShouldBe("5000.00");
        card.GetProperty("percent").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task NoTarget_ActualStillShown()
    {
        var owner = await AsAsync("sahip");
        await SaveChangedAsync(owner, await GetTargetsAsync(owner), (m, q) => { m[9] = m[10] = m[11] = null; q[3] = null; });
        await CollectedJobAsync(owner, ("2026-10", "1234.56"));

        var card = await CardAsync(owner, Key);

        card.GetProperty("target").ValueKind.ShouldBe(JsonValueKind.Null); // "Hedef girilmemiş"
        card.GetProperty("percent").ValueKind.ShouldBe(JsonValueKind.Null);
        Field(card, "value").ShouldBe("1234.56");
    }

    [Fact]
    public async Task QuarterFollowsOrganizationTimeZone()
    {
        // R7: 31.12.2026 21:30 UTC is 01.01.2027 in Istanbul — Q1 2027 has no target yet; 20:59 UTC is still Q4 2026.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 20, 59, 0, TimeSpan.Zero));
        Field(await CardAsync(await AsAsync("sahip"), Key), "target").ShouldBe("240000.00");

        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero));
        var session = await AsAsync("sahip");
        (await CardAsync(session, Key)).GetProperty("target").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task OwnOrganizationOnly()
    {
        var boreas = await AsAsync("sahip");
        var ege = await AsAsync("sahip", 1);
        var before = (await CardAsync(boreas, Key)).GetRawText();

        await CollectedJobForAsync(ege, "körfez", ("2026-12", "60000"));
        await SaveChangedAsync(ege, await GetTargetsAsync(ege), (_, q) => q[3] = "1");

        (await CardAsync(boreas, Key)).GetRawText().ShouldBe(before);
        var egeCard = await CardAsync(ege, Key);
        Field(egeCard, "value").ShouldBe("60000.00");
        Field(egeCard, "target").ShouldBe("1.00");
    }
}
