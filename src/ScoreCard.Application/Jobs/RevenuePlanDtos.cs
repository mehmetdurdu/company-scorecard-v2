using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Application.Jobs;

/// <summary>A line as the client sent it: the period as "YYYY-MM", the amount null when it was not a number.</summary>
public sealed record RevenuePlanLineInput(string? Period, decimal? Amount);

/// <summary>One stored line on the panel (S-1): GECİKTİ is computed with the organization's today (BR-5).</summary>
public sealed record RevenueLineDto(string Period, decimal Amount, RevenueLineStatus Status, bool Overdue);

/// <summary>
/// The job's plan (S-1, S-8): template and its parameters (so the editor reopens it unchanged — L-2), the lines in
/// plan order and their total, which always equals the contract amount (BR-9).
/// </summary>
public sealed record RevenuePlanDto(
    AllocationTemplate Template,
    int? Installments,
    string? FirstPeriod,
    IReadOnlyList<RevenueLineDto> Lines,
    decimal Total,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

/// <summary>A previewed line (no status yet: nothing is stored).</summary>
public sealed record PlanLineDto(string Period, decimal Amount);

/// <summary>
/// What the editor shows while the user works (S-3, S-4, S-6): the lines, their total and its difference from the
/// contract amount — made by the API, never by the client (AD-6). <see cref="Errors"/> holds line errors; the total
/// is judged on the readable amounts. <see cref="Equal"/>: no line error and the total is the contract amount.
/// </summary>
public sealed record RevenuePlanPreviewDto(
    IReadOnlyList<PlanLineDto> Lines,
    decimal Total,
    decimal Difference,
    bool Equal,
    string? Message,
    IReadOnlyDictionary<string, string[]> Errors);

/// <summary>Reading the client's plan input: template name, "YYYY-MM" periods.</summary>
internal static class RevenuePlanInput
{
    public static Result<AllocationTemplate?> Template(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (AllocationTemplate?)null;
        }

        return Enum.TryParse<AllocationTemplate>(text, ignoreCase: true, out var template)
               && Enum.IsDefined(template)
               && !char.IsAsciiDigit(text.Trim()[0])
            ? template
            : Error.Validation("template", "Dağıtım şablonu seçin.");
    }

    public static Result<Period?> FirstPeriod(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (Period?)null;
        }

        return Period.TryParse(text) is { } period
            ? period
            : Error.Validation("firstPeriod", "Dönem Ocak 2000 ile başlangıçtan 120 ay sonrası arasında olmalı.");
    }

    public static IReadOnlyList<PlanLineInput>? Lines(IReadOnlyList<RevenuePlanLineInput>? lines) =>
        lines?.Select(l => new PlanLineInput(Period.TryParse(l?.Period), l?.Amount)).ToList();

    public static PlanLineDto ToDto(PlanLine line) => new(line.Period.ToString(), line.Amount);
}
