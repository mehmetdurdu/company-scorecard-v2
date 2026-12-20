using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Abstractions;

/// <summary>
/// A request that needs an authenticated caller of one of <see cref="AllowedRoles"/> inside a tenant.
/// The pipeline enforces it: validation → RBAC → tenant (docs/architecture.md).
/// </summary>
public interface IAuthorizedRequest
{
    static abstract IReadOnlyCollection<Role> AllowedRoles { get; }
}
