using System.Net;
using System.Text.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// AC-8 / AC-10 on the demo seed (DemoSeeder, today 2026-12-20, 2026 Q4). Boreas open quotes:
/// 3 REVİZYONDA 1.840.000 (Owner) · 4 GÖNDERİLDİ 248.000 · 5 GÖNDERİLDİ 129.750,50 (expired) · 6 TASLAK 86.400 (Sales);
/// final in Q4: 1 KAZANILDI 380.000 (Owner) · 2 KAYBEDİLDİ 612.500 (Sales).
/// </summary>
public class PipelineQueryTests(ApiFixture fixture) : QuoteTest(fixture)
{
    private static async Task<JsonElement> PipelineAsync(Session session, string query = "")
    {
        var response = await SendAsync(session, HttpMethod.Get, "/api/quotes" + query);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await JsonAsync(response);
    }

    [Fact]
    public async Task Default_OpenQuotes_HeaderFigures()
    {
        var pipeline = await PipelineAsync(await AsAsync("sahip"));

        pipeline.GetProperty("quarter").GetString().ShouldBe("2026 Q4");
        pipeline.GetProperty("openTotal").GetString().ShouldBe("2304150.50");
        pipeline.GetProperty("openCount").GetInt32().ShouldBe(4);
        pipeline.GetProperty("inRevisionCount").GetInt32().ShouldBe(1);
        pipeline.GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetProperty("status").GetString() != "Won");
        pipeline.GetProperty("items").GetArrayLength().ShouldBe(4);

