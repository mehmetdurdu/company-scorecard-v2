using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// Helpers for the target suites: speak the targets API like the web app does. The seed (DemoSeeder, spec 0006 G6) on
/// 20.12.2026: Boreas 2026 = ₺80.000 a month, November corrected to ₺70.000, Q4 manual ₺240.000; Ege ₺60.000, November ₺55.000.
/// </summary>
public abstract class TargetTest(ApiFixture fixture) : JobTest(fixture)
{
    protected static async Task<JsonElement> GetTargetsAsync(Session session, int? year = null) =>
        await JsonAsync(await SendAsync(session, HttpMethod.Get, year is null ? "/api/targets" : $"/api/targets?year={year}"));

    /// <summary>"Hedefleri kaydet": months and quarters as typed (null = empty field), on the given version.</summary>
    protected static Task<HttpResponseMessage> SaveTargetsAsync(Session session, int year, uint version, string?[] months, string?[]? quarters = null) =>
        SendAsync(session, HttpMethod.Put, "/api/targets", new { year, version, months, quarters = quarters ?? new string?[4] });

    /// <summary>The screen's targets as typed values: 12 months, then 4 manual quarters (null = no target).</summary>
    protected static (string?[] Months, string?[] Quarters) Values(JsonElement targets) =>
        ([.. targets.GetProperty("months").EnumerateArray().Select(m => Text(m.GetProperty("target")))],
         [.. targets.GetProperty("quarters").EnumerateArray().Select(q => Text(q.GetProperty("manual")))]);

    /// <summary>Saves the screen's current values with one change applied, on its version.</summary>
    protected static async Task<HttpResponseMessage> SaveChangedAsync(
        Session session, JsonElement targets, Action<string?[], string?[]> change)
    {
        var (months, quarters) = Values(targets);
        change(months, quarters);
        return await SaveTargetsAsync(session, targets.GetProperty("year").GetInt32(), Version(targets), months, quarters);
    }

    protected static string? Text(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetString();

    protected static JsonElement Month(JsonElement targets, int month) => targets.GetProperty("months")[month - 1];

    protected static JsonElement Quarter(JsonElement targets, int quarter) => targets.GetProperty("quarters")[quarter - 1];

    /// <summary>A period's history entries, newest first, as "old→new [past] actor".</summary>
    protected static IReadOnlyList<string> History(JsonElement targets, string period) =>
        targets.GetProperty("history").EnumerateArray()
            .Where(h => h.GetProperty("period").GetString() == period)
            .Select(h => $"{Text(h.GetProperty("old")) ?? "-"}→{Text(h.GetProperty("new")) ?? "-"}"
                         + (h.GetProperty("pastPeriodCorrection").GetBoolean() ? " past" : string.Empty)
                         + $" {h.GetProperty("actor").GetString()}")
            .ToList();

    protected async Task<int> TargetEventCountAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return await db.EventLog.CountAsync(e => e.EntityType == "target");
    }

    protected static string?[] Twelve(string? value) => Enumerable.Repeat(value, 12).ToArray();

    protected static async Task<JsonElement> CardAsync(Session session, string key) =>
        (await JsonAsync(await SendAsync(session, HttpMethod.Get, "/api/scorecard"))).GetProperty("heroCards").EnumerateArray()
        .Single(c => c.GetProperty("key").GetString() == key);
}

