using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// "Düzenle" → "Kaydet" (spec 0007, Requirements 3, 4, 6, 12). Order (plan): the expense (missing → the caller's own
/// deleted one: 409 "Bu gider silinmiş", else 404 — plan R2), the version (→ 409 "Bu gider siz bakarken değişti"), the
/// field rules (→ 400), then the write. Nothing changed → no write, no event. The row and its <c>expense.changed</c>
/// event in one save; a write lost to a parallel one asks the log again, so a parallel delete answers "silinmiş" (A-1).
/// </summary>
public sealed record UpdateExpense(Guid Id, uint Version, DateOnly? Date, Guid? CategoryId, string? Description, decimal? Amount)
    : ICommand<Result<ExpenseRowDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Writers;
}

public sealed class UpdateExpenseHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<UpdateExpense, Result<ExpenseRowDto>>
{
    public async ValueTask<Result<ExpenseRowDto>> Handle(UpdateExpense command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var expense = await db.Expenses.SingleOrDefaultAsync(e => e.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (expense is null)
        {
            return await ExpenseAccess.MissingAsync(db, command.Id, cancellationToken).ConfigureAwait(false);
        }

        if (expense.Version != command.Version)
        {
            return ExpenseAccess.StaleVersion();
        }

        var input = new ExpenseInput(command.Date, command.CategoryId, command.Description, command.Amount);
        var found = await ExpenseScreen.CategoryExistsAsync(db, command.CategoryId, cancellationToken).ConfigureAwait(false);
        if (ExpenseRules.Check(input, found, now.Today) is { } invalid)
        {
            return invalid;
        }

        var change = expense.Update(ExpenseRules.Values(input), now.Now, currentUser.UserId);
        if (change is null)
        {
            return await ExpenseScreen.RowAsync(db, expense, cancellationToken).ConfigureAwait(false); // unchanged (Requirement 3)
        }

        var names = await ExpenseScreen.NamesAsync(db, [change.Old.CategoryId, change.New.CategoryId], cancellationToken).ConfigureAwait(false);
        db.EventLog.Add(ExpenseEvents.Of(expense, change.Old, change.New, names, now.Today, currentUser.UserId, now.Now));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await ExpenseWrites.LostAsync(db, command.Id, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ExpenseAccess.Is(ex, "23503"))
        {
            return ExpenseRules.CategoryNotFound(); // the category was deleted meanwhile (plan R3)
        }

        return await ExpenseScreen.RowAsync(db, expense, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>What the expense writes share.</summary>
internal static class ExpenseWrites
{
    /// <summary>
    /// A write lost to a parallel one between our read and our write (A-1): deleted meanwhile → "Bu gider silinmiş",
    /// else "siz bakarken değişti". The log is read through a fresh query, so the parallel delete's event is seen.
    /// </summary>
    public static async Task<Error> LostAsync(IAppDbContext db, Guid id, CancellationToken cancellationToken)
    {
        var missing = await ExpenseAccess.MissingAsync(db, id, cancellationToken).ConfigureAwait(false);
        return missing.Kind == ErrorKind.Conflict ? missing : ExpenseAccess.StaleVersion();
    }
}
