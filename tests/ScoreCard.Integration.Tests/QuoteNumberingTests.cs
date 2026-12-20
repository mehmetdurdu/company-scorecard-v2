using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-3, allocator level: the per-organization, per-year sequence. The HTTP flow and the year boundary are in QuoteEndpointsTests.</summary>
public class QuoteNumberingTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private static readonly Guid Boreas = DemoSeeder.Organizations[0].Id;
    private static readonly Guid Ege = DemoSeeder.Organizations[1].Id;

    /// <summary>The counter as the demo seed left it (0 when the year has no quotes yet).</summary>
    private async Task<int> LastAsync(Guid tenant, int year = 2026)
    {
        await using var db = ContextFor(tenant);
        var last = await db.Database.SqlQuery<int>(
                $"SELECT last_sequence AS \"Value\" FROM quote_counters WHERE tenant_id = {tenant} AND year = {year}")
            .ToListAsync();
        return last.SingleOrDefault();
    }

    private async Task<int> NextAsync(Guid tenant, int year = 2026)
    {
        await using var db = ContextFor(tenant);
        return (await new QuoteNumberAllocator(db).NextAsync(year, CancellationToken.None)).Sequence;
    }

    [Fact]
    public async Task Next_SameOrganization_Increments()
    {
        var last = await LastAsync(Boreas);

        (await NextAsync(Boreas)).ShouldBe(last + 1);
        (await NextAsync(Boreas)).ShouldBe(last + 2);
        (await NextAsync(Boreas)).ShouldBe(last + 3);
    }

    [Fact]
    public async Task Next_TwoOrganizations_Independent()
    {
        var (boreas, ege) = (await LastAsync(Boreas), await LastAsync(Ege));

        (await NextAsync(Boreas)).ShouldBe(boreas + 1);
        (await NextAsync(Boreas)).ShouldBe(boreas + 2);
        (await NextAsync(Ege)).ShouldBe(ege + 1);
    }

    [Fact]
    public async Task Next_NewYear_StartsAgain()
    {
        var last = await LastAsync(Boreas);

        (await NextAsync(Boreas, 2026)).ShouldBe(last + 1);
        (await NextAsync(Boreas, 2027)).ShouldBe(1);
        (await NextAsync(Boreas, 2026)).ShouldBe(last + 2);
    }

    [Fact]
    public async Task Next_Concurrent_AllDistinct()
    {
        var last = await LastAsync(Boreas);

        var numbers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => NextAsync(Boreas))));

        numbers.Order().ShouldBe(Enumerable.Range(last + 1, 20));
    }

    [Fact]
    public async Task Next_After999_FourDigits()
    {
        await using (var db = ContextFor(Boreas))
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO quote_counters (tenant_id, year, last_sequence) VALUES ({Boreas}, 2026, 999)
                ON CONFLICT (tenant_id, year) DO UPDATE SET last_sequence = 999
                """);
        }

        await using var context = ContextFor(Boreas);
        var number = await new QuoteNumberAllocator(context).NextAsync(2026, CancellationToken.None);

        number.ToString().ShouldBe("TKF-2026-1000");
    }

    [Theory]
    [InlineData(20, 30, "TKF-2026-007")] // 23:30 in Istanbul: still 2026
    [InlineData(21, 30, "TKF-2027-001")] // 00:30 in Istanbul: the new year's first quote
    public async Task Open_YearFollowsOrganizationTimeZone(int utcHour, int utcMinute, string expected)
    {
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, utcHour, utcMinute, 0, TimeSpan.Zero));
        var session = await SignInAsync(BoreasOwner);
        var request = Authorized(HttpMethod.Post, "/api/quotes", session.AccessToken);
        request.Content = JsonContent.Create(new { newCustomerTitle = "Yılbaşı A.Ş.", title = "Sınır", amount = "10" });

        var response = await session.Client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetString().ShouldBe(expected);
    }

    [Fact]
    public async Task Next_WithoutTenant_Refused()
    {
        await using var db = ContextFor(Guid.Empty);

        await Should.ThrowAsync<InvalidOperationException>(() => new QuoteNumberAllocator(db).NextAsync(2026, CancellationToken.None));
    }
}