/// <summary>Spec 0006, Requirements 1–6, 13, 14 (AC-1…AC-5, AC-11): the targets screen's API.</summary>
public class TargetEndpointsTests(ApiFixture fixture) : TargetTest(fixture)
{
    [Fact]
    public async Task SaveAndReload_MonthsQuartersYear()
    {
        var owner = await AsAsync("sahip");
        var empty = await GetTargetsAsync(owner, 2027);
        Version(empty).ShouldBe(0u);
        Values(empty).Months.ShouldAllBe(m => m == null);
        empty.GetProperty("yearTarget").ValueKind.ShouldBe(JsonValueKind.Null);
        Quarter(empty, 1).GetProperty("monthsTotal").ValueKind.ShouldBe(JsonValueKind.Null);

        var saved = await SaveTargetsAsync(owner, 2027, 0, Twelve("100000.50"));

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        var reloaded = await GetTargetsAsync(owner, 2027);
        Version(reloaded).ShouldNotBe(0u);
        Values(reloaded).Months.ShouldAllBe(m => m == "100000.50");
        Quarter(reloaded, 1).GetProperty("monthsTotal").GetString().ShouldBe("300001.50");
        Quarter(reloaded, 1).GetProperty("target").GetString().ShouldBe("300001.50");
        reloaded.GetProperty("yearTarget").GetString().ShouldBe("1200006.00");
        Month(reloaded, 3).GetProperty("period").GetString().ShouldBe("2027-03");

        // The seeded year: Q1–Q3 from the months, Q4 its manual target (BR-7).
        var seeded = await GetTargetsAsync(owner);
        seeded.GetProperty("year").GetInt32().ShouldBe(2026);
        Quarter(seeded, 1).GetProperty("target").GetString().ShouldBe("240000.00");
        Quarter(seeded, 4).GetProperty("target").GetString().ShouldBe("240000.00");
        seeded.GetProperty("yearTarget").GetString().ShouldBe("960000.00");
    }

