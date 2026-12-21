using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ScoreCard.Infrastructure.Identity;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class DemoSeederTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private async Task<(int Users, int Organizations)> CountsAsync()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var organizations = await db.Database.SqlQuery<int>($"SELECT COUNT(*)::int AS \"Value\" FROM organizations").SingleAsync();
        return (await db.Users.CountAsync(), organizations);
    }

    /// <summary>Per organization: customers, quotes, revisions, distinct statuses.</summary>
    private async Task<(int Customers, int Quotes, int Revisions, int Statuses)> QuoteCountsAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return (await db.Customers.CountAsync(), await db.Quotes.CountAsync(), await db.QuoteRevisions.CountAsync(),
            await db.Quotes.Select(q => q.Status).Distinct().CountAsync());
    }

    [Fact]
    public async Task Seed_Twice_SameCounts()
    {
        var boreas = DemoSeeder.Organizations[0].Id;
        var ege = DemoSeeder.Organizations[1].Id;
        var before = await CountsAsync();
        var quotesBefore = (await QuoteCountsAsync(boreas), await QuoteCountsAsync(ege));

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
        }

        before.ShouldBe((8, 2));
        (await CountsAsync()).ShouldBe(before);

        // Spec 0002, Requirement 15: customers and quotes in every state, never duplicated.
        quotesBefore.Item1.ShouldBe((5, 6, 9, 5)); // TASLAK, GÖNDERİLDİ, REVİZYONDA, KAZANILDI, KAYBEDİLDİ
        quotesBefore.Item2.ShouldBe((2, 4, 5, 4)); // TASLAK, GÖNDERİLDİ, KAZANILDI, KAYBEDİLDİ (Req. 15)
        (await QuoteCountsAsync(boreas), await QuoteCountsAsync(ege)).ShouldBe(quotesBefore);

        // The counter continues after the seeded numbers: the next quote never collides.
        await using var db = ContextFor(boreas);
        (await new QuoteNumberAllocator(db).NextAsync(2026, CancellationToken.None)).Sequence.ShouldBe(7);
    }

    [Fact]
    public async Task Seed_InProduction_Refused()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        var seeder = new DemoSeeder(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
            new ProductionEnvironment(),
            scope.ServiceProvider.GetRequiredService<IConfiguration>(),
            TimeProvider.System);

        await Should.ThrowAsync<InvalidOperationException>(() => seeder.SeedAsync(CancellationToken.None));
    }

    private sealed class ProductionEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "ScoreCard.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
