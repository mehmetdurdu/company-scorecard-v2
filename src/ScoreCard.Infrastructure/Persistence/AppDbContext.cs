using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Targets;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public const string TenantFilterName = "tenant";

    /// <summary>
    /// Read per query from this instance — never captured at model build time (Known traps).
    /// Guid.Empty (no tenant) matches no row.
    /// </summary>
    public Guid CurrentTenantId => currentUser.TenantId;

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<QuoteRevision> QuoteRevisions => Set<QuoteRevision>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<RevenueLine> RevenueLines => Set<RevenueLine>();

    public DbSet<EventLogEntry> EventLog => Set<EventLogEntry>();

    public DbSet<TargetYear> TargetYears => Set<TargetYear>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    /// <summary>Users of the current tenant only — AppUser is not ITenantOwned, so the tenant is named here.</summary>
    public IQueryable<UserSummary> TenantUsers => Users
        .Where(u => u.TenantId == CurrentTenantId)
        .Select(u => new UserSummary { Id = u.Id, DisplayName = u.DisplayName, Role = u.Role });

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        // snake_case everywhere (docs/conventions.md, Naming), Identity tables included
        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entityType in builder.Model.GetEntityTypes()
                     .Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType)))
        {
            builder.Entity(entityType.ClrType).HasQueryFilter(TenantFilterName, BuildTenantFilter(entityType.ClrType));
        }
    }

    private LambdaExpression BuildTenantFilter(Type entityClrType)
    {
        // e => e.TenantId == this.CurrentTenantId
        var entity = Expression.Parameter(entityClrType, "e");
        var tenantId = Expression.Property(entity, nameof(ITenantOwned.TenantId));
        var current = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
        return Expression.Lambda(Expression.Equal(tenantId, current), entity);
    }
}
