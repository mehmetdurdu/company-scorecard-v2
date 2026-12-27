using System.Globalization;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Targets;

/// <summary>
/// The period a target is set for (spec 0006, Requirement 5): a month, <c>2026-11</c>, or a quarter's manual target,
/// <c>2026-Q4</c>. Calendar year and calendar quarters (S2).
/// </summary>
public readonly record struct TargetPeriod
{
    private TargetPeriod(int year, int? month, int? quarter)
    {
        Year = year;
        Month = month;
        Quarter = quarter;
    }

    public int Year { get; }

    /// <summary>1–12 for a month's target; null for a quarter's.</summary>
    public int? Month { get; }

    /// <summary>1–4 for a quarter's manual target; null for a month's.</summary>
    public int? Quarter { get; }

    public bool IsMonth => Month is not null;

    public static TargetPeriod OfMonth(int year, int month)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, 12);
        return new TargetPeriod(year, month, null);
    }

    public static TargetPeriod OfQuarter(int year, int quarter)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quarter, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quarter, 4);
        return new TargetPeriod(year, null, quarter);
    }

    /// <summary>
    /// Requirement 5: a month is over when it is before the month of <paramref name="today"/> (organization time zone);
    /// a quarter is over when it is before the quarter of today. The current and later periods are never over.
    /// </summary>
    public bool IsEnded(DateOnly today)
    {
        if (Month is { } month)
        {
            return new Period(Year, month) < Period.From(today);
        }

        var current = CalendarQuarter.From(today);
        return Year < current.Year || (Year == current.Year && Quarter!.Value < current.Quarter);
    }

    /// <summary>
    /// "Geçmiş dönem düzeltmesi" (Requirement 5; plan L-2, BR-12 precedent): a change to or the removal of an ended
    /// period's target. A first entry (no old target) is not a correction.
    /// </summary>
    public bool IsPastPeriodCorrection(decimal? oldTarget, DateOnly today) => oldTarget is not null && IsEnded(today);

    public override string ToString() => Month is { } month
        ? string.Create(CultureInfo.InvariantCulture, $"{Year:D4}-{month:D2}")
        : string.Create(CultureInfo.InvariantCulture, $"{Year:D4}-Q{Quarter}");
}
