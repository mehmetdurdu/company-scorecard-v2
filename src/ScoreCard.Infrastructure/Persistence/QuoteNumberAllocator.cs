using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Infrastructure.Persistence;

/// <summary>The per-organization, per-year quote sequence row. Written only by <see cref="QuoteNumberAllocator"/>.</summary>
public sealed class QuoteCounter : ITenantOwned
{
    public Guid TenantId { get; private set; }

    public int Year { get; private set; }

    public int LastSequence { get; private set; }
}

/// <summary>
/// Hands out TKF-YYYY-NNN numbers: one atomic upsert per number, so concurrent openings never share
/// one (Requirement 3; plan R5). A rolled-back opening may burn a number — gaps are allowed.
/// </summary>
public sealed class QuoteNumberAllocator(AppDbContext db) : IQuoteNumberAllocator
{
    public async Task<QuoteNumber> NextAsync(int year, CancellationToken cancellationToken)
    {
        var tenantId = db.CurrentTenantId;
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("A quote number needs a tenant context.");
        }

        // Non-composable SQL: materialize as is (no LIMIT wrapped around the upsert).
        var rows = await db.Database.SqlQuery<int>(
                $"""
                INSERT INTO quote_counters (tenant_id, year, last_sequence) VALUES ({tenantId}, {year}, 1)
                ON CONFLICT (tenant_id, year) DO UPDATE SET last_sequence = quote_counters.last_sequence + 1
                RETURNING last_sequence AS "Value"
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new QuoteNumber(year, rows.Single());
    }
}
