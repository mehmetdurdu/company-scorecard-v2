using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Targets;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Targets;

/// <summary>
/// "Hedefleri kaydet" (spec 0006, Requirements 2, 3, 5, 11, 14): the year's 12 month and 4 manual quarter targets at
/// once, based on the year's version (0 while it has no row). Order: the year window (→ 422), the version (→ 409
/// "Hedefler siz bakarken değişti"), the field rules (→ every field error in one answer), then the save. One
/// <c>target.changed</c> event per changed period; the row and the events in one save: all or nothing. Two first saves
/// at once: the unique index refuses the second (→ 409, plan R4).
/// </summary>
public sealed record SaveTargets(int Year, uint Version, IReadOnlyList<TargetInput>? Months, IReadOnlyList<TargetInput>? Quarters)
    : ICommand<Result<TargetsDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => TargetAccess.Writers;
}

public sealed class SaveTargetsHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<SaveTargets, Result<TargetsDto>>
{
    public async ValueTask<Result<TargetsDto>> Handle(SaveTargets command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        if (!TargetRules.IsInWindow(command.Year, now.Today))
        {
            return TargetRules.YearOutOfWindow();
        }

        var row = await db.TargetYears.SingleOrDefaultAsync(t => t.Year == command.Year, cancellationToken).ConfigureAwait(false);
        if ((row?.Version ?? 0) != command.Version)
        {
            return TargetAccess.StaleVersion();
        }

        if (TargetRules.Check(command.Months, command.Quarters) is { } invalid)
        {
            return invalid;
        }

        var isNew = row is null;
        row ??= TargetYear.Create(currentUser.TenantId, command.Year, now.Now);
        var changes = row.Apply(
            [.. command.Months!.Select(m => m.Amount)], [.. command.Quarters!.Select(q => q.Amount)], now.Now, currentUser.UserId);
        if (changes.Count > 0)
        {
            if (isNew)
            {
                db.TargetYears.Add(row);
            }

            foreach (var change in changes)
            {
                db.EventLog.Add(TargetEvents.Of(row, change, now.Today, currentUser.UserId, now.Now));
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                return TargetAccess.StaleVersion(); // saved by someone else between our read and our write
            }
            catch (DbUpdateException ex) when (ex.InnerException is System.Data.Common.DbException { SqlState: "23505" })
            {
                return TargetAccess.StaleVersion(); // two first saves of the same year: the other one won (plan R4)
            }
        }

        return await TargetScreen.LoadAsync(db, command.Year, now.Today, cancellationToken).ConfigureAwait(false);
    }
}
