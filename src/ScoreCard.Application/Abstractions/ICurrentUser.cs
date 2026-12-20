using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Abstractions;

/// <summary>The caller, resolved from the access token (tenant from its claim, docs/architecture.md).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid UserId { get; }

    Guid TenantId { get; }

    Role Role { get; }

    string DisplayName { get; }
}
