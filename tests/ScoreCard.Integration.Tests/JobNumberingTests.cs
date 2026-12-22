using Microsoft.EntityFrameworkCore;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-5, allocator level: the per-organization job sequence, never reset by the year; and BR-3 in the schema.</summary>
public class JobNumberingTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private static readonly Guid Boreas = DemoSeeder.Organizations[0].Id;
    private static readonly Guid Ege = DemoSeeder.Organizations[1].Id;

    /// <summary>The counter as the demo seed left it (0 when the organization has no job yet).</summary>
    private async Task<int> LastAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        var last = await db.Database.SqlQuery<int>(
                $"SELECT last_sequence AS \"Value\" FROM job_counters WHERE tenant_id = {tenant}")
            .ToListAsync();
        return last.SingleOrDefault();
    }

    private async Task<int> NextAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return (await new JobNumberAllocator(db).NextAsync(CancellationToken.None)).Sequence;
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
    public async Task Next_NewYear_NotReset()
    {
        var last = await LastAsync(Boreas);
        (await NextAsync(Boreas)).ShouldBe(last + 1);

        Fixture.Clock.Set(new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero));

        (await NextAsync(Boreas)).ShouldBe(last + 2);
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
                INSERT INTO job_counters (tenant_id, last_sequence) VALUES ({Boreas}, 999)
                ON CONFLICT (tenant_id) DO UPDATE SET last_sequence = 999
                """);
        }

        await using var context = ContextFor(Boreas);
        var number = await new JobNumberAllocator(context).NextAsync(CancellationToken.None);

        number.ToString().ShouldBe("İŞ-1000");
        number.ToAddress().ShouldBe("IS-1000");
    }

    [Fact]
    public async Task Next_WithoutTenant_Refused()
    {
        await using var db = ContextFor(Guid.Empty);

        await Should.ThrowAsync<InvalidOperationException>(() => new JobNumberAllocator(db).NextAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Schema_SecondJobForSameQuote_Rejected()
    {
        var quoteId = DemoSeeder.QuoteId(0, 1); // Boreas' won quote
        await using var db = ContextFor(Boreas, await OwnerIdAsync());
        var quote = await db.Quotes.Include(q => q.Revisions).SingleAsync(q => q.Id == quoteId);
        var today = new DateOnly(2026, 12, 20);
        var now = Fixture.Clock.GetUtcNow();
        var owner = await OwnerIdAsync();
        db.Jobs.Add(Job.FromQuote(Guid.CreateVersion7(), new JobNumber(900), quote, null, today, today, now, owner).Value);
        db.Jobs.Add(Job.FromQuote(Guid.CreateVersion7(), new JobNumber(901), quote, null, today, today, now, owner).Value);

        var failure = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync());

        failure.InnerException!.Message.ShouldContain("ux_jobs_tenant_id_source_quote_id");
    }

    [Fact]
    public async Task Schema_DirectJobs_NoQuote_ManyAllowed()
    {
        var owner = await OwnerIdAsync();
        await using var db = ContextFor(Boreas, owner);
        var customer = await db.Customers.Select(c => c.Id).FirstAsync();
        var today = new DateOnly(2026, 12, 20);
        var amount = Money.Create(10m).Value;
        foreach (var sequence in new[] { 900, 901 })
        {
            db.Jobs.Add(Job.Direct(Guid.CreateVersion7(), Boreas, new JobNumber(sequence), "Doğrudan", customer, amount, today,
                today, Fixture.Clock.GetUtcNow(), owner).Value);
        }

        await db.SaveChangesAsync();

        (await db.Jobs.CountAsync(j => j.SourceQuoteId == null && j.Sequence >= 900)).ShouldBe(2);
    }

    private async Task<Guid> OwnerIdAsync()
    {
        await using var db = ContextFor(Boreas);
        return await db.TenantUsers.Where(u => u.Role == Domain.Users.Role.Owner).Select(u => u.Id).SingleAsync();
    }
}
