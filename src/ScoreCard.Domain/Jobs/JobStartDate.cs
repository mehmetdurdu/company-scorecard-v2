using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Jobs;

/// <summary>
/// A job's start date is required and lies between 01.01.2000 and today + 365 days, both included;
/// today is the organization's (spec 0003, Requirement 4, G1). The one place this rule lives.
/// </summary>
public static class JobStartDate
{
    public const string Field = "startDate";

    public static readonly DateOnly Earliest = new(2000, 1, 1);

    public const int MaxDaysAhead = 365;

    public static DateOnly Latest(DateOnly today) => today.AddDays(MaxDaysAhead);

    public static Result<DateOnly> Check(DateOnly? startDate, DateOnly today)
    {
        if (startDate is not { } date)
        {
            return Error.Validation(Field, "Başlangıç tarihi zorunlu.");
        }

        if (date < Earliest || date > Latest(today))
        {
            return Error.Validation(Field, "Başlangıç tarihi 01.01.2000 ile bir yıl sonrası arasında olmalı.");
        }

        return date;
    }
}
