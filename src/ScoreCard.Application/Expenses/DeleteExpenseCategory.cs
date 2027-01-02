using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// "Sil" on a category (spec 0007, Requirements 7, 12; G4, G6). Order (A-7): the category (→ 404), the version (→ 409),
/// in use (→ 422 "Kullanılan kategori silinemez"), then the delete and its <c>expense-category.deleted</c> event. An
/// expense added to it meanwhile makes the database key refuse the delete (23503 → 422, plan R3): a category in use is
/// never deleted.
/// </summary>
public sealed record DeleteExpenseCategory(Guid Id, uint Version) : ICommand<Result<ExpenseCategoriesDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Writers;
}

public sealed class DeleteExpenseCategoryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<DeleteExpenseCategory, Result<ExpenseCategoriesDto>>
{
    public async ValueTask<Result<ExpenseCategoriesDto>> Handle(DeleteExpenseCategory command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return Error.NotFound();
        }

        if (category.Version != command.Version)
        {
            return ExpenseAccess.CategoryStale();
        }

        if (await db.Expenses.AnyAsync(e => e.CategoryId == category.Id, cancellationToken).ConfigureAwait(false))
        {
            return CategoryRules.InUse();
        }

        db.ExpenseCategories.Remove(category);
        db.EventLog.Add(ExpenseEvents.OfCategory(
            category, ExpenseEvents.CategoryDeleted, category.Name, null, currentUser.UserId, clock.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExpenseAccess.CategoryStale();
        }
        catch (DbUpdateException ex) when (ExpenseAccess.Is(ex, "23503"))
        {
            return CategoryRules.InUse(); // an expense was added to it meanwhile (plan R3)
        }

        return await CategoryScreen.LoadAsync(db, cancellationToken).ConfigureAwait(false);
    }
}
