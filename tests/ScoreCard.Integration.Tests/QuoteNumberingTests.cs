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

    private async Task<int> NextAsync(Guid tenant, int year = 2026)
    {
        await using var db = ContextFor(tenant);
        return (await new QuoteNumberAllocator(db).NextAsync(year, CancellationToken.None)).Sequence;
    }

    [Fact]
    public async Task Next_SameOrganization_Increments()
    {
        (await NextAsync(Boreas)).ShouldBe(1);
        (await NextAsync(Boreas)).ShouldBe(2);
        (await NextAsync(Boreas)).ShouldBe(3);
    }

    [Fact]
    public async Task Next_TwoOrganizations_Independent()
    {
        (await NextAsync(Boreas)).ShouldBe(1);
        (await NextAsync(Boreas)).ShouldBe(2);
        (await NextAsync(Ege)).ShouldBe(1);
    }

    [Fact]
    public async Task Next_NewYear_StartsAgain()
    {
        (await NextAsync(Boreas, 2026)).ShouldBe(1);
        (await NextAsync(Boreas, 2027)).ShouldBe(1);
        (await NextAsync(Boreas, 2026)).ShouldBe(2);
    }

    [Fact]
    public async Task Next_Concurrent_AllDistinct()
    {
        var numbers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => NextAsync(Boreas))));

        numbers.Order().ShouldBe(Enumerable.Range(1, 20));
    }

    [Fact]
    public async Task Next_After999_FourDigits()
    {
        await using (var db = ContextFor(Boreas))
        {
            await db.Database.ExecuteSqlAsync($"INSERT INTO quote_counters (tenant_id, year, last_sequence) VALUES ({Boreas}, 2026, 999)");
        }

        await using var context = ContextFor(Boreas);
        var number = await new QuoteNumberAllocator(context).NextAsync(2026, CancellationToken.None);

        number.ToString().ShouldBe("TKF-2026-1000");
    }

    [Fact]
    public async Task Next_WithoutTenant_Refused()
    {
        await using var db = ContextFor(Guid.Empty);

        await Should.ThrowAsync<InvalidOperationException>(() => new QuoteNumberAllocator(db).NextAsync(2026, CancellationToken.None));
    }
}
