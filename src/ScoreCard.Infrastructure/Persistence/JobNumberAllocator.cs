using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;

namespace ScoreCard.Infrastructure.Persistence;

/// <summary>The per-organization job sequence row. Written only by <see cref="JobNumberAllocator"/>.</summary>
public sealed class JobCounter : ITenantOwned
{
    public Guid TenantId { get; private set; }

    public int LastSequence { get; private set; }
}

/// <summary>
/// Hands out İŞ-NNN numbers: one atomic upsert per number, so concurrent openings never share one
/// (spec 0003, Requirement 3). No year in the key: the sequence is never reset. A rolled-back opening
/// may burn a number — gaps are allowed.
/// </summary>
public sealed class JobNumberAllocator(AppDbContext db) : IJobNumberAllocator
{
    public async Task<JobNumber> NextAsync(CancellationToken cancellationToken)
    {
        var tenantId = db.CurrentTenantId;
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("A job number needs a tenant context.");
        }

        // Non-composable SQL: materialize as is (no LIMIT wrapped around the upsert).
        var rows = await db.Database.SqlQuery<int>(
                $"""
                INSERT INTO job_counters (tenant_id, last_sequence) VALUES ({tenantId}, 1)
                ON CONFLICT (tenant_id) DO UPDATE SET last_sequence = job_counters.last_sequence + 1
                RETURNING last_sequence AS "Value"
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new JobNumber(rows.Single());
    }
}
