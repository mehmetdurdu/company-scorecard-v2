using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ScoreCard.Infrastructure.Persistence;

namespace ScoreCard.Infrastructure.Identity;

public sealed record TokenPair(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public static class ScoreCardClaims
{
    public const string Tenant = "tid";
    public const string Role = "role";
    public const string Name = "name";
    public const string Session = "sid";
}

public sealed class TokenService(AppDbContext db, IOptions<AuthOptions> options, TimeProvider clock)
{
    private readonly AuthOptions _options = options.Value;

    /// <summary>Starts a new family (one sign-in on one device).</summary>
    public Task<TokenPair> IssueAsync(AppUser user, CancellationToken ct) =>
        IssueInFamilyAsync(user, Guid.CreateVersion7(), Guid.CreateVersion7(), null, ct);

    /// <summary>
    /// Rotates a refresh token. Unknown, expired or revoked → null. A token already replaced or revoked
    /// presented again → the whole family is revoked (reuse detection), then null.
    /// </summary>
    public async Task<TokenPair?> RefreshAsync(string rawToken, CancellationToken ct)
    {
        var token = await FindAsync(rawToken, ct).ConfigureAwait(false);
        if (token is null)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        if (token.RevokedAt is not null || token.ReplacedById is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct).ConfigureAwait(false);
            return null;
        }

        if (token.ExpiresAt <= now)
        {
            return null;
        }

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == token.UserId, ct).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        // Concurrency (review 0001, M-1): the token is claimed with one conditional UPDATE. Of two
        // requests presenting it at once exactly one wins; the other is treated as reuse.
        var successorId = Guid.CreateVersion7();
        var claimed = await db.RefreshTokens
            .Where(t => t.Id == token.Id && t.ReplacedById == null && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedById, successorId), ct)
            .ConfigureAwait(false);
        if (claimed == 0)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct).ConfigureAwait(false);
            return null;
        }

        var pair = await IssueInFamilyAsync(user, token.FamilyId, successorId, token.ExpiresAt, ct).ConfigureAwait(false);

        // A losing request may have revoked the family before the successor row existed; once it is
        // saved, any later revoke covers it, and an earlier one shows on the predecessor.
        var revokedMeanwhile = await db.RefreshTokens
            .AnyAsync(t => t.Id == token.Id && t.RevokedAt != null, ct).ConfigureAwait(false);
        if (revokedMeanwhile)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct).ConfigureAwait(false);
            return null;
        }

        return pair;
    }

    /// <summary>
    /// Sign-out: ends this device's family only; other devices keep their sessions. The family comes
    /// from the caller's access token (review 0001, L-1); a refresh cookie is revoked too, but only
    /// when it belongs to the same user.
    /// </summary>
    public async Task SignOutAsync(Guid userId, Guid sessionFamilyId, string? rawRefreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await RevokeFamilyAsync(sessionFamilyId, now, ct).ConfigureAwait(false);
        var token = rawRefreshToken is null ? null : await FindAsync(rawRefreshToken, ct).ConfigureAwait(false);
        if (token is not null && token.UserId == userId && token.FamilyId != sessionFamilyId)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// An access token is accepted only while its session family is live: sign-out and reuse
    /// detection end access at once instead of after the 15-minute lifetime (spec 0001, AC-5).
    /// </summary>
    public Task<bool> IsSessionActiveAsync(Guid familyId, CancellationToken ct) =>
        db.RefreshTokens.AnyAsync(t => t.FamilyId == familyId && t.RevokedAt == null, ct);

    public static string Hash(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private Task<RefreshToken?> FindAsync(string rawToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return Task.FromResult<RefreshToken?>(null);
        }

        var hash = Hash(rawToken);
        return db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
    }

    private Task<int> RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    private async Task<TokenPair> IssueInFamilyAsync(
        AppUser user, Guid familyId, Guid refreshId, DateTimeOffset? familyExpiresAt, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var refresh = new RefreshToken
        {
            Id = refreshId,
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = Hash(raw),
            CreatedAt = now,
            ExpiresAt = familyExpiresAt ?? now + _options.RefreshTokenLifetime,
        };
        db.RefreshTokens.Add(refresh);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var accessExpires = now + _options.AccessTokenLifetime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = accessExpires.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ScoreCardClaims.Tenant, user.TenantId.ToString()),
                new Claim(ScoreCardClaims.Role, user.Role.ToString()),
                new Claim(ScoreCardClaims.Name, user.DisplayName),
                new Claim(ScoreCardClaims.Session, familyId.ToString()),
            ]),
            SigningCredentials = new SigningCredentials(SigningKey(_options), SecurityAlgorithms.HmacSha256),
        };
        var access = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
        return new TokenPair(access, accessExpires, raw, refresh.ExpiresAt);
    }

    public static SymmetricSecurityKey SigningKey(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var bytes = Encoding.UTF8.GetBytes(options.SigningKey);
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("Auth:SigningKey must be at least 32 bytes (user-secrets / environment).");
        }

        return new SymmetricSecurityKey(bytes);
    }
}