    [Fact]
    public async Task YearWindow_PrevCurrentNext_OtherRejected()
    {
        var owner = await AsAsync("sahip");
        (await GetTargetsAsync(owner)).GetProperty("years").EnumerateArray().Select(y => y.GetInt32()).ShouldBe([2025, 2026, 2027]);
        foreach (var year in new[] { 2025, 2026, 2027 })
        {
            (await SendAsync(owner, HttpMethod.Get, $"/api/targets?year={year}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        foreach (var year in new[] { 2024, 2028 })
        {
            var read = await SendAsync(owner, HttpMethod.Get, $"/api/targets?year={year}");
            read.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            Code(await JsonAsync(read)).ShouldBe("target/year-out-of-window");
            (await SaveTargetsAsync(owner, year, 0, Twelve("1"))).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        }

        (await TargetEventCountAsync(Boreas)).ShouldBe(14); // the seed's only

        // R7: 31.12.2026 21:30 UTC is 2027 in Istanbul — the window moves with the organization's today.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero));
        owner = await AsAsync("sahip"); // a fresh token for the new time
        var next = await GetTargetsAsync(owner);
        next.GetProperty("year").GetInt32().ShouldBe(2027);
        (await SendAsync(owner, HttpMethod.Get, "/api/targets?year=2028")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(owner, HttpMethod.Get, "/api/targets?year=2025")).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UnchangedPeriod_NoEvent()
    {
        var owner = await AsAsync("sahip");
        var before = await GetTargetsAsync(owner);
        var events = await TargetEventCountAsync(Boreas);

        var same = await SaveChangedAsync(owner, before, (_, _) => { });
        same.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TargetEventCountAsync(Boreas)).ShouldBe(events);
        Version(await JsonAsync(same)).ShouldBe(Version(before)); // nothing written

        var one = await SaveChangedAsync(owner, before, (m, _) => m[11] = "90000");
        one.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TargetEventCountAsync(Boreas)).ShouldBe(events + 1); // December only
        Values(await JsonAsync(one)).Months[11].ShouldBe("90000.00");
    }

    [Fact]
    public async Task InvalidInput_FieldErrorsInOneResponse_NothingChanges()
    {
        var owner = await AsAsync("sahip");
        var months = Twelve("1000");
        months[0] = "-1";
        months[1] = "12.345";
        months[2] = "abc";
        months[3] = "1000000000000";

        var response = await SaveTargetsAsync(owner, 2027, 0, months, [null, null, null, "-0.01"]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await JsonAsync(response)).GetProperty("errors");
        errors.EnumerateObject().Select(e => e.Name).Order(StringComparer.Ordinal)
            .ShouldBe(["months[0]", "months[1]", "months[2]", "months[3]", "quarters[3]"]);
        errors.GetProperty("months[0]")[0].GetString().ShouldBe("Hedef ₺0'dan küçük olamaz.");
        errors.GetProperty("months[1]")[0].GetString().ShouldBe("Hedef en fazla iki ondalık hane içerebilir.");
        errors.GetProperty("months[2]")[0].GetString().ShouldBe("Hedef bir sayı olmalı.");
        errors.GetProperty("months[3]")[0].GetString().ShouldBe("Hedef en fazla ₺999.999.999.999,99 olabilir.");
        Version(await GetTargetsAsync(owner, 2027)).ShouldBe(0u);
        (await TargetEventCountAsync(Boreas)).ShouldBe(14);
    }

    [Fact]
    public async Task Empty_IsNotZero()
    {
        var owner = await AsAsync("sahip");
        var months = new string?[12];
        months[0] = "0";
        months[2] = "999999999999.99";
        months[3] = " ";
        months[4] = "0";

        (await SaveTargetsAsync(owner, 2027, 0, months)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var reloaded = Values(await GetTargetsAsync(owner, 2027)).Months;
        reloaded[0].ShouldBe("0.00");
        reloaded[1].ShouldBeNull();
        reloaded[2].ShouldBe("999999999999.99"); // to the kuruş
        reloaded[3].ShouldBeNull(); // blank = no target
        await using var db = ContextFor(Boreas);
        var row = await db.TargetYears.SingleAsync(t => t.Year == 2027);
        row.Month01.ShouldBe(0m);
        row.Month02.ShouldBeNull();
        row.Month03.ShouldBe(999_999_999_999.99m);
        Quarter(await GetTargetsAsync(owner, 2027), 1).GetProperty("monthsTotal").GetString().ShouldBe("999999999999.99");
        Quarter(await GetTargetsAsync(owner, 2027), 2).GetProperty("monthsTotal").GetString().ShouldBe("0.00"); // May's ₺0 is a target
        Quarter(await GetTargetsAsync(owner, 2027), 3).GetProperty("monthsTotal").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task ManualQuarter_DiffShown_ClearReverts()
    {
        var owner = await AsAsync("sahip");
        var seeded = await GetTargetsAsync(owner);
        var q4 = Quarter(seeded, 4);
        q4.GetProperty("manual").GetString().ShouldBe("240000.00");
        q4.GetProperty("monthsTotal").GetString().ShouldBe("230000.00");
        q4.GetProperty("difference").GetString().ShouldBe("10000.00");
        Quarter(seeded, 3).GetProperty("difference").ValueKind.ShouldBe(JsonValueKind.Null);

        var cleared = await JsonAsync(await SaveChangedAsync(owner, seeded, (_, q) => q[3] = null));

        Quarter(cleared, 4).GetProperty("manual").ValueKind.ShouldBe(JsonValueKind.Null);
        Quarter(cleared, 4).GetProperty("target").GetString().ShouldBe("230000.00");
        Quarter(cleared, 4).GetProperty("difference").ValueKind.ShouldBe(JsonValueKind.Null);
        cleared.GetProperty("yearTarget").GetString().ShouldBe("950000.00");
    }

    [Fact]
    public async Task History_AddChangeRemove_NewestFirst_PastPeriodFlagged()
    {
        var owner = await AsAsync("sahip");
        var year = await GetTargetsAsync(owner, 2027);
        year = await JsonAsync(await SaveChangedAsync(owner, year, (m, _) => m[0] = "100"));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1)); // plan A-1: each save at its own time
        year = await JsonAsync(await SaveChangedAsync(owner, year, (m, _) => m[0] = "200"));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        year = await JsonAsync(await SaveChangedAsync(owner, year, (m, _) => m[0] = null));

        History(year, "2027-01").ShouldBe(["200.00→- Selim Boreas", "100.00→200.00 Selim Boreas", "-→100.00 Selim Boreas"]);
        Month(year, 1).GetProperty("changed").GetBoolean().ShouldBeTrue();
        Month(year, 2).GetProperty("changed").GetBoolean().ShouldBeFalse();

        // 2026 on 20.12.2026: October has ended (correction), December is the current month (none).
        var current = await GetTargetsAsync(owner);
        Month(current, 11).GetProperty("changed").GetBoolean().ShouldBeTrue(); // the seed's correction
        Month(current, 12).GetProperty("changed").GetBoolean().ShouldBeFalse(); // first entry only (G1)
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        current = await JsonAsync(await SaveChangedAsync(owner, current, (m, _) => { m[9] = "75000"; m[11] = "90000"; }));
        History(current, "2026-10")[0].ShouldBe("80000.00→75000.00 past Selim Boreas");
        History(current, "2026-12")[0].ShouldBe("80000.00→90000.00 Selim Boreas");
        History(current, "2026-11").ShouldBe(["80000.00→70000.00 past Selim Boreas", "-→80000.00 Selim Boreas"]);

        // An ended period's first entry is not a correction (L-2); its change is — months and quarters alike.
        var previous = await GetTargetsAsync(owner, 2025);
        previous = await JsonAsync(await SaveChangedAsync(owner, previous, (m, q) => { m[2] = "5000"; q[2] = "1"; }));
        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        previous = await JsonAsync(await SaveChangedAsync(owner, previous, (m, q) => { m[2] = "6000"; q[2] = null; }));
        History(previous, "2025-03").ShouldBe(["5000.00→6000.00 past Selim Boreas", "-→5000.00 Selim Boreas"]);
        History(previous, "2025-Q3").ShouldBe(["1.00→- past Selim Boreas", "-→1.00 Selim Boreas"]);
        Quarter(previous, 3).GetProperty("changed").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task LastYearActual_FollowsCollectAndUndo()
    {
        var owner = await AsAsync("sahip");
        // Seeded: the AKTİF job's 2025-12 line is collected (₺71.666,66); the TAMAMLANDI job's 2026-08 line half (₺37.250,25).
        var current = await GetTargetsAsync(owner);
        Month(current, 12).GetProperty("lastYearActual").GetString().ShouldBe("71666.66");
        Month(current, 1).GetProperty("lastYearActual").GetString().ShouldBe("0.00");
        Month(await GetTargetsAsync(owner, 2027), 8).GetProperty("lastYearActual").GetString().ShouldBe("37250.25");

        var job = await GetJobAsync(owner, BoreasJob(1));
        var undone = await UndoAsync(owner, job, LineId(job, 0));
        undone.StatusCode.ShouldBe(HttpStatusCode.OK);
        Month(await GetTargetsAsync(owner), 12).GetProperty("lastYearActual").GetString().ShouldBe("0.00");

        var again = await JsonAsync(undone);
        (await CollectAsync(owner, again, LineId(again, 0), "1000.01")).StatusCode.ShouldBe(HttpStatusCode.OK);
        Month(await GetTargetsAsync(owner), 12).GetProperty("lastYearActual").GetString().ShouldBe("1000.01"); // the line's period, not the date
    }

    [Fact]
    public async Task OtherTenant_Isolated()
    {
        var boreas = await AsAsync("sahip");
        var ege = await AsAsync("sahip", 1);
        var egeBefore = await GetTargetsAsync(ege);
        var egeEvents = await TargetEventCountAsync(Ege);

        Values(await GetTargetsAsync(boreas)).Months.ShouldNotContain("60000.00"); // Ege's targets never show
        (await SaveTargetsAsync(boreas, 2027, 0, Twelve("1"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var withEgeVersion = await SaveTargetsAsync(boreas, 2026, Version(egeBefore), Twelve("2"));

        withEgeVersion.StatusCode.ShouldBe(HttpStatusCode.Conflict); // addressed its own row: 409, not 404 (I-2)
        var body = await withEgeVersion.Content.ReadAsStringAsync();
        body.ShouldNotContain("Ege", Case.Insensitive);
        body.ShouldNotContain(Ege.ToString(), Case.Insensitive);
        (await GetTargetsAsync(ege)).GetRawText().ShouldBe(egeBefore.GetRawText());
        (await GetTargetsAsync(ege, 2027)).GetProperty("version").GetUInt32().ShouldBe(0u);
        (await TargetEventCountAsync(Ege)).ShouldBe(egeEvents);
    }
}
