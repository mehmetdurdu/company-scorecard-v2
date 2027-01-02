using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// Who may do what on expenses (spec 0007, Requirement 13; S7; docs/security.md RBAC "Gider"): the Owner and Finance see
/// the expenses screen and write expenses and categories; Sales and Viewer neither read nor write them. Every role reads
/// the scorecard's card and breakdown (GetScorecard). Also the expense errors the commands share.
/// </summary>
public static class ExpenseAccess
{
    public static IReadOnlyCollection<Role> Readers { get; } = [Role.Owner, Role.Finance];

    public static IReadOnlyCollection<Role> Writers { get; } = [Role.Owner, Role.Finance];

    /// <summary>The 50-category trigger's SQLSTATE (migration Expenses; plan R4, A-5).</summary>
    public const string CategoryLimitSqlState = "SC050";

    public static bool CanWrite(ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Writers.Contains(user.Role);
    }

    /// <summary>Requirement 12: the expense was changed by someone else since the caller read it.</summary>
    public static Error StaleVersion() =>
        Error.Conflict("expense/conflict", "Bu gider siz bakarken değişti. Güncel hali görüp yeniden deneyin.");

    /// <summary>Requirement 12: the expense was deleted by someone else since the caller read it.</summary>
    public static Error Deleted() => Error.Conflict("expense/deleted", "Bu gider silinmiş.");

    /// <summary>Plan R5: the category was renamed or deleted by someone else since the caller read it.</summary>
    public static Error CategoryStale() =>
        Error.Conflict("expense-category/conflict", "Kategori siz bakarken değişti. Güncel hali görüp yeniden deneyin.");

    /// <summary>Plan M-1: the filter names a category that is not (or no longer) the organization's.</summary>
    public static Error CategoryNotFound() => Error.NotFound("expense-category/not-found");

    /// <summary>
    /// Plan R2: an id that is not found is the caller's own deleted expense when its organization's event log holds an
    /// <c>expense.deleted</c> for it — the log is tenant-filtered, so another organization's id stays "not found".
    /// </summary>
    public static async Task<Error> MissingAsync(IAppDbContext db, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var deleted = await db.EventLog.AsNoTracking()
            .AnyAsync(e => e.EntityType == ExpenseEvents.EntityType && e.EntityId == id && e.EventType == ExpenseEvents.Deleted, cancellationToken)
            .ConfigureAwait(false);
        return deleted ? Deleted() : Error.NotFound();
    }

    public static bool Is(DbUpdateException exception, string sqlState) =>
        exception?.InnerException is DbException { SqlState: { } state } && state == sqlState;
}
