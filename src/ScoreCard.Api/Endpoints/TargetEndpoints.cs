using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mediator;
using ScoreCard.Api.Http;
using ScoreCard.Application.Targets;
using ScoreCard.Domain.Targets;

namespace ScoreCard.Api.Endpoints;

/// <summary>
/// One target field as typed (spec 0006, plan A-2): JSON null or a blank string = no target; a number, or a decimal
/// string, = that amount; any other text = not a number (a field error, never a bare 400).
/// </summary>
[JsonConverter(typeof(TargetFieldJsonConverter))]
public readonly record struct TargetField(decimal? Amount, bool NotANumber)
{
    public TargetInput ToInput() => new(Amount, NotANumber);
}

public sealed class TargetFieldJsonConverter : JsonConverter<TargetField>
{
    public override bool HandleNull => true;

    public override TargetField Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return new TargetField(null, false);
            case JsonTokenType.Number when reader.TryGetDecimal(out var number):
                return new TargetField(number, false);
            case JsonTokenType.String:
                var text = reader.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    return new TargetField(null, false);
                }

                return decimal.TryParse(
                    text.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    ? new TargetField(value, false)
                    : new TargetField(null, true);
            default:
                reader.Skip();
                return new TargetField(null, true);
        }
    }

    public override void Write(Utf8JsonWriter writer, TargetField value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value.Amount is { } amount)
        {
            writer.WriteStringValue(amount.ToString("0.00", CultureInfo.InvariantCulture));
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

/// <summary>"Hedefleri kaydet" (spec 0006): the year, its version, 12 months and 4 manual quarters as typed.</summary>
public sealed record SaveTargetsRequest(int Year, uint Version, IReadOnlyList<TargetField>? Months, IReadOnlyList<TargetField>? Quarters);

/// <summary>
/// Hedefler API (spec 0006). Both act only on the caller's organization: a target year is addressed by its year, not by
/// an id, so there is no route parameter (plan R2) and another organization's targets are never reachable.
/// </summary>
public static class TargetEndpoints
{
    public static IEndpointRouteBuilder MapTargetEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/targets", async (int? year, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTargets(year), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPut("/api/targets", async (SaveTargetsRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SaveTargets(
                    body.Year, body.Version, body.Months?.Select(m => m.ToInput()).ToList(),
                    body.Quarters?.Select(q => q.ToInput()).ToList()), ct)).ToHttp())
            .CurrentTenantOnly();

        return app;
    }
}
