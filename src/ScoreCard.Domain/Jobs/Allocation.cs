using System.Globalization;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Jobs;

/// <summary>One planned line before it is stored: a period and an amount (kuruş, two decimals at most).</summary>
public readonly record struct PlanLine(Period Period, decimal Amount);

/// <summary>A collected line as the plan editor must send it back unchanged (spec 0005, Requirement 6).</summary>
public readonly record struct CollectedLine(Guid Id, Period Period, decimal Amount);

/// <summary>
/// What a plan save did (<see cref="Job.SetRevenuePlan"/>): the template kept, the lines in plan order, whether it was
/// the first plan, and the past periods it touched — non-empty means a past-period correction (BR-12, G3).
/// <see cref="LineIds"/> runs beside <see cref="Lines"/>: a collected line's id, null for a new pending line (spec 0005).
/// </summary>
public sealed record RevenuePlanChange(
    AllocationTemplate Template,
    IReadOnlyList<PlanLine> Lines,
    bool IsFirst,
    IReadOnlyList<Period> PastPeriodsTouched,
    IReadOnlyList<Guid?>? LineIds = null)
{
    public bool IsPastPeriodCorrection => PastPeriodsTouched.Count > 0;

    public Guid? IdAt(int index) => LineIds is { } ids ? ids[index] : null;
}

/// <summary>
/// A line as the user sent it: either part may be missing or unreadable (null). <see cref="Id"/> names a collected
/// line sent back unchanged; a new or pending line has none (spec 0005, plan check round 1, M-2, M-4).
/// </summary>
public readonly record struct PlanLineInput(Period? Period, decimal? Amount, Guid? Id = null);

/// <summary>
/// The revenue plan's money rules, in one place (spec 0004, Requirements 2–4; BR-9). Pure: no clock, no storage.
/// Equal installments are cut down to the kuruş and the remainder goes to the last one (G1), so the last
/// installment is never smaller than the others and the difference is less than N kuruş.
/// </summary>
public static class Allocation
{
    public const int MinInstallments = 2;
    public const int MaxInstallments = 120;
    public const int MaxLines = 120;

    /// <summary>The latest period of a plan: the start month plus 120 months (Requirement 4).</summary>
    public const int HorizonMonths = 120;

    public const decimal MinLineAmount = 0.01m;

    public static Period LatestPeriod(DateOnly startDate) => Period.From(startDate).AddMonths(HorizonMonths);

    /// <summary>The lines a template makes. Manual starts with one line: the start month, the whole amount.</summary>
    public static Result<IReadOnlyList<PlanLine>> FromTemplate(
        AllocationTemplate template, Money contractAmount, int? installments, Period? firstPeriod, DateOnly startDate) =>
        FromTemplate(template, contractAmount.Amount, installments, firstPeriod, startDate);

    /// <summary>
    /// The lines a template makes for <paramref name="amount"/>: the contract amount, or — once lines are collected —
    /// what is left to plan (spec 0005, Requirement 6). The amount may be under ₺1 (plan R3).
    /// </summary>
    public static Result<IReadOnlyList<PlanLine>> FromTemplate(
        AllocationTemplate template, decimal amount, int? installments, Period? firstPeriod, DateOnly startDate) =>
        template switch
        {
            AllocationTemplate.OneTime => OneTime(amount, firstPeriod ?? Period.From(startDate), startDate),
            AllocationTemplate.EqualInstallments => EqualInstallments(
                amount, installments, firstPeriod ?? Period.From(startDate), startDate),
            AllocationTemplate.Manual => Lines(new PlanLine(Period.From(startDate), amount)),
            _ => Error.Validation("template", "Dağıtım şablonu seçin."),
        };

    public static Result<IReadOnlyList<PlanLine>> OneTime(Money contractAmount, Period period, DateOnly startDate) =>
        OneTime(contractAmount.Amount, period, startDate);

    public static Result<IReadOnlyList<PlanLine>> OneTime(decimal amount, Period period, DateOnly startDate)
    {
        if (CheckPeriod(period, startDate) is { } message)
        {
            return Error.Validation("firstPeriod", message);
        }

        return Lines(new PlanLine(period, amount));
    }

    public static Result<IReadOnlyList<PlanLine>> EqualInstallments(
        Money contractAmount, int? installments, Period firstPeriod, DateOnly startDate) =>
        EqualInstallments(contractAmount.Amount, installments, firstPeriod, startDate);

