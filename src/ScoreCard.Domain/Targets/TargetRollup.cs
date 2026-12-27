namespace ScoreCard.Domain.Targets;

/// <summary>
/// One quarter of a target year (spec 0006, Requirement 4; BR-7). <see cref="MonthsTotal"/>: the sum of its months that
/// have a target, null when none has. <see cref="Target"/>: the manual target if entered, else the months' total.
/// <see cref="Difference"/>: manual − months' total, only when both exist and differ (plan A-3) — the warning shows then.
/// </summary>
public sealed record QuarterRollup(int Quarter, decimal? Manual, decimal? MonthsTotal, decimal? Target, decimal? Difference);

/// <summary>The year's quarters and its target: the sum of the quarter targets, null when no quarter has one (BR-7).</summary>
public sealed record YearRollup(IReadOnlyList<QuarterRollup> Quarters, decimal? Target);

/// <summary>The roll-up rules of BR-7, in one place. Pure.</summary>
public static class TargetRollup
{
    public static YearRollup Of(IReadOnlyList<decimal?> months, IReadOnlyList<decimal?> manualQuarters)
    {
        ArgumentNullException.ThrowIfNull(months);
        ArgumentNullException.ThrowIfNull(manualQuarters);
        if (months.Count != TargetRules.MonthCount || manualQuarters.Count != TargetRules.QuarterCount)
        {
            throw new ArgumentException("A target year has 12 months and 4 quarters.");
        }

        var quarters = Enumerable.Range(1, TargetRules.QuarterCount)
            .Select(q => Quarter(q, months.Skip((q - 1) * 3).Take(3).ToList(), manualQuarters[q - 1]))
            .ToList();
        var withTarget = quarters.Where(q => q.Target is not null).ToList();
        return new YearRollup(quarters, withTarget.Count == 0 ? null : withTarget.Sum(q => q.Target!.Value));
    }

    public static QuarterRollup Quarter(int quarter, IReadOnlyList<decimal?> quarterMonths, decimal? manual)
    {
        ArgumentNullException.ThrowIfNull(quarterMonths);
        var set = quarterMonths.Where(m => m is not null).Select(m => m!.Value).ToList();
        decimal? monthsTotal = set.Count == 0 ? null : set.Sum();
        decimal? difference = manual is { } m && monthsTotal is { } t && m != t ? m - t : null;
        return new QuarterRollup(quarter, manual, monthsTotal, manual ?? monthsTotal, difference);
    }
}
