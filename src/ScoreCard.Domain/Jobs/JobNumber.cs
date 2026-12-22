using System.Globalization;

namespace ScoreCard.Domain.Jobs;

/// <summary>
/// İŞ-NNN: the organization's job sequence, never reset by the year; at least three digits, four from
/// 1000 on (spec 0003, Requirement 3). Addresses use the ASCII form IS-NNN (docs/domain.md, İş).
/// </summary>
public readonly record struct JobNumber
{
    private const string DisplayPrefix = "İŞ-";
    private const string AddressPrefix = "IS-";

    public JobNumber(int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        Sequence = sequence;
    }

    public int Sequence { get; }

    /// <summary>The screen form, İŞ-007.</summary>
    public override string ToString() => DisplayPrefix + Digits;

    /// <summary>The address form, IS-007.</summary>
    public string ToAddress() => AddressPrefix + Digits;

    /// <summary>Reads the canonical address form only (IS-007, IS-1000); anything else is no job number.</summary>
    public static bool TryParseAddress(string? text, out JobNumber number)
    {
        number = default;
        if (text is null || !text.StartsWith(AddressPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var digits = text[AddressPrefix.Length..];
        if (digits.Length is < 3 or > 9 || !digits.All(char.IsAsciiDigit)
            || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var sequence) || sequence < 1)
        {
            return false;
        }

        var parsed = new JobNumber(sequence);
        if (parsed.ToAddress() != text)
        {
            return false; // IS-0007 is not the address of İŞ-007
        }

        number = parsed;
        return true;
    }

    private string Digits => Sequence.ToString("D3", CultureInfo.InvariantCulture);
}
