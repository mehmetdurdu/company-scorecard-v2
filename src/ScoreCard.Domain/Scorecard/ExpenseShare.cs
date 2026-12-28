namespace ScoreCard.Domain.Scorecard;

/// <summary>A category's share of the month's expenses: whole percent, and whether to show it as "&lt;%1".</summary>
public readonly record struct Share(long Percent, bool BelowOne);

/// <summary>
/// The expense breakdown's share (spec 0007, Requirement 9; G1): floor(category × 100 / month's total), rounded down to a
/// whole number (₺4.250,50 / ₺168.430,50 = %2,5 → %2). Under %1 but above ₺0 is "&lt;%1". The shares need not add up
/// to %100. A ₺0 total has no share.
/// </summary>
public static class ExpenseShare
{
    public static Share Of(decimal amount, decimal total)
    {
        if (total <= 0m)
        {
            return new Share(0, false);
        }

        var percent = (long)decimal.Floor(amount * 100m / total);
        return new Share(percent, amount > 0m && percent < 1);
    }
}
