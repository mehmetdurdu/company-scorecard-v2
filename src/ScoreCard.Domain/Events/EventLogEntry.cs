using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Events;

/// <summary>
/// One line of the append-only event log (docs/domain.md, Olay günlüğü; BR-8): who did what, when.
/// Never changed or deleted; the persistence layer refuses both.
/// </summary>
public sealed class EventLogEntry : ITenantOwned
{
    private EventLogEntry(
        Guid id, Guid tenantId, string entityType, Guid entityId, string eventType,
        Guid actorUserId, DateTimeOffset occurredAt, string data)
    {
        Id = id;
        TenantId = tenantId;
        EntityType = entityType;
        EntityId = entityId;
        EventType = eventType;
        ActorUserId = actorUserId;
        OccurredAt = occurredAt;
        Data = data;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string EntityType { get; private set; }

    public Guid EntityId { get; private set; }

    /// <summary>e.g. quote.opened, quote.revision-added, quote.status-changed, quote.owner-changed.</summary>
    public string EventType { get; private set; }

    public Guid ActorUserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>The event's details as JSON (e.g. from/to status, loss reason, revision number).</summary>
    public string Data { get; private set; }

    public static EventLogEntry Create(
        Guid tenantId, string entityType, Guid entityId, string eventType,
        Guid actorUserId, DateTimeOffset occurredAt, string data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentNullException.ThrowIfNull(data);
        return new EventLogEntry(Guid.CreateVersion7(), tenantId, entityType, entityId, eventType, actorUserId, occurredAt, data);
    }
}
