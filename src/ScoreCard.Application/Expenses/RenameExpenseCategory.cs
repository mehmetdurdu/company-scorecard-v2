using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// "Yeniden adlandır" (spec 0007, Requirement 7; G4). Order (A-7): the category (another organization's → 404), the
/// version (→ 409 "Kategori siz bakarken değişti", plan R5), the name rule and the same name (→ 400), then the write
/// and its <c>expense-category.renamed</c> event {oldName, newName}. The same name again changes nothing. The new name
/// shows on the category's past expenses too: they hold its id.
/// </summary>
public sealed record RenameExpenseCategory(Guid Id, uint Version, string? Name) : ICommand<Result<ExpenseCategoriesDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Writers;
}

public sealed class RenameExpenseCategoryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<RenameExpenseCategory, Result<ExpenseCategoriesDto>>
{
    public async ValueTask<Result<ExpenseCategoriesDto>> Handle(RenameExpenseCategory command, CancellationToken cancellationToken)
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

        if (CategoryRules.Check(command.Name) is { } invalid)
        {
            return invalid;
        }

        if (await CategoryScreen.NameTakenAsync(db, CategoryRules.Name(command.Name), category.Id, cancellationToken).ConfigureAwait(false))
        {
            return CategoryRules.Duplicate();
        }

        if (category.Rename(command.Name!) is not { } rename)
        {
            return await CategoryScreen.LoadAsync(db, cancellationToken).ConfigureAwait(false);
        }

        db.EventLog.Add(ExpenseEvents.OfCategory(
            category, ExpenseEvents.CategoryRenamed, rename.OldName, rename.NewName, currentUser.UserId, clock.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExpenseAccess.CategoryStale();
        }
        catch (DbUpdateException ex) when (ExpenseAccess.Is(ex, "23505"))
        {
            return CategoryRules.Duplicate();
        }

        return await CategoryScreen.LoadAsync(db, cancellationToken).ConfigureAwait(false);
    }
}
