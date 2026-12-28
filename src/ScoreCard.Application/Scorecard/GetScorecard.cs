using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Scorecard;
using ScoreCard.Domain.Targets;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Scorecard;

/// <summary>
/// One hero card. Value is null while the chain has no data (S-2, "Henüz veri yok"). For the open
/// pipeline card Value is the open total and Count / SubCount the open and in-revision quotes (S-12).
/// Spec 0006: the target card's Value is the quarter's actual, <see cref="Target"/> its target (null = none),
/// <see cref="Percent"/> the achievement (null for a ₺0 target or none) and <see cref="MonthsTotal"/> the months' total
/// when a manual target differs from it; the overdue card's Value is the GECİKTİ total, Count the lines, SubCount the jobs.
/// Spec 0007: the income − expense card's Value is the difference, <see cref="Income"/> and <see cref="Expense"/> its two
/// sides, Count the month's expenses (0 = "Bu ay gider girilmemiş").
/// </summary>
public sealed record HeroCardDto(
    string Key,
    decimal? Value,
    int? Count = null,
    int? SubCount = null,
    decimal? Target = null,
    long? Percent = null,
    decimal? MonthsTotal = null,
    decimal? Income = null,
    decimal? Expense = null);

public sealed record ScorecardDto(
    string OrganizationName,
    string UserDisplayName,
    Role Role,
    string Quarter,
    int Month,
    IReadOnlyList<HeroCardDto> HeroCards,
    IReadOnlyList<ExpenseShareDto> ExpenseBreakdown);

/// <summary>
/// The caller's scorecard: the open pipeline (spec 0002), the quarter's target → actual and the overdue collections
/// (spec 0006, Requirements 7, 8), this month's income − expense and the expense breakdown (spec 0007, Requirements 8, 9).
/// Every card is filled; the monthly chart and the overdue list stay empty in this slice (spec 0007, Requirement 10).
/// </summary>
public sealed record GetScorecard : IQuery<Result<ScorecardDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => Roles.All;
}

public sealed class GetScorecardHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : IQueryHandler<GetScorecard, Result<ScorecardDto>>
{
    public static IReadOnlyList<string> HeroCardKeys { get; } =
        ["target-vs-actual", "open-pipeline", "month-income-minus-expense", "overdue-collections"];

    public async ValueTask<Result<ScorecardDto>> Handle(GetScorecard query, CancellationToken cancellationToken)
    {
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        // Open pipeline (Requirement 13): last revision amount of every open quote; tenant-filtered.
        var open = await db.Quotes.AsNoTracking()
            .Where(q => q.Status == QuoteStatus.Draft || q.Status == QuoteStatus.Sent || q.Status == QuoteStatus.InRevision)
            .Select(q => new { q.Status, Amount = q.Revisions.OrderByDescending(r => r.Number).Select(r => r.Amount).First() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var pipeline = open.Count == 0
            ? new HeroCardDto("open-pipeline", null)
            : new HeroCardDto("open-pipeline", open.Sum(o => o.Amount.Amount), open.Count, open.Count(o => o.Status == QuoteStatus.InRevision));

        var expenses = await MonthExpenses.OfAsync(db, Period.From(now.Today), cancellationToken).ConfigureAwait(false);
        var cards = new Dictionary<string, HeroCardDto>(StringComparer.Ordinal)
        {
            [pipeline.Key] = pipeline,
            ["target-vs-actual"] = await TargetCardAsync(now.Quarter, cancellationToken).ConfigureAwait(false),
            ["overdue-collections"] = await OverdueCardAsync(now.Today, cancellationToken).ConfigureAwait(false),
            ["month-income-minus-expense"] = await IncomeMinusExpenseCardAsync(now.Today, expenses, cancellationToken).ConfigureAwait(false),
        };
        return new ScorecardDto(
            now.OrganizationName,
            currentUser.DisplayName,
            currentUser.Role,
            now.Quarter.ToString(),
            now.Month,
            [.. HeroCardKeys.Select(k => cards.GetValueOrDefault(k) ?? new HeroCardDto(k, null))],
            expenses.Breakdown);
    }

    /// <summary>
    /// Spec 0007, Requirement 8 (S1): this month's income — the collected lines whose period is this month, counted in the
    /// line's period, a cancelled job's too (0006 G2) — minus this month's expenses (organization calendar). Always
    /// filled: ₺0 − ₺0 = ₺0 while nothing came in and nothing was spent.
    /// </summary>
    private async Task<HeroCardDto> IncomeMinusExpenseCardAsync(DateOnly today, MonthExpenseTotals expenses, CancellationToken cancellationToken)
    {
        var month = Period.From(today);
        var income = (await Actuals.CollectedAsync(db, [month], cancellationToken).ConfigureAwait(false))[month];
        return new HeroCardDto("month-income-minus-expense", income - expenses.Total, expenses.Count, Income: income, Expense: expenses.Total);
    }

    /// <summary>
    /// Requirement 7: the current calendar quarter's actual (its three periods' collected lines — AC-6) against its target
    /// (manual, else the months' total — BR-7). Always filled: Value is 0 while nothing came in.
    /// </summary>
    private async Task<HeroCardDto> TargetCardAsync(CalendarQuarter quarter, CancellationToken cancellationToken)
    {
        var row = await db.TargetYears.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Year == quarter.Year, cancellationToken)
            .ConfigureAwait(false);
        var months = row?.Months ?? new decimal?[TargetRules.MonthCount];
        var first = (quarter.Quarter - 1) * 3;
        var rollup = TargetRollup.Quarter(quarter.Quarter, months.Skip(first).Take(3).ToList(), row?.Quarters[quarter.Quarter - 1]);
        var periods = Enumerable.Range(first + 1, 3).Select(m => new Period(quarter.Year, m)).ToList();
        var actual = (await Actuals.CollectedAsync(db, periods, cancellationToken).ConfigureAwait(false)).Values.Sum();
        return new HeroCardDto(
            "target-vs-actual", actual, Target: rollup.Target, Percent: Achievement.Percent(actual, rollup.Target),
            MonthsTotal: rollup.Difference is null ? null : rollup.MonthsTotal);
    }

    /// <summary>Requirement 8: the GECİKTİ total, its lines and jobs. Always filled: 0 / 0 / 0 when nothing is late (I-1).</summary>
    private async Task<HeroCardDto> OverdueCardAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var overdue = await Actuals.OverdueAsync(db, today, cancellationToken).ConfigureAwait(false);
        return new HeroCardDto("overdue-collections", overdue.Total, overdue.Lines, overdue.Jobs);
    }
}
