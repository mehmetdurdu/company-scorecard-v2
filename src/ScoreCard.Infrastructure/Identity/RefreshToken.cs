namespace ScoreCard.Infrastructure.Identity;

/// <summary>
/// One refresh credential. Only its SHA-256 hash is stored. A sign-in starts a family; each refresh
/// replaces the token inside it. Presenting a used token revokes the whole family (reuse = theft).
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid FamilyId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public Guid? ReplacedById { get; set; }
}
