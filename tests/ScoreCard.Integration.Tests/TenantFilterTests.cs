using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Users;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class TenantFilterTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private sealed class Caller(Guid tenant) : ICurrentUser
    {
        public bool IsAuthenticated => tenant != Guid.Empty;

        public Guid UserId => Guid.Empty;

        public Guid TenantId => tenant;

        public Role Role => Role.Owner;

        public string DisplayName => string.Empty;
    }

    private AppDbContext ContextFor(Guid tenant) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).UseSnakeCaseNamingConvention().Options, new Caller(tenant));

    [Fact]
    public async Task Query_WithoutTenant_ReturnsNothing()
    {
        await using var db = ContextFor(Guid.Empty);

        (await db.Organizations.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Query_WithTenant_ReturnsOnlyThatTenant()
    {
        var boreas = DemoSeeder.Organizations[0].Id;
        await using var db = ContextFor(boreas);

        var ids = await db.Organizations.Select(o => o.Id).ToListAsync();

        ids.ShouldBe([boreas]);
    }

    [Fact]
    public async Task Filter_ReadsTenantPerContext_NotCapturedAtModelBuild()
    {
        // Known trap: the model is cached across contexts; the tenant must not be.
        await using var a = ContextFor(DemoSeeder.Organizations[0].Id);
        await using var b = ContextFor(DemoSeeder.Organizations[1].Id);

        (await a.Organizations.SingleAsync()).Name.ShouldStartWith("Boreas");
        (await b.Organizations.SingleAsync()).Name.ShouldStartWith("Ege");
    }
}
