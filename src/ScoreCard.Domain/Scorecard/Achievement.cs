namespace ScoreCard.Domain.Scorecard;

/// <summary>
/// The achievement percentage of the scorecard's target card (spec 0006, Requirement 7; G3): floor(actual / target ×
/// 100), a whole number rounded down (%68,9 → %68), so "%100" never shows before the target is met. It may pass 100.
/// None when the target is ₺0 or missing. <c>long</c>: a ₺0,01 target does not overflow (plan L-5).
/// </summary>
public static class Achievement
{
    public static long? Percent(decimal actual, decimal? target)
    {
        if (target is not { } t || t <= 0m)
        {
            return null;
        }

        var percent = decimal.Floor(actual * 100m / t);
        return percent >= long.MaxValue ? long.MaxValue : (long)percent;
    }
}
