using System.Text.Json;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// Who may do what on jobs (spec 0003, Requirement 12; docs/security.md RBAC "İş / Gelir"). Roles are
/// checked by the pipeline; this is the one place the job commands and the panel ask.
/// </summary>
public static class JobAccess
{
    /// <summary>Owner, Sales and Finance read every job of the organization; Viewer has no job screen.</summary>
    public static IReadOnlyCollection<Role> Readers { get; } = [Role.Owner, Role.Sales, Role.Finance];

    /// <summary>Only the Owner opens, completes and cancels jobs (K2).</summary>
    public static IReadOnlyCollection<Role> Writers { get; } = [Role.Owner];

    /// <summary>The Owner and Finance set and edit revenue plans (spec 0004, S2); Sales reads them.</summary>
    public static IReadOnlyCollection<Role> PlanWriters { get; } = [Role.Owner, Role.Finance];

    /// <summary>The Owner and Finance collect lines and undo collections (spec 0005, Requirement 11).</summary>
    public static IReadOnlyCollection<Role> CollectionWriters { get; } = [Role.Owner, Role.Finance];

    public static bool CanCollect(ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return CollectionWriters.Contains(user.Role);
    }

    public static bool CanWritePlan(ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return PlanWriters.Contains(user.Role);
    }

    public static bool CanWrite(ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Writers.Contains(user.Role);
    }

    /// <summary>A write on an existing job must be based on its current version (Requirement 9).</summary>
    public static Error? CheckVersion(Job job, uint basedOnVersion)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Version != basedOnVersion ? StaleVersion() : null;
    }

    public static Error StaleVersion() =>
        Error.Conflict("job/conflict", "Bu iş siz bakarken değişti. Güncel hali görüp yeniden deneyin.");

    /// <summary>The second opening from the same quote: names the job it already became (BR-3, AC-3).</summary>
    public static Error AlreadyConverted(string existingNumber) =>
        Error.Conflict("job/quote-converted", $"Bu teklif zaten bir işe dönüştü: {existingNumber}.") with
        {
            FieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["job"] = [existingNumber] },
        };
}

/// <summary>Event-log lines for job changes (Requirement 8; BR-8): actor and time, details as JSON.</summary>
internal static class JobEvents
{
    public static EventLogEntry Of(Job job, string eventType, ICurrentUser actor, DateTimeOffset at, object details) =>
        EventLogEntry.Create(job.TenantId, "job", job.Id, eventType, actor.UserId, at, JsonSerializer.Serialize(details));
}
