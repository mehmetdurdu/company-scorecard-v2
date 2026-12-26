using System.Globalization;

namespace ScoreCard.Domain.Periods;

/// <summary>
/// A calendar month, <c>YYYY-MM</c> (docs/domain.md, Dönem; docs/conventions.md, Data rules). Ordered; month
/// arithmetic never leaves the calendar.
/// </summary>
public readonly record struct Period : IComparable<Period>
{
    /// <summary>The earliest period a revenue line may fall in (spec 0004, Requirement 4).</summary>
    public static readonly Period Earliest = new(2000, 1);

    public Period(int year, int month)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, 12);
        Year = year;
        Month = month;
    }

    public int Year { get; }

    public int Month { get; }

    public DateOnly FirstDay => new(Year, Month, 1);

    public DateOnly LastDay => new(Year, Month, DateTime.DaysInMonth(Year, Month));

    public static Period From(DateOnly date) => new(date.Year, date.Month);

    public static Period FromFirstDay(DateOnly firstDay) => From(firstDay);

    public Period AddMonths(int months)
    {
        var index = (Year * 12) + (Month - 1) + months;
        return new Period(index / 12, (index % 12) + 1);
    }

    /// <summary>
    /// BR-5: a pending line is overdue when its period's last day is before today (organization time zone).
    /// The current month is never overdue.
    /// </summary>
    public bool IsOverOn(DateOnly today) => LastDay < today;

    /// <summary>"2026-10"; null when the text is not a period.</summary>
    public static Period? TryParse(string? text)
    {
        if (text is not { Length: 7 } || text[4] != '-')
        {
            return null;
        }

        if (!int.TryParse(text.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(text.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            || year < 1 || month is < 1 or > 12)
        {
            return null;
        }

        return new Period(year, month);
    }

    public int CompareTo(Period other) => Year != other.Year ? Year.CompareTo(other.Year) : Month.CompareTo(other.Month);

    public static bool operator <(Period left, Period right) => left.CompareTo(right) < 0;

    public static bool operator >(Period left, Period right) => left.CompareTo(right) > 0;

    public static bool operator <=(Period left, Period right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Period left, Period right) => left.CompareTo(right) >= 0;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Year:D4}-{Month:D2}");
}