        // Won/lost and win rate follow the quarter, not the status filter: the default view shows them (M-1).
        pipeline.GetProperty("wonCount").GetInt32().ShouldBe(1);
        pipeline.GetProperty("lostCount").GetInt32().ShouldBe(1);
        pipeline.GetProperty("winRateByCount").GetInt32().ShouldBe(50);
        pipeline.GetProperty("winRateByAmount").GetInt32().ShouldBe(38);
    }

    [Fact]
    public async Task All_OpenFirst_ThenFinal_LatestChangeFirst()
    {
        var pipeline = await PipelineAsync(await AsAsync("sahip"), "?status=All");

        // Last changes: 6 (2 days ago), 4 (sent 11), 3 (revised 24), 5 (sent 39) · finals 2 (closed 9), 1 (closed 20).
        var ids = pipeline.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        ids.ShouldBe([BoreasQuote(6), BoreasQuote(4), BoreasQuote(3), BoreasQuote(5), BoreasQuote(2), BoreasQuote(1)]);
        pipeline.GetProperty("wonCount").GetInt32().ShouldBe(1);
        pipeline.GetProperty("lostCount").GetInt32().ShouldBe(1);
        pipeline.GetProperty("winRateByCount").GetInt32().ShouldBe(50);
        pipeline.GetProperty("winRateByAmount").GetInt32().ShouldBe(38); // 380.000 / 992.500 = 38,3 %
    }

    [Fact]
    public async Task OwnerFilter_NarrowsListAndFigures()
    {
        var owner = await AsAsync("sahip");
        var salesId = await UserIdAsync("satis");
        var ownerId = await UserIdAsync("sahip");

        var sales = await PipelineAsync(owner, $"?status=All&owner={salesId}");
        var own = await PipelineAsync(owner, $"?status=All&owner={ownerId}");

        sales.GetProperty("openTotal").GetString().ShouldBe("464150.50");
        sales.GetProperty("openCount").GetInt32().ShouldBe(3);
        sales.GetProperty("inRevisionCount").GetInt32().ShouldBe(0);
        sales.GetProperty("winRateByCount").GetInt32().ShouldBe(0);
        sales.GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetProperty("ownerName").GetString() == "Aslı Demir");
        own.GetProperty("openTotal").GetString().ShouldBe("1840000.00");
        own.GetProperty("winRateByCount").GetInt32().ShouldBe(100);
        own.GetProperty("winRateByAmount").GetInt32().ShouldBe(100);
    }

    [Fact]
    public async Task StatusFilter_NarrowsListAndOpenFigures_NotWinRate()
    {
        var owner = await AsAsync("sahip");

        var sent = await PipelineAsync(owner, "?status=Sent");
        var won = await PipelineAsync(owner, "?status=Won");

        sent.GetProperty("items").GetArrayLength().ShouldBe(2);
        sent.GetProperty("openTotal").GetString().ShouldBe("377750.50");
        sent.GetProperty("openCount").GetInt32().ShouldBe(2);
        won.GetProperty("items").GetArrayLength().ShouldBe(1);
        won.GetProperty("openCount").GetInt32().ShouldBe(0);
        won.GetProperty("wonCount").GetInt32().ShouldBe(1);
        sent.GetProperty("wonCount").GetInt32().ShouldBe(1);
        sent.GetProperty("lostCount").GetInt32().ShouldBe(1);
        sent.GetProperty("winRateByCount").GetInt32().ShouldBe(50);
    }

    [Theory]
    [InlineData("?year=0&quarter=1", "year")]
    [InlineData("?year=9999&quarter=4", "year")]
    [InlineData("?year=2026&quarter=5", "quarter")]
    [InlineData("?year=2026", "quarter")]
    [InlineData("?quarter=2", "year")]
    public async Task PeriodOutOfRange_FieldError_Not500(string query, string field)
    {
        var response = await SendAsync(await AsAsync("sahip"), HttpMethod.Get, "/api/quotes" + query);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task PeriodFilter_OpenAlwaysListed_FinalByClosingQuarter_NoDecisionsShowDash()
    {
        var previous = await PipelineAsync(await AsAsync("sahip"), "?status=All&year=2026&quarter=3");

        previous.GetProperty("quarter").GetString().ShouldBe("2026 Q3");
        previous.GetProperty("items").GetArrayLength().ShouldBe(4); // open ones only
        previous.GetProperty("wonCount").GetInt32().ShouldBe(0);
        previous.GetProperty("winRateByCount").ValueKind.ShouldBe(JsonValueKind.Null); // shown as "—"
        previous.GetProperty("winRateByAmount").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Abandoned_NotInWinRateDenominator()
    {
        var owner = await AsAsync("sahip");
        var quote = await OpenForAsync(owner, amount: "5000000");
        (await TransitionAsync(owner, quote, "Abandon")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var all = await PipelineAsync(owner, "?status=All");
        var abandoned = await PipelineAsync(owner, "?status=Abandoned");

        all.GetProperty("winRateByCount").GetInt32().ShouldBe(50);
        all.GetProperty("winRateByAmount").GetInt32().ShouldBe(38);
        all.GetProperty("items").GetArrayLength().ShouldBe(7);
        abandoned.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(Id(quote));
    }

    [Fact]
    public async Task Expired_FromTheDayAfterValidity_NotOnTheLastValidDay()
    {
        var owner = await AsAsync("sahip");
        var open = await OpenAsync(owner, new { newCustomerTitle = "Sınır Günü A.Ş.", title = "x", amount = "10", validUntil = "2026-12-20" });
        var id = Id(await JsonAsync(open));
        bool ExpiredIn(JsonElement pipeline) =>
            pipeline.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == id).GetProperty("expired").GetBoolean();

        var lastValidDay = await PipelineAsync(owner);
        Fixture.Clock.Advance(TimeSpan.FromDays(1));
        var dayAfter = await PipelineAsync(await AsAsync("sahip"));

        ExpiredIn(lastValidDay).ShouldBeFalse();
        ExpiredIn(dayAfter).ShouldBeTrue();
    }

    [Fact]
    public async Task Age_DaysInOrganizationTimeZone_DashForFinal_ExpiredFlag()
    {
        // 21:30 UTC is already 2026-12-21 in Europe/Istanbul: every open quote is a day older.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 20, 21, 30, 0, TimeSpan.Zero));
        var pipeline = await PipelineAsync(await AsAsync("sahip"), "?status=All");
        var items = pipeline.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid());

        items[BoreasQuote(3)].GetProperty("ageDays").GetInt32().ShouldBe(26);
        items[BoreasQuote(6)].GetProperty("ageDays").GetInt32().ShouldBe(3);
        items[BoreasQuote(1)].GetProperty("ageDays").ValueKind.ShouldBe(JsonValueKind.Null);
        items[BoreasQuote(5)].GetProperty("expired").GetBoolean().ShouldBeTrue();
        items[BoreasQuote(4)].GetProperty("expired").GetBoolean().ShouldBeFalse();
        items[BoreasQuote(3)].GetProperty("currentRevision").GetString().ShouldBe("R2");
    }

    [Fact]
    public async Task OtherTenant_NotCounted()
    {
        var boreas = await PipelineAsync(await AsAsync("sahip"), "?status=All");
        var ege = await PipelineAsync(await AsAsync("sahip", 1), "?status=All");

        boreas.GetProperty("items").GetArrayLength().ShouldBe(6);
        ege.GetProperty("items").GetArrayLength().ShouldBe(4); // 1 GÖNDERİLDİ, 1 TASLAK, 1 KAZANILDI, 1 KAYBEDİLDİ
        ege.GetProperty("openTotal").GetString().ShouldBe("231000.00");
        ege.GetProperty("items").EnumerateArray().ShouldAllBe(i => !i.GetProperty("customerTitle").GetString()!.Contains("Vega"));
        boreas.GetProperty("items").EnumerateArray().ShouldAllBe(i => !i.GetProperty("customerTitle").GetString()!.Contains("Körfez"));
    }
}
