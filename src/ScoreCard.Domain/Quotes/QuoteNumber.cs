using System.Globalization;

namespace ScoreCard.Domain.Quotes;

/// <summary>
/// TKF-YYYY-NNN: the year the quote was created in the organization's time zone and the
/// organization's sequence in that year; at least three digits, four from 1000 on (Requirement 3).
/// </summary>
public readonly record struct QuoteNumber
{
    public QuoteNumber(int year, int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 2000);
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        Year = year;
        Sequence = sequence;
    }

    public int Year { get; }

    public int Sequence { get; }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"TKF-{Year}-{Sequence:D3}");
}
