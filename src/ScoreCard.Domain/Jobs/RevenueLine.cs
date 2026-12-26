using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Jobs;

/// <summary>
/// One month's planned amount of a job (docs/domain.md, Gelir Planı Satırı). Not an invoice. A job's lines always
/// sum to its contract amount (BR-9); they are replaced as a whole when the plan is saved (spec 0004, Requirement 5).
/// </summary>
public sealed class RevenueLine : ITenantOwned
{
    // For materialization from storage only.
    private RevenueLine()
    {
    }

    private RevenueLine(Guid id, Guid tenantId, Guid jobId, Period period, decimal amount, int position)
    {
        Id = id;
        TenantId = tenantId;
        JobId = jobId;
        Period = period;
        Amount = amount;
        Status = RevenueLineStatus.Pending;
        Position = position;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid JobId { get; private set; }

    public Period Period { get; private set; }

    public decimal Amount { get; private set; }

    public RevenueLineStatus Status { get; private set; }

    /// <summary>The line's place in the plan: period order, then the order it was entered (Requirement 4).</summary>
    public int Position { get; private set; }

    /// <summary>BR-5: pending and its period's last day is before today (organization time zone).</summary>
    public bool IsOverdue(DateOnly today) => Status == RevenueLineStatus.Pending && Period.IsOverOn(today);

    public PlanLine ToPlanLine() => new(Period, Amount);

    /// <summary>The stored lines of a plan the job accepted (<see cref="Job.SetRevenuePlan"/>).</summary>
    public static IReadOnlyList<RevenueLine> For(Job job, IReadOnlyList<PlanLine> lines)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(lines);
        return lines.Select((l, i) => new RevenueLine(Guid.CreateVersion7(), job.TenantId, job.Id, l.Period, l.Amount, i)).ToList();
    }
}
