using System.Globalization;

namespace ScoreCard.Domain.Periods;

/// <summary>
/// A calendar quarter, e.g. 2026 Q4. In v1 the fiscal year is the calendar year (spec 0006, S2): targets and the
/// scorecard use calendar quarters; a fiscal-year start setting is in the backlog.
/// </summary>
public readonly record struct CalendarQuarter(int Year, int Quarter)
{
    public static CalendarQuarter From(DateOnly date) => new(date.Year, ((date.Month - 1) / 3) + 1);

    /// <summary>The quarter of "today" in the organization's time zone (BR-5 style: local date, not UTC).</summary>
    public static CalendarQuarter Today(DateTimeOffset utcNow, TimeZoneInfo organizationTimeZone)
    {
        ArgumentNullException.ThrowIfNull(organizationTimeZone);
        var local = TimeZoneInfo.ConvertTime(utcNow, organizationTimeZone);
        return From(DateOnly.FromDateTime(local.DateTime));
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Year} Q{Quarter}");
}
