using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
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

        // Concurrency (review 0001, H-1): every attempt takes a slot in the database with one atomic
        // UPDATE before the password is checked, so parallel guesses cannot share a stale count. The
        // tracked entity is never saved here — ConcurrencyStamp changes only through UserManager, so a
        // read-modify-SaveChanges would lose updates under load.
        var now = clock.GetUtcNow();
        var windowStart = now - _options.FailureWindow;
        var counted = await db.Users
            .Where(u => u.Id == user.Id && (u.LockoutEnd == null || u.LockoutEnd <= now))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(
                        u => u.AccessFailedCount,
                        u => u.LastFailedSignInAt == null || u.LastFailedSignInAt <= windowStart ? 1 : u.AccessFailedCount + 1)
                    .SetProperty(u => u.LastFailedSignInAt, now),
                ct)
            .ConfigureAwait(false);
        if (counted == 0)
        {
            return LockedOut;
        }

        // Another attempt may have counted in between (we may see more), or a lock or a success may have
        // reset the counter (we may see less). Either way the right-password path stays fail-closed: its
        // reset below runs only while the account is not locked.
        var attempt = await db.Users.AsNoTracking().Where(u => u.Id == user.Id)
            .Select(u => u.AccessFailedCount).SingleAsync(ct).ConfigureAwait(false);
        if (attempt > _options.MaxFailedSignIns)
        {
            await LockAsync(user.Id, now, ct).ConfigureAwait(false);
            return LockedOut;
        }

        var verdict = users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password ?? string.Empty);
        if (verdict == PasswordVerificationResult.Failed)
        {
            if (attempt < _options.MaxFailedSignIns)
            {
                return InvalidCredentials;
            }

            await LockAsync(user.Id, now, ct).ConfigureAwait(false);
            return LockedOut;
        }

        // Success resets the counter — unless the account was locked while the password was checked.
        var reset = await db.Users
            .Where(u => u.Id == user.Id && (u.LockoutEnd == null || u.LockoutEnd <= now))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.AccessFailedCount, 0)
                    .SetProperty(u => u.LastFailedSignInAt, (DateTimeOffset?)null)
                    .SetProperty(u => u.LockoutEnd, (DateTimeOffset?)null),
                ct)
            .ConfigureAwait(false);
        if (reset == 0)
        {
            return LockedOut;
        }

        return await tokens.IssueAsync(user, ct).ConfigureAwait(false);
    }

    private Task<int> LockAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        db.Users
            .Where(u => u.Id == userId && (u.LockoutEnd == null || u.LockoutEnd <= now))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.LockoutEnd, now + _options.LockoutDuration)
                    .SetProperty(u => u.AccessFailedCount, 0),
                ct);
}
