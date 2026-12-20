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

    [Fact]
    public async Task Seed_Twice_SameCounts()
    {
        var before = await CountsAsync();

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
        }

        before.ShouldBe((8, 2));
        (await CountsAsync()).ShouldBe(before);
    }

    [Fact]
    public async Task Seed_InProduction_Refused()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        var seeder = new DemoSeeder(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
            new ProductionEnvironment(),
            scope.ServiceProvider.GetRequiredService<IConfiguration>());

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
