namespace ScoreCard.Infrastructure.Identity;

/// <summary>docs/security.md values; all from configuration ("Auth"), defaults are the v1 baseline.</summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    public string Issuer { get; set; } = "scorecard";

    public string Audience { get; set; } = "scorecard-web";

    /// <summary>HMAC key, at least 32 bytes. From user-secrets / environment — never committed.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(14);

    public int MaxFailedSignIns { get; set; } = 5;

    public TimeSpan FailureWindow { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);
}
