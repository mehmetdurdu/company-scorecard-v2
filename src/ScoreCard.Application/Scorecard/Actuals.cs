using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Application.Scorecard;

/// <summary>The overdue collections of the organization (spec 0006, Requirement 8): total, lines, jobs.</summary>
public sealed record OverdueTotals(decimal Total, int Lines, int Jobs);

/// <summary>
/// What actually came in, read from the revenue plan lines (BR-6) — never entered by hand. Tenant-filtered like every
/// set. Spec 0006, Requirement 6: a period's actual is the sum of its TAHSİL_EDİLDİ lines, counted in the line's period
/// (not the collection date); a cancelled job's collected lines count too (G2).
/// </summary>
public static class Actuals
{
    /// <summary>The collected total of each of <paramref name="periods"/>; a period with none is 0.</summary>
    public static async Task<IReadOnlyDictionary<Period, decimal>> CollectedAsync(
        IAppDbContext db, IReadOnlyCollection<Period> periods, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(periods);
        var wanted = periods.Distinct().ToList();
        var sums = await db.RevenueLines.AsNoTracking()
            .Where(l => l.Status == RevenueLineStatus.Collected && wanted.Contains(l.Period))
            .GroupBy(l => l.Period)
            .Select(g => new { Period = g.Key, Total = g.Sum(l => l.Amount) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var byPeriod = sums.ToDictionary(s => s.Period, s => s.Total);
        return wanted.ToDictionary(p => p, p => byPeriod.GetValueOrDefault(p));
    }

    /// <summary>
    /// The GECİKTİ lines (BR-5: BEKLİYOR and their period is over on <paramref name="today"/>), a cancelled job's left
    /// out (G4): their total to the kuruş, their count and the number of jobs they belong to.
    /// </summary>
    public static async Task<OverdueTotals> OverdueAsync(IAppDbContext db, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var currentMonth = Period.From(today); // over = its last day is before today = before the current month
        var lines = await db.RevenueLines.AsNoTracking()
            .Where(l => l.Status == RevenueLineStatus.Pending && l.Period < currentMonth)
            .Join(db.Jobs.AsNoTracking().Where(j => j.Status != JobStatus.Cancelled), l => l.JobId, j => j.Id, (l, _) => new { l.JobId, l.Amount })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new OverdueTotals(lines.Sum(l => l.Amount), lines.Count, lines.Select(l => l.JobId).Distinct().Count());
    }
}
