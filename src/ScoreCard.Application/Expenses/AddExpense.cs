using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// "+ Gider ekle" → "Kaydet" (spec 0007, Requirements 3, 4, 6): every field rule at once (→ 400, nothing saved), then the
/// expense and its <c>expense.added</c> event in one save. Never a past-period correction, not even into an ended month.
/// A category deleted between the check and the write is refused by the database key (→ "Kategori bulunamadı", plan R3).
/// </summary>
public sealed record AddExpense(DateOnly? Date, Guid? CategoryId, string? Description, decimal? Amount)
    : ICommand<Result<ExpenseRowDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Writers;
}

public sealed class AddExpenseHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<AddExpense, Result<ExpenseRowDto>>
{
    public async ValueTask<Result<ExpenseRowDto>> Handle(AddExpense command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var input = new ExpenseInput(command.Date, command.CategoryId, command.Description, command.Amount);
        var found = await ExpenseScreen.CategoryExistsAsync(db, command.CategoryId, cancellationToken).ConfigureAwait(false);
        if (ExpenseRules.Check(input, found, now.Today) is { } invalid)
        {
            return invalid;
        }

        var values = ExpenseRules.Values(input);
        var expense = Expense.Create(Guid.CreateVersion7(), currentUser.TenantId, values, now.Now, currentUser.UserId);
        var names = await ExpenseScreen.NamesAsync(db, [values.CategoryId], cancellationToken).ConfigureAwait(false);
        db.Expenses.Add(expense);
        db.EventLog.Add(ExpenseEvents.Of(expense, null, values, names, now.Today, currentUser.UserId, now.Now));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ExpenseAccess.Is(ex, "23503"))
        {
            return ExpenseRules.CategoryNotFound(); // the category was deleted meanwhile (plan R3)
        }

        return await ExpenseScreen.RowAsync(db, expense, cancellationToken).ConfigureAwait(false);
    }
}
