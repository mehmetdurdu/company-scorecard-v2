using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;

namespace ScoreCard.Domain.Expenses;

/// <summary>
/// One expense as the client sent it (spec 0007, Requirements 3, 4): every field nullable, judged by
/// <see cref="ExpenseRules"/>. <see cref="Amount"/> is null when it was missing or not a number.
/// </summary>
public sealed record ExpenseInput(DateOnly? Date, Guid? CategoryId, string? Description, decimal? Amount);

/// <summary>
/// The expense rules, in one place (spec 0007, Requirement 4; S5). Pure: no clock, no storage. The amount runs from
/// ₺0,01 to ₺999.999.999.999,99, both ends included, two decimals at most; the date from 01.01.2000 to the
/// organization's today; the category is required and one of the organization's; the description is trimmed, 1–200
/// characters. Every field error comes in one answer, keyed <c>date</c>, <c>categoryId</c>, <c>description</c>,
/// <c>amount</c>. Money is a plain <c>decimal</c>, not <see cref="Money"/>: its bounds are ₺1 and whole liras (plan).
/// </summary>
public static class ExpenseRules
{
    public const decimal MinAmount = 0.01m;
    public const decimal MaxAmount = 999_999_999_999.99m;
    public const int DescriptionMaxLength = 200;

    public static readonly DateOnly EarliestDate = new(2000, 1, 1);

    /// <summary>
    /// Every field rule at once (Requirement 4): null when the input is valid. <paramref name="categoryFound"/> says
    /// whether <see cref="ExpenseInput.CategoryId"/> is one of the organization's categories (the handler looks it up).
    /// </summary>
    public static Error? Check(ExpenseInput input, bool categoryFound, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<Error>();
        if (CheckDate(input.Date, today) is { } date)
        {
            errors.Add(Error.Validation("date", date));
        }

        if (input.CategoryId is null || input.CategoryId == Guid.Empty)
        {
            errors.Add(Error.Validation("categoryId", "Kategori seçin."));
        }
        else if (!categoryFound)
        {
            errors.Add(CategoryNotFound());
        }

        if (CheckDescription(input.Description) is { } description)
        {
            errors.Add(Error.Validation("description", description));
        }

        if (CheckAmount(input.Amount) is { } amount)
        {
            errors.Add(Error.Validation("amount", amount));
        }

        return Job.Merge(errors);
    }

    /// <summary>Requirements 12, 14: the category is not (or no longer) one of the organization's.</summary>
    public static Error CategoryNotFound() => Error.Validation("categoryId", "Kategori bulunamadı.");

    /// <summary>The description as stored: trimmed.</summary>
    public static string Description(string? description) => description?.Trim() ?? string.Empty;

    /// <summary>The valid input as the values to store. Call only after <see cref="Check"/> returned null.</summary>
    public static ExpenseSnapshot Values(ExpenseInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return new ExpenseSnapshot(input.Date!.Value, input.CategoryId!.Value, Description(input.Description), input.Amount!.Value);
    }

    private static string? CheckDate(DateOnly? date, DateOnly today)
    {
        if (date is not { } value)
        {
            return "Tarih zorunlu.";
        }

        if (value > today)
        {
            return "Tarih bugünden sonra olamaz.";
        }

        return value < EarliestDate ? "Tarih 01.01.2000'den önce olamaz." : null;
    }

    private static string? CheckDescription(string? description)
    {
        var trimmed = Description(description);
        if (trimmed.Length == 0)
        {
            return "Açıklama zorunlu.";
        }

        return trimmed.Length > DescriptionMaxLength ? "Açıklama en çok 200 karakter olabilir." : null;
    }

    private static string? CheckAmount(decimal? amount)
    {
        if (amount is not { } value)
        {
            return "Tutar bir sayı olmalı.";
        }

        if (decimal.Round(value, 2, MidpointRounding.AwayFromZero) != value)
        {
            return "Tutar en fazla iki ondalık hane içerebilir.";
        }

        if (value < MinAmount)
        {
            return "Tutar en az ₺0,01 olmalı.";
        }

        return value > MaxAmount ? "Tutar en fazla ₺999.999.999.999,99 olabilir." : null;
    }
}
