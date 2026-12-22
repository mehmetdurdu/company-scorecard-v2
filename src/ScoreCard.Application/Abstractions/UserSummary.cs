using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Abstractions;

/// <summary>
/// A user of the caller's organization as other features see it: id, name, role. Init properties
/// (not a positional record) so queries can keep filtering after the projection.
/// </summary>
public sealed record UserSummary
{
    public required Guid Id { get; init; }

    public required string DisplayName { get; init; }

    public required Role Role { get; init; }
}
