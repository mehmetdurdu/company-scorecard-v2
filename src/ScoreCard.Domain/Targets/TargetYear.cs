using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Targets;

/// <summary>One period whose target a save changed: added (old null), changed, or removed (new null).</summary>
public sealed record TargetChange(TargetPeriod Period, decimal? Old, decimal? New);

/// <summary>
/// An organization's revenue targets for one calendar year (docs/domain.md, Hedef; spec 0006, Requirements 2–4): twelve
/// month targets and four manual quarter targets. Null is "no target"; ₺0 is a target (S4). One row per organization
/// and year; its version moves on every save, so a save based on an older one is refused (Requirement 11).
/// </summary>
public sealed class TargetYear : ITenantOwned
{
    // For materialization from storage only.
    private TargetYear()
    {
    }

    private TargetYear(Guid id, Guid tenantId, int year, DateTimeOffset now)
    {
        Id = id;
        TenantId = tenantId;
        Year = year;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public int Year { get; private set; }

    public decimal? Month01 { get; private set; }

    public decimal? Month02 { get; private set; }

    public decimal? Month03 { get; private set; }

    public decimal? Month04 { get; private set; }

    public decimal? Month05 { get; private set; }

    public decimal? Month06 { get; private set; }

    public decimal? Month07 { get; private set; }

    public decimal? Month08 { get; private set; }

    public decimal? Month09 { get; private set; }

    public decimal? Month10 { get; private set; }

    public decimal? Month11 { get; private set; }

    public decimal? Month12 { get; private set; }

    public decimal? Quarter1 { get; private set; }

    public decimal? Quarter2 { get; private set; }

    public decimal? Quarter3 { get; private set; }

    public decimal? Quarter4 { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    /// <summary>Row version (PostgreSQL xmin). A year with no row yet has version 0 (plan R4).</summary>
    public uint Version { get; private set; }

    /// <summary>The twelve month targets, January first.</summary>
    public IReadOnlyList<decimal?> Months =>
        [Month01, Month02, Month03, Month04, Month05, Month06, Month07, Month08, Month09, Month10, Month11, Month12];

    /// <summary>The four manual quarter targets, Q1 first.</summary>
    public IReadOnlyList<decimal?> Quarters => [Quarter1, Quarter2, Quarter3, Quarter4];

    public static TargetYear Create(Guid tenantId, int year, DateTimeOffset now) =>
        new(Guid.CreateVersion7(), tenantId, year, now);

    /// <summary>
    /// Sets every month and manual quarter target (Requirement 2) — already checked by <see cref="TargetRules.Check"/>.
    /// Returns the periods whose value changed, months first, then quarters; an unchanged period is not in the list,
    /// so it gets no event. Nothing changed → an empty list, and the row is left as it was.
    /// </summary>
    public IReadOnlyList<TargetChange> Apply(
        IReadOnlyList<decimal?> months, IReadOnlyList<decimal?> quarters, DateTimeOffset now, Guid actorUserId)
    {
        ArgumentNullException.ThrowIfNull(months);
        ArgumentNullException.ThrowIfNull(quarters);
        if (months.Count != TargetRules.MonthCount || quarters.Count != TargetRules.QuarterCount)
        {
            throw new ArgumentException("A target year has 12 months and 4 quarters.");
        }

        var changes = new List<TargetChange>();
        var oldMonths = Months;
        for (var i = 0; i < TargetRules.MonthCount; i++)
        {
            if (oldMonths[i] != months[i])
            {
                changes.Add(new TargetChange(TargetPeriod.OfMonth(Year, i + 1), oldMonths[i], months[i]));
            }
        }

        var oldQuarters = Quarters;
        for (var q = 0; q < TargetRules.QuarterCount; q++)
        {
            if (oldQuarters[q] != quarters[q])
            {
                changes.Add(new TargetChange(TargetPeriod.OfQuarter(Year, q + 1), oldQuarters[q], quarters[q]));
            }
        }

        if (changes.Count == 0)
        {
            return changes;
        }

        (Month01, Month02, Month03, Month04, Month05, Month06) = (months[0], months[1], months[2], months[3], months[4], months[5]);
        (Month07, Month08, Month09, Month10, Month11, Month12) = (months[6], months[7], months[8], months[9], months[10], months[11]);
        (Quarter1, Quarter2, Quarter3, Quarter4) = (quarters[0], quarters[1], quarters[2], quarters[3]);
        UpdatedAt = now;
        UpdatedBy = actorUserId;
        return changes;
    }
}
