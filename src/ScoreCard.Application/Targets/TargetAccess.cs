using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Targets;

/// <summary>
/// Who may do what on targets (spec 0006, Requirement 12; S1; docs/security.md RBAC "Hedef"). Only the Owner sees the
/// targets screen and writes targets; every role reads the scorecard's cards (GetScorecard).
/// </summary>
public static class TargetAccess
{
    public static IReadOnlyCollection<Role> Readers { get; } = [Role.Owner];

    public static IReadOnlyCollection<Role> Writers { get; } = [Role.Owner];

    public static bool CanWrite(ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Writers.Contains(user.Role);
    }

    /// <summary>Requirement 11: the year's targets were saved by someone else since the caller read them.</summary>
    public static Error StaleVersion() =>
        Error.Conflict("target/conflict", "Hedefler siz bakarken değişti. Güncel hali görüp yeniden deneyin.");
}
