using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>A deleted expense's id.</summary>
public sealed record ExpenseDeletedDto(Guid Id);

/// <summary>
/// "Sil" after the confirmation (spec 0007, Requirements 5, 6, 12): for good (G3); the old values stay in the
/// <c>expense.deleted</c> event, a past-period correction when the expense's month has ended. Order as
/// <see cref="UpdateExpense"/>: the expense (→ "silinmiş" / 404), the version (→ 409), then the delete and the event in
/// one save.
/// </summary>
public sealed record DeleteExpense(Guid Id, uint Version) : ICommand<Result<ExpenseDeletedDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Writers;
}

public sealed class DeleteExpenseHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<DeleteExpense, Result<ExpenseDeletedDto>>
{
    public async ValueTask<Result<ExpenseDeletedDto>> Handle(DeleteExpense command, CancellationToken cancellationToken)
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

        var old = expense.Values;
        var names = await ExpenseScreen.NamesAsync(db, [old.CategoryId], cancellationToken).ConfigureAwait(false);
        db.Expenses.Remove(expense);
        db.EventLog.Add(ExpenseEvents.Of(expense, old, null, names, now.Today, currentUser.UserId, now.Now));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await ExpenseWrites.LostAsync(db, command.Id, cancellationToken).ConfigureAwait(false);
        }

        return new ExpenseDeletedDto(command.Id);
    }
}
