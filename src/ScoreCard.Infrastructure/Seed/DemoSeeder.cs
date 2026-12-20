using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Users;
using ScoreCard.Infrastructure.Identity;
using ScoreCard.Infrastructure.Persistence;

namespace ScoreCard.Infrastructure.Seed;

/// <summary>
/// Development demo data: two organizations, one user per role in each (spec 0001, Requirement 10).
/// Idempotent; refused in Production; the password comes from configuration (Seed:DemoPassword).
/// </summary>
public sealed class DemoSeeder(
    AppDbContext db,
    UserManager<AppUser> users,
    IHostEnvironment environment,
    IConfiguration configuration)
{
    public static readonly (Guid Id, string Name, string Domain)[] Organizations =
    [
        (Guid.Parse("01940000-0000-7000-8000-000000000001"), "Boreas Mühendislik A.Ş.", "boreas.example"),
        (Guid.Parse("01940000-0000-7000-8000-000000000002"), "Ege Liman İşletmeleri A.Ş.", "egeliman.example"),
    ];

    private static readonly (Role Role, string Local, string Name)[] People =
    [
        (Role.Owner, "sahip", "Selim Boreas"),
        (Role.Sales, "satis", "Aslı Demir"),
        (Role.Finance, "finans", "Murat Kaya"),
        (Role.Viewer, "izleyici", "Deniz Yılmaz"),
    ];

    public async Task SeedAsync(CancellationToken ct)
    {
        if (environment.IsProduction())
        {
            throw new InvalidOperationException("The demo seed never runs in Production.");
        }

        var password = configuration["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Seed:DemoPassword is not set (user-secrets or .env; see .env.example).");
        }

        foreach (var (tenantId, name, domain) in Organizations)
        {
            // Organizations are tenant-filtered and the seeder has no tenant context, so existence is checked
            // with parameterized SQL whose only parameter is the tenant id itself (AD-5; no IgnoreQueryFilters).
            var exists = await db.Database.SqlQuery<int>($"SELECT 1 AS \"Value\" FROM organizations WHERE id = {tenantId}")
                .AnyAsync(ct).ConfigureAwait(false);
            if (!exists)
            {
                db.Organizations.Add(Organization.Create(tenantId, name));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            foreach (var (role, local, person) in People)
            {
                var email = $"{local}@{domain}";
                if (await users.FindByEmailAsync(email).ConfigureAwait(false) is not null)
                {
                    continue;
                }

                var user = new AppUser
                {
                    Id = Guid.CreateVersion7(),
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    TenantId = tenantId,
                    Role = role,
                    DisplayName = person,
                };
                var result = await users.CreateAsync(user, password).ConfigureAwait(false);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}
