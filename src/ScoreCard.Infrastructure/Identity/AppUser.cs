using Microsoft.AspNetCore.Identity;
using ScoreCard.Domain.Users;

namespace ScoreCard.Infrastructure.Identity;

/// <summary>
/// A user of exactly one organization. Not tenant-filtered: sign-in looks the user up by e-mail
/// before any tenant context exists; e-mail is unique across the system.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public Guid TenantId { get; set; }

    public Role Role { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Last failed sign-in; failures older than the lockout window no longer count (plan R4).</summary>
    public DateTimeOffset? LastFailedSignInAt { get; set; }
}
