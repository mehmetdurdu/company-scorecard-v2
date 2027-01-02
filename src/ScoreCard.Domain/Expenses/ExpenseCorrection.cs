using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Expenses;

/// <summary>
/// The past-period correction of an expense write (spec 0007, Requirement 6; BR-12; G2). An ended month is one before
/// the organization's current month. A first entry is never a correction, not even into an ended month; a change is
/// one when the old or the new date's month has ended — each such month is named; a delete is one when the old month
/// has ended.
/// </summary>
public static class ExpenseCorrection
{
    /// <summary>The ended months the write touches, oldest first; empty = not a correction.</summary>
    public static IReadOnlyList<Period> CorrectedPeriods(ExpenseSnapshot? old, ExpenseSnapshot? @new, DateOnly today)
    {
        if (old is null)
        {
            return []; // a first entry
        }

        var current = Period.From(today);
        IEnumerable<DateOnly> dates = @new is null ? [old.Date] : [old.Date, @new.Date];
        return [.. dates.Select(Period.From).Where(p => p < current).Distinct().Order()];
    }
}
