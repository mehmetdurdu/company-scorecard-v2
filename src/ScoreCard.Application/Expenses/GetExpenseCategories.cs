using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>
/// One category in the "Kategoriler" window (S-6): how many expenses use it — 0 means it may be deleted (Requirement 7).
/// <see cref="Version"/> is sent back with a rename or a delete (plan R5).
/// </summary>
public sealed record ExpenseCategoryDto(Guid Id, uint Version, string Name, int Usage);

/// <summary>The window: the categories in Turkish name order, and the organization's limit (50).</summary>
public sealed record ExpenseCategoriesDto(IReadOnlyList<ExpenseCategoryDto> Categories, int Max);

/// <summary>The organization's expense categories with their usage (spec 0007, Requirement 7).</summary>
public sealed record GetExpenseCategories : IQuery<Result<ExpenseCategoriesDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Readers;
}

public sealed class GetExpenseCategoriesHandler(IAppDbContext db) : IQueryHandler<GetExpenseCategories, Result<ExpenseCategoriesDto>>
{
    public async ValueTask<Result<ExpenseCategoriesDto>> Handle(GetExpenseCategories query, CancellationToken cancellationToken) =>
        await CategoryScreen.LoadAsync(db, cancellationToken).ConfigureAwait(false);
}

/// <summary>Builds the categories window; the category commands answer with it.</summary>
internal static class CategoryScreen
{
    public static async Task<ExpenseCategoriesDto> LoadAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        var categories = await db.ExpenseCategories.AsNoTracking()
            .Select(c => new ExpenseCategoryDto(c.Id, c.Version, c.Name, db.Expenses.Count(e => e.CategoryId == c.Id)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new ExpenseCategoriesDto([.. categories.OrderBy(c => c.Name, ExpenseNames.Comparer)], CategoryRules.MaxCount);
    }

    /// <summary>Whether another category of the organization has the same name under the Turkish rule.</summary>
    public static async Task<bool> NameTakenAsync(IAppDbContext db, string name, Guid? except, CancellationToken cancellationToken)
    {
        var key = CategoryRules.Key(name);
        return await db.ExpenseCategories.AsNoTracking()
            .AnyAsync(c => c.NameKey == key && c.Id != except, cancellationToken)
            .ConfigureAwait(false);
    }
}
