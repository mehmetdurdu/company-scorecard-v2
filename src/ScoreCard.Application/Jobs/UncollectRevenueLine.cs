using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// "Tahsilatı geri al" (spec 0005, Requirements 4, 7, 9, 10): the line goes back to BEKLİYOR; a split line is not
/// merged back. Same order as <see cref="CollectRevenueLine"/>. Undoing a line of a past period lowers a closed month's
/// actual, so it is written once more as a past-period correction (BR-12, G3); collecting an overdue line is not one.
/// </summary>
public sealed record UncollectRevenueLine(Guid JobId, Guid LineId, uint Version)
    : ICommand<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.CollectionWriters;
}

public sealed class UncollectRevenueLineHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<UncollectRevenueLine, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(UncollectRevenueLine command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        var found = now is null
            ? null
            : await CollectionLines.FindAsync(db, command.JobId, command.Version, cancellationToken).ConfigureAwait(false);
        if (found is null)
        {
            return Error.NotFound();
        }

        if (!found.IsSuccess)
        {
            return found.Error!;
        }

        var line = found.Value.SingleOrDefault(l => l.Id == command.LineId);
        if (line is null)
        {
            return Error.NotFound();
        }

        var undone = new { collectedOn = line.CollectedOn, note = line.CollectionNote };
        if (line.UndoCollection() is { } notCollected)
        {
            return notCollected;
        }

        var job = await db.Jobs.SingleAsync(j => j.Id == command.JobId, cancellationToken).ConfigureAwait(false);
        job.RecordCollection(now!.Now);
        var pastPeriod = line.Period < Period.From(now.Today);
        db.EventLog.Add(JobEvents.Of(job, "job.revenue-line-uncollected", currentUser, now.Now, new
        {
            lineId = line.Id,
            period = line.Period.ToString(),
            amount = line.Amount,
            undone.collectedOn,
            undone.note,
            pastPeriodCorrection = pastPeriod,
        }));
        if (pastPeriod)
        {
            db.EventLog.Add(JobEvents.Of(job, "job.past-period-correction", currentUser, now.Now, new
            {
                periods = new[] { line.Period.ToString() },
            }));
        }

        return await CollectionLines.SaveAsync(db, currentUser, job, now.Today, cancellationToken).ConfigureAwait(false);
    }
}
