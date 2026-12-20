using ScoreCard.Infrastructure;
using ScoreCard.Infrastructure.Seed;

namespace ScoreCard.Api.Seed;

/// <summary><c>dotnet run --project src/ScoreCard.Api -- seed</c>: migrate, then demo data. Never in Production.</summary>
public static class SeedCommand
{
    public static async Task<int> RunAsync(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.Environment.IsProduction())
        {
            await Console.Error.WriteLineAsync("seed: refused in Production.");
            return 1;
        }

        await app.Services.MigrateDatabaseAsync();
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
        Console.WriteLine("seed: demo organizations and users are in place.");
        return 0;
    }
}
