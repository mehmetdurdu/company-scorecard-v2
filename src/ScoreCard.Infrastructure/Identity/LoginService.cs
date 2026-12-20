using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ScoreCard.Domain.Common;
using ScoreCard.Infrastructure.Persistence;

namespace ScoreCard.Infrastructure.Identity;

/// <summary>
/// E-mail + password sign-in with a windowed lockout (docs/security.md): 5 failures within 15 minutes
/// lock the account for 15 minutes. All time comes from <see cref="TimeProvider"/>.
/// </summary>
public sealed class LoginService(
    UserManager<AppUser> users,
    AppDbContext db,
    TokenService tokens,
    IOptions<AuthOptions> options,
    TimeProvider clock)
{
    public static readonly Error InvalidCredentials =
        new("auth/invalid-credentials", "E-posta veya parola hatalı.", ErrorKind.Unauthorized);

    public static readonly Error LockedOut =
        new("auth/locked-out", "Çok fazla başarısız deneme yapıldı. 15 dakika sonra tekrar deneyin.", ErrorKind.LockedOut);

    // A real hash of a random secret: unknown e-mails cost the same verification work (no timing oracle).
    private static readonly Lazy<string> DummyHash =
        new(() => new PasswordHasher<AppUser>().HashPassword(new AppUser(), Guid.NewGuid().ToString("N")));

    private readonly AuthOptions _options = options.Value;

    public async Task<Result<TokenPair>> SignInAsync(string email, string password, CancellationToken ct)
    {
        var user = string.IsNullOrWhiteSpace(email) ? null : await users.FindByEmailAsync(email.Trim()).ConfigureAwait(false);
        if (user is null || user.PasswordHash is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), DummyHash.Value, password ?? string.Empty);
            return InvalidCredentials;
        }

        var now = clock.GetUtcNow();
        if (user.LockoutEnd is { } lockedUntil && lockedUntil > now)
        {
            return LockedOut;
        }

        if (user.LastFailedSignInAt is { } lastFailure && now - lastFailure >= _options.FailureWindow)
        {
            user.AccessFailedCount = 0;
        }

        var verdict = users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password ?? string.Empty);
        if (verdict == PasswordVerificationResult.Failed)
        {
            user.AccessFailedCount++;
            user.LastFailedSignInAt = now;
            var locked = user.AccessFailedCount >= _options.MaxFailedSignIns;
            if (locked)
            {
                user.LockoutEnd = now + _options.LockoutDuration;
                user.AccessFailedCount = 0;
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return locked ? LockedOut : InvalidCredentials;
        }

        user.AccessFailedCount = 0;
        user.LastFailedSignInAt = null;
        user.LockoutEnd = null;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await tokens.IssueAsync(user, ct).ConfigureAwait(false);
    }
}