    public static Result<IReadOnlyList<PlanLine>> EqualInstallments(
        decimal amount, int? installments, Period firstPeriod, DateOnly startDate)
    {
        var errors = new List<Error>();
        if (installments is not { } n || n < MinInstallments || n > MaxInstallments)
        {
            errors.Add(Error.Validation("installments", "Taksit sayısı 2 ile 120 arasında olmalı."));
        }
        else if (amount * 100m < n)
        {
            errors.Add(Error.Validation("installments", "Taksit sayısı bu tutar için çok büyük."));
        }
        else if (firstPeriod.AddMonths(n - 1) > LatestPeriod(startDate))
        {
            errors.Add(Error.Validation("installments", "Son taksit başlangıçtan 120 ay sonrasını aşamaz."));
        }

        if (CheckPeriod(firstPeriod, startDate) is { } periodMessage)
        {
            errors.Add(Error.Validation("firstPeriod", periodMessage));
        }

        if (Job.Merge(errors) is { } invalid)
        {
            return invalid;
        }

        var count = installments!.Value;
        var total = amount;
        var installment = decimal.Floor(total * 100m / count) / 100m; // cut down to the kuruş (G1)
        var last = total - (installment * (count - 1));
        var lines = Enumerable.Range(0, count)
            .Select(i => new PlanLine(firstPeriod.AddMonths(i), i == count - 1 ? last : installment))
            .ToList();
        return lines;
    }

    /// <summary>
    /// Every line rule at once (Requirements 4, 14): line count, each line's period and amount, then — only when the
    /// lines themselves are valid — the total (Requirement 3). Returns the lines in plan order: period, then entry order.
    /// </summary>
    public static Result<IReadOnlyList<PlanLine>> CheckLines(
        IReadOnlyList<PlanLineInput>? lines, Money contractAmount, DateOnly startDate)
    {
        if (lines is null || lines.Count == 0 || lines.Count > MaxLines)
        {
            return Error.Validation("lines", "Plan en az 1, en çok 120 satır içerir.");
        }

        var errors = new List<Error>();
        for (var i = 0; i < lines.Count; i++)
        {
            var key = string.Create(CultureInfo.InvariantCulture, $"lines[{i}]");
            var line = lines[i];
            if (line.Period is not { } period)
            {
                errors.Add(Error.Validation($"{key}.period", "Dönem zorunlu."));
            }
            else if (CheckPeriod(period, startDate) is { } periodMessage)
            {
                errors.Add(Error.Validation($"{key}.period", periodMessage));
            }

            if (CheckAmount(line.Amount) is { } amountMessage)
            {
                errors.Add(Error.Validation($"{key}.amount", amountMessage));
            }
        }

        if (Job.Merge(errors) is { } invalid)
        {
            return invalid;
        }

        var ordered = lines
            .Select((l, i) => (Line: new PlanLine(l.Period!.Value, l.Amount!.Value), Index: i))
            .OrderBy(x => x.Line.Period)
            .ThenBy(x => x.Index)
            .Select(x => x.Line)
            .ToList();
        return TotalMismatch(Sum(ordered), contractAmount) is { } mismatch ? mismatch : ordered;
    }

    public static decimal Sum(IEnumerable<PlanLine> lines) => lines.Sum(l => l.Amount);

    /// <summary>Requirement 3: the lines must sum to the contract amount, to the kuruş. Null when they do.</summary>
    public static Error? TotalMismatch(decimal total, Money contractAmount)
    {
        var difference = total - contractAmount.Amount;
        if (difference == 0)
        {
            return null;
        }

        var side = difference > 0 ? "fazla" : "eksik";
        return Error.Validation(
            "total",
            $"Satırların toplamı sözleşme tutarından {FormatTry(Math.Abs(difference))} {side}.",
            "revenue-plan/total-mismatch");
    }

    /// <summary>tr-TR display, kuruş only when present (G4): 5000 → "₺5.000", 1250.5 → "₺1.250,50".</summary>
    public static string FormatTry(decimal amount)
    {
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        var format = decimal.Truncate(amount) == amount ? "#,0" : "#,0.00";
        return "₺" + amount.ToString(format, culture);
    }

    private static string? CheckPeriod(Period period, DateOnly startDate) =>
        period < Period.Earliest || period > LatestPeriod(startDate)
            ? "Dönem Ocak 2000 ile başlangıçtan 120 ay sonrası arasında olmalı."
            : null;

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

        if (value < MinLineAmount)
        {
            return "Satır tutarı en az ₺0,01 olmalı.";
        }

        return value > Money.Max ? "Tutar en fazla 999.999.999.999 olabilir." : null;
    }

    private static Result<IReadOnlyList<PlanLine>> Lines(params PlanLine[] lines) => lines;
}
