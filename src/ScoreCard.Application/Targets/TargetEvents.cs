using System.Text.Json;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Targets;

namespace ScoreCard.Application.Targets;

/// <summary>
/// The details of one <c>target.changed</c> event (spec 0006, Requirement 5; BR-8): the period, the old and the new target
/// (null = no target) and whether it is a past-period correction. No personal data: the actor is the event's user id.
/// <see cref="Seed"/> marks the demo seed's events (G6).
/// </summary>
public sealed record TargetChangedData(string Period, decimal? Old, decimal? New, bool PastPeriodCorrection, bool Seed = false);

/// <summary>Event-log lines for target changes. The history is read back from them (plan R3) — there is no other table.</summary>
public static class TargetEvents
{
    public const string EntityType = "target";
    public const string Changed = "target.changed";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static EventLogEntry Of(
        TargetYear year, TargetChange change, DateOnly today, Guid actorUserId, DateTimeOffset at, bool seed = false)
    {
        ArgumentNullException.ThrowIfNull(year);
        ArgumentNullException.ThrowIfNull(change);
        var data = new TargetChangedData(
            change.Period.ToString(), change.Old, change.New, change.Period.IsPastPeriodCorrection(change.Old, today), seed);
        return EventLogEntry.Create(year.TenantId, EntityType, year.Id, Changed, actorUserId, at, JsonSerializer.Serialize(data, Json));
    }

    public static TargetChangedData Read(string data) =>
        JsonSerializer.Deserialize<TargetChangedData>(data, Json) ?? throw new JsonException("Empty target event.");
}
