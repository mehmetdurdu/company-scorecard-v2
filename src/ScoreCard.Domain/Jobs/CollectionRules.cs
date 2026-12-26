using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Jobs;

/// <summary>
/// The collection rules, in one place (spec 0005, Requirements 1–3; BR-6, BR-10). Pure: no clock, no storage. The
/// amount runs from ₺0,01 to the line's amount (equal = a full collection, less = the line splits); the date runs from
/// 01.01.2000 to the organization's today; the note is optional, 500 characters at most (G2).
/// </summary>
public static class CollectionRules
{
    public const int NoteMaxLength = 500;

    public static readonly DateOnly EarliestDate = new(2000, 1, 1);

    /// <summary>Every field rule at once (Requirement 13): null when the input is valid.</summary>
    public static Error? Check(decimal lineAmount, decimal? amount, DateOnly? collectedOn, string? note, DateOnly today)
    {
        var errors = new List<Error>();
        if (CheckAmount(lineAmount, amount) is { } amountMessage)
        {
            errors.Add(Error.Validation("amount", amountMessage));
        }

        if (collectedOn is not { } date)
        {
            errors.Add(Error.Validation("collectedOn", "Tahsilat tarihi zorunlu."));
        }
        else if (date > today)
        {
            errors.Add(Error.Validation("collectedOn", "Tahsilat tarihi bugünden sonra olamaz."));
        }
        else if (date < EarliestDate)
        {
            errors.Add(Error.Validation("collectedOn", "Tahsilat tarihi 01.01.2000'den önce olamaz."));
        }

        if (Note(note) is { Length: > NoteMaxLength })
        {
            errors.Add(Error.Validation("note", "Not en çok 500 karakter olabilir."));
        }

        return Job.Merge(errors);
    }

    /// <summary>
    /// A partial collection adds a line, so a plan already at 120 lines takes only a full one (G1). Null when there is
    /// room or nothing is split.
    /// </summary>
    public static Error? CheckRoom(int planLineCount, decimal lineAmount, decimal amount) =>
        amount < lineAmount && planLineCount >= Allocation.MaxLines
            ? Error.Validation("amount", "Plan en çok 120 satır olabilir; önce planı düzenleyin.")
            : null;

    /// <summary>The note as stored: trimmed, null when blank.</summary>
    public static string? Note(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static string? CheckAmount(decimal lineAmount, decimal? amount)
    {
        if (amount is not { } value)
        {
            return "Tutar bir sayı olmalı.";
        }

        if (decimal.Round(value, 2, MidpointRounding.AwayFromZero) != value)
        {
            return "Tutar en fazla iki ondalık hane içerebilir.";
        }

        if (value < Allocation.MinLineAmount)
        {
            return "Tutar en az ₺0,01 olmalı.";
        }

        return value > lineAmount
            ? $"Tutar satır tutarını ({Allocation.FormatTry(lineAmount)}) aşamaz."
            : null;
    }
}
