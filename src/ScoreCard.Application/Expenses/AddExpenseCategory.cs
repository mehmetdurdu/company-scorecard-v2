using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// "Kategori ekle" (spec 0007, Requirement 7; G4): the name rule (→ 400), the limit of 50 (→ 422), the same name under
/// the Turkish rule (→ 400 "Bu adla bir kategori zaten var"), then the category and its <c>expense-category.added</c>
/// event in one save. Two adds at once: the unique index refuses the second same name, the trigger the 51st (plan R4).
/// </summary>
public sealed record AddExpenseCategory(string? Name) : ICommand<Result<ExpenseCategoriesDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Writers;
}

public sealed class AddExpenseCategoryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : ICommandHandler<AddExpenseCategory, Result<ExpenseCategoriesDto>>
{
    public async ValueTask<Result<ExpenseCategoriesDto>> Handle(AddExpenseCategory command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (CategoryRules.Check(command.Name) is { } invalid)
        {
            return invalid;
        }

        if (await db.ExpenseCategories.CountAsync(cancellationToken).ConfigureAwait(false) >= CategoryRules.MaxCount)
        {
            return CategoryRules.LimitReached();
        }

        var name = CategoryRules.Name(command.Name);
        if (await CategoryScreen.NameTakenAsync(db, name, null, cancellationToken).ConfigureAwait(false))
        {
            return CategoryRules.Duplicate();
        }

        var now = clock.GetUtcNow();
        var category = ExpenseCategory.Create(Guid.CreateVersion7(), currentUser.TenantId, name, now);
        db.ExpenseCategories.Add(category);
        db.EventLog.Add(ExpenseEvents.OfCategory(category, ExpenseEvents.CategoryAdded, null, category.Name, currentUser.UserId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ExpenseAccess.Is(ex, "23505"))
        {
            return CategoryRules.Duplicate(); // the same name was added meanwhile
        }
        catch (DbUpdateException ex) when (ExpenseAccess.Is(ex, ExpenseAccess.CategoryLimitSqlState))
        {
            return CategoryRules.LimitReached(); // the 50th was added meanwhile
        }

        return await CategoryScreen.LoadAsync(db, cancellationToken).ConfigureAwait(false);
    }
}
