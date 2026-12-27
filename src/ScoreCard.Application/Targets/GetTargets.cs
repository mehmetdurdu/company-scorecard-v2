using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Scorecard;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Targets;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Targets;

/// <summary>
/// One month row (S-1): its target (null = none), last year's same month actual (Requirement 6, read-only) and
/// "değişti" — changed at least once after its first entry (G1).
/// </summary>
public sealed record TargetMonthDto(int Month, string Period, decimal? Target, decimal LastYearActual, bool Changed);

/// <summary>One quarter row (Requirement 4; BR-7): manual target, months' total, the quarter's target and the difference.</summary>
public sealed record TargetQuarterDto(
    int Quarter, string Period, decimal? Manual, decimal? MonthsTotal, decimal? Target, decimal? Difference, bool Changed);

/// <summary>One history entry (S-4): old → new (null = no target), who, when, past-period correction.</summary>
public sealed record TargetHistoryDto(
    Guid Id, string Period, decimal? Old, decimal? New, string Actor, DateTimeOffset At, bool PastPeriodCorrection);

/// <summary>
/// The targets screen (S-1). <see cref="Version"/> is sent back with the save (Requirement 11); 0 while the year has no
/// row. <see cref="Years"/>: the years a target may be set for. <see cref="History"/>: every period's entries, newest
/// first (Requirement 5; plan A-1).
/// </summary>
public sealed record TargetsDto(
    int Year,
    uint Version,
    IReadOnlyList<int> Years,
    IReadOnlyList<TargetMonthDto> Months,
    IReadOnlyList<TargetQuarterDto> Quarters,
    decimal? YearTarget,
    IReadOnlyList<TargetHistoryDto> History);

/// <summary>The year's targets (spec 0006, Requirement 1). No year = the current one; a year outside the window → 422.</summary>
public sealed record GetTargets(int? Year) : IQuery<Result<TargetsDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => TargetAccess.Readers;
}

public sealed class GetTargetsHandler(IAppDbContext db, IOrganizationClock clock) : IQueryHandler<GetTargets, Result<TargetsDto>>
{
    public async ValueTask<Result<TargetsDto>> Handle(GetTargets query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var year = query.Year ?? now.Today.Year;
        if (!TargetRules.IsInWindow(year, now.Today))
        {
            return TargetRules.YearOutOfWindow();
        }

        return await TargetScreen.LoadAsync(db, year, now.Today, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Builds the targets screen from the stored row, its events and last year's actuals.</summary>
internal static class TargetScreen
{
    public static async Task<TargetsDto> LoadAsync(IAppDbContext db, int year, DateOnly today, CancellationToken cancellationToken)
    {
        var row = await db.TargetYears.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Year == year, cancellationToken)
            .ConfigureAwait(false);
        var months = row?.Months ?? new decimal?[TargetRules.MonthCount];
        var manual = row?.Quarters ?? new decimal?[TargetRules.QuarterCount];
        var history = row is null ? [] : await HistoryAsync(db, row.Id, cancellationToken).ConfigureAwait(false);
        var counts = history.GroupBy(h => h.Period, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        bool Changed(TargetPeriod period) => counts.GetValueOrDefault(period.ToString()) >= 2; // G1

        var lastYear = Enumerable.Range(1, 12).Select(m => new Period(year - 1, m)).ToList();
        var actuals = await Actuals.CollectedAsync(db, lastYear, cancellationToken).ConfigureAwait(false);
        var rollup = TargetRollup.Of(months, manual);
        return new TargetsDto(
            year,
            row?.Version ?? 0,
            TargetRules.Window(today),
            [.. Enumerable.Range(1, 12).Select(m =>
            {
                var period = TargetPeriod.OfMonth(year, m);
                return new TargetMonthDto(m, period.ToString(), months[m - 1], actuals[lastYear[m - 1]], Changed(period));
            })],
            [.. rollup.Quarters.Select(q =>
            {
                var period = TargetPeriod.OfQuarter(year, q.Quarter);
                return new TargetQuarterDto(q.Quarter, period.ToString(), q.Manual, q.MonthsTotal, q.Target, q.Difference, Changed(period));
            })],
            rollup.Target,
            history);
    }

    private static async Task<IReadOnlyList<TargetHistoryDto>> HistoryAsync(IAppDbContext db, Guid rowId, CancellationToken cancellationToken)
    {
        var events = await db.EventLog.AsNoTracking()
            .Where(e => e.EntityType == TargetEvents.EntityType && e.EntityId == rowId && e.EventType == TargetEvents.Changed)
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.Id) // plan A-1: a tie on the time keeps one order
            .Select(e => new { e.Id, e.ActorUserId, e.OccurredAt, e.Data })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var actorIds = events.Select(e => e.ActorUserId).Distinct().ToList();
        var names = await db.TenantUsers
            .Where(u => actorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken)
            .ConfigureAwait(false);
        return events.Select(e =>
        {
            var data = TargetEvents.Read(e.Data);
            return new TargetHistoryDto(
                e.Id, data.Period, data.Old, data.New, names.GetValueOrDefault(e.ActorUserId, string.Empty), e.OccurredAt,
                data.PastPeriodCorrection);
        }).ToList();
    }
}
