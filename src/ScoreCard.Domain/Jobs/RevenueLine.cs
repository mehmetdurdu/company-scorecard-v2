using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Jobs;

/// <summary>
/// One month's planned amount of a job (docs/domain.md, Gelir Planı Satırı). Not an invoice. A job's lines always
/// sum to its contract amount (BR-9). A plan save replaces its pending lines (spec 0004, Requirement 5); a collected line
/// is never changed by it (spec 0005, Requirement 6). A collection marks a line TAHSİL_EDİLDİ or splits it (BR-10).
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

    /// <summary>The collection date (spec 0005, Requirement 1); set only while the line is collected.</summary>
    public DateOnly? CollectedOn { get; private set; }

    /// <summary>The collection's optional note (≤ 500 characters, G2); set only while the line is collected.</summary>
    public string? CollectionNote { get; private set; }

    public bool IsCollected => Status == RevenueLineStatus.Collected;

    /// <summary>BR-5: pending and its period's last day is before today (organization time zone).</summary>
    public bool IsOverdue(DateOnly today) => Status == RevenueLineStatus.Pending && Period.IsOverOn(today);

    public PlanLine ToPlanLine() => new(Period, Amount);

    public CollectedLine ToCollectedLine() => new(Id, Period, Amount);

    /// <summary>
    /// Collects this line (spec 0005, Requirements 1–3; BR-10). <paramref name="amount"/> equal to the line's amount
    /// marks it TAHSİL_EDİLDİ; less splits it: this line keeps the collected amount, the returned line holds the rest,
    /// BEKLİYOR, in the same period at <paramref name="remainderPosition"/> (right below it — G1). A line that is not
    /// BEKLİYOR is never collected again (plan check round 2, M-3). The caller checks the job and the input rules.
    /// </summary>
    public Result<RevenueLine?> Collect(decimal amount, DateOnly collectedOn, string? note, int remainderPosition)
    {
        if (Status != RevenueLineStatus.Pending)
        {
            return AlreadyCollected();
        }

        RevenueLine? remainder = null;
        if (amount < Amount)
        {
            remainder = new RevenueLine(Guid.CreateVersion7(), TenantId, JobId, Period, Amount - amount, remainderPosition);
            Amount = amount;
        }

        Status = RevenueLineStatus.Collected;
        CollectedOn = collectedOn;
        CollectionNote = CollectionRules.Note(note);
        return Result<RevenueLine?>.Success(remainder);
    }

    /// <summary>
    /// Undoes this line's collection (spec 0005, Requirement 4): BEKLİYOR again, date and note gone, amount and period
    /// kept. A line split by a partial collection is not merged back with its remainder.
    /// </summary>
    public Error? UndoCollection()
    {
        if (Status != RevenueLineStatus.Collected)
        {
            return Error.BusinessRule("job/line-not-collected", "Bu satır tahsil edilmiş değil.");
        }

        Status = RevenueLineStatus.Pending;
        CollectedOn = null;
        CollectionNote = null;
        return null;
    }

    /// <summary>The line's new place after a plan save or a split (plan R4).</summary>
    public void MoveTo(int position) => Position = position;

    public static Error AlreadyCollected() =>
        Error.BusinessRule("job/line-already-collected", "Satır zaten tahsil edilmiş.");

    /// <summary>A new pending line of an accepted plan, at <paramref name="position"/>.</summary>
    public static RevenueLine Pending(Job job, PlanLine line, int position)
    {
        ArgumentNullException.ThrowIfNull(job);
        return new RevenueLine(Guid.CreateVersion7(), job.TenantId, job.Id, line.Period, line.Amount, position);
    }

    /// <summary>The stored lines of a plan the job accepted (<see cref="Job.SetRevenuePlan"/>).</summary>
    public static IReadOnlyList<RevenueLine> For(Job job, IReadOnlyList<PlanLine> lines)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(lines);
        return lines.Select((l, i) => new RevenueLine(Guid.CreateVersion7(), job.TenantId, job.Id, l.Period, l.Amount, i)).ToList();
    }
}
