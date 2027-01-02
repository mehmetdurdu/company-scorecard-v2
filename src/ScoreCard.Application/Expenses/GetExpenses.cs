using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Expenses;

/// <summary>One expense row (S-1). <see cref="Version"/> is sent back with an edit or a delete (Requirement 12).</summary>
public sealed record ExpenseRowDto(
    Guid Id, uint Version, DateOnly Date, Guid CategoryId, string CategoryName, string Description, decimal Amount);

/// <summary>A category the filter and the form offer.</summary>
public sealed record ExpenseCategoryChoiceDto(Guid Id, string Name);

/// <summary>
/// The expenses screen (S-1): one month's expenses, newest first, with the month's total and count (AD-6: never added up
/// by the client), the organization's today (the form's default date, the date's upper bound) and the month window the
/// month picker walks: <see cref="EarliestMonth"/> … <see cref="CurrentMonth"/> (G5).
/// </summary>
public sealed record ExpensesDto(
    string Month,
    Guid? CategoryId,
    DateOnly Today,
    string EarliestMonth,
    string CurrentMonth,
    IReadOnlyList<ExpenseCategoryChoiceDto> Categories,
    IReadOnlyList<ExpenseRowDto> Rows,
    decimal Total,
    int Count);

/// <summary>
/// A month's expenses (spec 0007, Requirements 1, 2). No month = the current one (organization time zone); a month
/// outside January 2000 … the current one, or one that is not <c>YYYY-MM</c> → 422. A category filter that is not one of
/// the organization's categories → 404 (plan M-1).
/// </summary>
public sealed record GetExpenses(string? Month, Guid? CategoryId) : IQuery<Result<ExpensesDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => ExpenseAccess.Readers;
}

public sealed class GetExpensesHandler(IAppDbContext db, IOrganizationClock clock) : IQueryHandler<GetExpenses, Result<ExpensesDto>>
{
    public async ValueTask<Result<ExpensesDto>> Handle(GetExpenses query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var current = Period.From(now.Today);
        Period month;
        if (query.Month is null)
        {
            month = current;
        }
        else if (Period.TryParse(query.Month) is { } parsed && parsed >= Period.Earliest && parsed <= current)
        {
            month = parsed;
        }
        else
        {
            return Error.BusinessRule("expense/month-out-of-window", "Ay, Ocak 2000 ile içinde bulunulan ay arasında olmalı.");
        }

        var categories = await ExpenseScreen.CategoriesAsync(db, cancellationToken).ConfigureAwait(false);
        if (query.CategoryId is { } filter && categories.All(c => c.Id != filter))
        {
            return ExpenseAccess.CategoryNotFound();
        }

        var rows = await ExpenseScreen.RowsAsync(db, month, query.CategoryId, cancellationToken).ConfigureAwait(false);
        return new ExpensesDto(
            month.ToString(), query.CategoryId, now.Today, Period.Earliest.ToString(), current.ToString(), categories, rows,
            rows.Sum(r => r.Amount), rows.Count);
    }
}

/// <summary>What the expense queries and commands share: the categories, the rows and one row.</summary>
internal static class ExpenseScreen
{
    public static async Task<IReadOnlyList<ExpenseCategoryChoiceDto>> CategoriesAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        var categories = await db.ExpenseCategories.AsNoTracking()
            .Select(c => new ExpenseCategoryChoiceDto(c.Id, c.Name))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. categories.OrderBy(c => c.Name, ExpenseNames.Comparer)];
    }

    /// <summary>
    /// The month's rows, newest date first; on the same date the last added first, then the id (0006 A-1: a tie on the
    /// time keeps one order).
    /// </summary>
    public static async Task<IReadOnlyList<ExpenseRowDto>> RowsAsync(
        IAppDbContext db, Period month, Guid? categoryId, CancellationToken cancellationToken)
    {
        var first = month.FirstDay;
        var last = month.LastDay;
        var expenses = db.Expenses.AsNoTracking().Where(e => e.Date >= first && e.Date <= last);
        if (categoryId is { } filter)
        {
            expenses = expenses.Where(e => e.CategoryId == filter);
        }

        return await expenses
            .Join(db.ExpenseCategories.AsNoTracking(), e => e.CategoryId, c => c.Id, (e, c) => new { Expense = e, Category = c.Name })
            .OrderByDescending(x => x.Expense.Date).ThenByDescending(x => x.Expense.CreatedAt).ThenByDescending(x => x.Expense.Id)
            .Select(x => new ExpenseRowDto(
                x.Expense.Id, x.Expense.Version, x.Expense.Date, x.Expense.CategoryId, x.Category, x.Expense.Description, x.Expense.Amount))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<ExpenseRowDto> RowAsync(IAppDbContext db, Expense expense, CancellationToken cancellationToken)
    {
        var name = await db.ExpenseCategories.AsNoTracking()
            .Where(c => c.Id == expense.CategoryId)
            .Select(c => c.Name)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        return new ExpenseRowDto(
            expense.Id, expense.Version, expense.Date, expense.CategoryId, name, expense.Description, expense.Amount);
    }

    /// <summary>The names of the categories <paramref name="ids"/>, for the event's values.</summary>
    public static async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.ExpenseCategories.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken)
            .ConfigureAwait(false);

    /// <summary>Whether <paramref name="categoryId"/> is one of the organization's categories (tenant-filtered).</summary>
    public static async Task<bool> CategoryExistsAsync(IAppDbContext db, Guid? categoryId, CancellationToken cancellationToken) =>
        categoryId is { } id
        && await db.ExpenseCategories.AsNoTracking().AnyAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false);
}

/// <summary>Category names in the order a Turkish reader expects (spec 0007, G1: "eşitse ada göre").</summary>
public static class ExpenseNames
{
    public static StringComparer Comparer { get; } =
        StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: false);
}
