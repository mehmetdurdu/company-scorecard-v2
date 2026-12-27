using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;

namespace ScoreCard.Domain.Targets;

/// <summary>
/// One target field as the client sent it (spec 0006, Requirement 3): empty (no target — not ₺0), an amount, or text
/// that is not a number (<see cref="NotANumber"/>).
/// </summary>
public readonly record struct TargetInput(decimal? Amount, bool NotANumber = false)
{
    public static TargetInput Empty => default;

    public static TargetInput Of(decimal? amount) => new(amount);
}

/// <summary>
/// The target rules, in one place (spec 0006, Requirements 3, 14; S4). Pure: no clock, no storage. A target runs from
/// ₺0 to ₺999.999.999.999,99, both ends included, two decimals at most; empty is "no target" and differs from ₺0. The
/// year is the previous, the current or the next calendar year. Every field error comes in one answer, keyed
/// <c>months[i]</c> / <c>quarters[q]</c> (0-based).
/// </summary>
public static class TargetRules
{
    public const decimal Min = 0m;
    public const decimal Max = 999_999_999_999.99m;
    public const int MonthCount = 12;
    public const int QuarterCount = 4;

    /// <summary>Requirement 3: the previous, the current or the next calendar year of the organization's today.</summary>
    public static bool IsInWindow(int year, DateOnly today) => year >= today.Year - 1 && year <= today.Year + 1;

    /// <summary>The years a target may be set for, oldest first (Requirement 1).</summary>
    public static IReadOnlyList<int> Window(DateOnly today) => [today.Year - 1, today.Year, today.Year + 1];

    public static Error YearOutOfWindow() =>
        Error.BusinessRule("target/year-out-of-window", "Hedef yalnız önceki, bu ve sonraki yıl için girilir.");

    /// <summary>Every field rule at once (Requirement 14): null when the input is valid.</summary>
    public static Error? Check(IReadOnlyList<TargetInput>? months, IReadOnlyList<TargetInput>? quarters)
    {
        var errors = new List<Error>();
        if (months is not { Count: MonthCount })
        {
            errors.Add(Error.Validation("months", "Yılın 12 ayı gönderilmeli."));
        }
        else
        {
            AddFieldErrors(errors, "months", months);
        }

        if (quarters is not { Count: QuarterCount })
        {
            errors.Add(Error.Validation("quarters", "Yılın 4 çeyreği gönderilmeli."));
        }
        else
        {
            AddFieldErrors(errors, "quarters", quarters);
        }

        return Job.Merge(errors);
    }

    /// <summary>One field's message; null when it is valid (empty included).</summary>
    public static string? CheckOne(TargetInput input)
    {
        if (input.NotANumber)
        {
            return "Hedef bir sayı olmalı.";
        }

        if (input.Amount is not { } amount)
        {
            return null; // empty: no target
        }

        if (decimal.Round(amount, 2, MidpointRounding.AwayFromZero) != amount)
        {
            return "Hedef en fazla iki ondalık hane içerebilir.";
        }

        if (amount < Min)
        {
            return "Hedef ₺0'dan küçük olamaz.";
        }

        return amount > Max ? "Hedef en fazla ₺999.999.999.999,99 olabilir." : null;
    }

    private static void AddFieldErrors(List<Error> errors, string field, IReadOnlyList<TargetInput> inputs)
    {
        for (var i = 0; i < inputs.Count; i++)
        {
            if (CheckOne(inputs[i]) is { } message)
            {
                errors.Add(Error.Validation($"{field}[{i}]", message));
            }
        }
    }
}
