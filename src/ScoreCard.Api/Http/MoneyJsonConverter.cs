using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScoreCard.Api.Http;

/// <summary>
/// An amount as the client sent it: <see cref="Value"/> is null when it was missing or not a number,
/// so the endpoint answers with a field error on "amount" (AC-11) instead of a bare 400.
/// </summary>
[JsonConverter(typeof(AmountInputJsonConverter))]
public readonly record struct AmountInput(decimal? Value)
{
    public const string NotANumber = "Tutar bir sayı olmalı.";
}

public sealed class AmountInputJsonConverter : JsonConverter<AmountInput>
{
    public override AmountInput Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number when reader.TryGetDecimal(out var number) => new AmountInput(number),
            JsonTokenType.String when decimal.TryParse(
                reader.GetString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var text)
                => new AmountInput(text),
            _ => new AmountInput(null),
        };

    public override void Write(Utf8JsonWriter writer, AmountInput value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value.Value is { } amount)
        {
            writer.WriteStringValue(amount.ToString("0.00", CultureInfo.InvariantCulture));
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

/// <summary>
/// Money crosses the wire as a decimal string ("1840000.00"), never a JSON number that JavaScript
/// would turn into a float (docs/conventions.md, Data rules; Known traps). Reading also accepts a number.
/// </summary>
public sealed class MoneyJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetDecimal();
        }

        if (reader.TokenType == JsonTokenType.String
            && decimal.TryParse(reader.GetString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        throw new JsonException("Tutar bir sayı olmalı.");
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString("0.00", CultureInfo.InvariantCulture));
    }
}
