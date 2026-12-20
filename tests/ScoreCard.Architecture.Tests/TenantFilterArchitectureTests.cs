using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;
using ScoreCard.Infrastructure.Persistence;

namespace ScoreCard.Architecture.Tests;

/// <summary>AD-4: every ITenantOwned type is mapped and carries the tenant query filter.</summary>
public class TenantFilterArchitectureTests
{
    private sealed class NoCaller : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public Guid UserId => Guid.Empty;

        public Guid TenantId => Guid.Empty;

        public Role Role => Role.Viewer;

        public string DisplayName => string.Empty;
    }

    [Fact]
    public void TenantOwned_HaveQueryFilter()
    {
        // Model building needs no database connection.
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=model-only").UseSnakeCaseNamingConvention().Options;
        using var db = new AppDbContext(options, new NoCaller());

        var tenantOwnedTypes = typeof(Domain.AssemblyMarker).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ITenantOwned).IsAssignableFrom(t))
            .ToList();
        tenantOwnedTypes.ShouldNotBeEmpty();

        foreach (var type in tenantOwnedTypes)
        {
            var entity = db.Model.FindEntityType(type);
            entity.ShouldNotBeNull($"{type.Name} is ITenantOwned but not mapped");
            entity.GetDeclaredQueryFilters().Select(f => f.Key).ShouldContain(AppDbContext.TenantFilterName, $"{type.Name} has no tenant filter");
        }
    }
}
