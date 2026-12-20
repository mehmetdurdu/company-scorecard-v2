namespace ScoreCard.Domain.Common;

/// <summary>
/// A positive management amount, VAT excluded, in the organization's single currency (BR-13).
/// Two decimals at most; never float (docs/conventions.md, Data rules).
/// </summary>
public readonly record struct Money
{
    public const decimal Min = 1m;
    public const decimal Max = 999_999_999_999m;

    private Money(decimal amount) => Amount = amount;

    public decimal Amount { get; }

    /// <summary>Validates an entered amount: 1 ≤ amount ≤ 999.999.999.999, at most two decimals.</summary>
    public static Result<Money> Create(decimal amount, string field = "amount")
    {
        if (decimal.Round(amount, 2, MidpointRounding.AwayFromZero) != amount)
        {
            return Error.Validation(field, "Tutar en fazla iki ondalık hane içerebilir.");
        }

        if (amount < Min)
        {
            return Error.Validation(field, "Tutar 0'dan büyük olmalı.");
        }

        if (amount > Max)
        {
            return Error.Validation(field, "Tutar en fazla 999.999.999.999 olabilir.");
        }

        return new Money(amount);
    }

    /// <summary>Rehydrates a stored amount (already validated when written).</summary>
    public static Money FromStored(decimal amount) => new(amount);
}
