using System.Text.Json;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>
/// Who may do what on quotes (Requirement 10; docs/security.md RBAC). Roles are checked by the
/// pipeline; ownership — Sales writes only the quotes it is responsible for — is checked here,
/// the single place every write command calls (plan R2).
/// </summary>
public static class QuoteAccess
{
    public static IReadOnlyCollection<Role> Readers { get; } = [Role.Owner, Role.Sales, Role.Finance];

    public static IReadOnlyCollection<Role> Writers { get; } = [Role.Owner, Role.Sales];

    public static IReadOnlyCollection<Role> Assigners { get; } = [Role.Owner];

    /// <summary>Roles a quote's responsible user may have.</summary>
    public static IReadOnlyCollection<Role> ResponsibleRoles { get; } = [Role.Owner, Role.Sales];

    public static bool CanEdit(ICurrentUser user, Quote quote)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(quote);
        return user.Role switch
        {
            Role.Owner => true,
            Role.Sales => quote.OwnerUserId == user.UserId,
            _ => false,
        };
    }

    /// <summary>The checks every write on an existing quote starts with: ownership, then the version it was based on.</summary>
    public static Error? CheckWrite(ICurrentUser user, Quote quote, uint basedOnVersion)
    {
        if (!CanEdit(user, quote))
        {
            return Error.Forbidden();
        }

        return quote.Version != basedOnVersion ? StaleVersion() : null;
    }

    public static Error StaleVersion() =>
        Error.Conflict("quote/conflict", "Bu teklif siz bakarken değişti. Güncel hali görüp yeniden deneyin.");
}

/// <summary>Event-log lines for quote changes (Requirement 7; BR-8): actor and time, details as JSON.</summary>
internal static class QuoteEvents
{
    public static EventLogEntry Of(Quote quote, string eventType, ICurrentUser actor, DateTimeOffset at, object details) =>
        EventLogEntry.Create(quote.TenantId, "quote", quote.Id, eventType, actor.UserId, at, JsonSerializer.Serialize(details));
}
