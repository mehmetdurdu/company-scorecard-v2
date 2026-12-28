using Microsoft.EntityFrameworkCore;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Targets;

namespace ScoreCard.Application.Abstractions;

/// <summary>
/// The persistence seam (AD-2 exception). Every set is tenant-filtered by the implementation; a
/// handler never filters by tenant itself and never calls IgnoreQueryFilters (Known traps).
/// </summary>
public interface IAppDbContext
{
    DbSet<Organization> Organizations { get; }

    DbSet<Customer> Customers { get; }

    DbSet<Quote> Quotes { get; }

    DbSet<QuoteRevision> QuoteRevisions { get; }

    DbSet<Job> Jobs { get; }

    /// <summary>A job's revenue plan lines; replaced as a whole when the plan is saved (spec 0004).</summary>
    DbSet<RevenueLine> RevenueLines { get; }

    /// <summary>Append-only: add lines, never change or remove them (BR-8).</summary>
    DbSet<EventLogEntry> EventLog { get; }

    /// <summary>An organization's targets, one row per calendar year (spec 0006).</summary>
    DbSet<TargetYear> TargetYears { get; }

    /// <summary>The organization's one-time expenses; deleted for good, the event log keeps the old values (spec 0007).</summary>
    DbSet<Expense> Expenses { get; }

    /// <summary>The organization's expense categories, 50 at most (spec 0007).</summary>
    DbSet<ExpenseCategory> ExpenseCategories { get; }

    /// <summary>The organization's users who may be a quote's responsible user, and their display data.</summary>
    IQueryable<UserSummary> TenantUsers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
