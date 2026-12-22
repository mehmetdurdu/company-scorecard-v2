using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScoreCard.Application.Abstractions;
using ScoreCard.Infrastructure.Identity;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;

namespace ScoreCard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddSingleton<AppendOnlyInterceptor>();
        services.AddDbContext<AppDbContext>((sp, o) => o.UseNpgsql(connectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<AppendOnlyInterceptor>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IQuoteNumberAllocator, QuoteNumberAllocator>();
        services.AddScoped<IJobNumberAllocator, JobNumberAllocator>();

        services.AddSingleton<ILookupNormalizer, InvariantLookupNormalizer>();
        services.AddIdentityCore<AppUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 10;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireDigit = false;
                o.Lockout.AllowedForNewUsers = false; // LoginService owns the windowed lockout (plan R4)
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddOptions<AuthOptions>().Bind(configuration.GetSection(AuthOptions.Section));
        services.AddScoped<TokenService>();
        services.AddScoped<LoginService>();
        services.AddScoped<DemoSeeder>();
        return services;
    }

    /// <summary>Applies pending migrations. Kept here so no outer layer touches relational EF APIs (AD-5).</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync().ConfigureAwait(false);
    }
}
