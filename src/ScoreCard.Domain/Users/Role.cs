namespace ScoreCard.Domain.Users;

/// <summary>The four v1 roles (docs/security.md, RBAC matrix). A user has exactly one.</summary>
public enum Role
{
    Owner = 1,
    Sales = 2,
    Finance = 3,
    Viewer = 4,
}

public static class Roles
{
    public static IReadOnlyList<Role> All { get; } = [Role.Owner, Role.Sales, Role.Finance, Role.Viewer];
}
