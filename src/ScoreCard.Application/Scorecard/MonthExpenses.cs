using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Expenses;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Scorecard;

namespace ScoreCard.Application.Scorecard;

/// <summary>One category of the scorecard's expense breakdown (spec 0007, Requirement 9): amount, share, "&lt;%1".</summary>
public sealed record ExpenseShareDto(string Category, decimal Amount, long Percent, bool BelowOne);

/// <summary>A month's expenses: the total, the count and the breakdown by category.</summary>
public sealed record MonthExpenseTotals(decimal Total, int Count, IReadOnlyList<ExpenseShareDto> Breakdown);

/// <summary>
/// The expenses of a month (spec 0007, Requirements 8, 9): those dated in it, in the organization's calendar — the
/// previous month's last day and the next month do not count. Tenant-filtered like every set. The breakdown runs by
/// amount, largest first, then by name (Turkish order); its total is the card's expense (G1).
/// </summary>
public static class MonthExpenses
{
    public static async Task<MonthExpenseTotals> OfAsync(IAppDbContext db, Period month, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var first = month.FirstDay;
        var last = month.LastDay;
        var groups = await db.Expenses.AsNoTracking()
            .Where(e => e.Date >= first && e.Date <= last)
            .GroupBy(e => e.CategoryId)
            .Select(g => new { CategoryId = g.Key, Amount = g.Sum(e => e.Amount), Count = g.Count() })
            .Join(db.ExpenseCategories.AsNoTracking(), g => g.CategoryId, c => c.Id, (g, c) => new { c.Name, g.Amount, g.Count })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var total = groups.Sum(g => g.Amount);
        var breakdown = groups
            .OrderByDescending(g => g.Amount)
            .ThenBy(g => g.Name, ExpenseNames.Comparer)
            .Select(g =>
            {
                var share = ExpenseShare.Of(g.Amount, total);
                return new ExpenseShareDto(g.Name, g.Amount, share.Percent, share.BelowOne);
            })
            .ToList();
        return new MonthExpenseTotals(total, groups.Sum(g => g.Count), breakdown);
    }
}
