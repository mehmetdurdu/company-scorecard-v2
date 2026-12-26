using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// "Tahsilatı kaydet" (spec 0005, Requirements 1–3, 7, 9, 10): collects one pending line, fully or partly (BR-10),
/// based on the job's version. Order (plan check round 2, M-2): the job (another organization's → not found), a
/// cancelled job (→ "İş iptal edilmiş", even on an old version — Requirement 7), the version (→ "siz bakarken değişti"),
/// the line (not this job's → not found), then the rules. A split moves the later lines down by one; the line, the
/// remainder, the job row and the event are written in one save: all or nothing.
/// </summary>
public sealed record CollectRevenueLine(Guid JobId, Guid LineId, uint Version, DateOnly? CollectedOn, decimal? Amount, string? Note)
    : ICommand<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.CollectionWriters;
}

public sealed class CollectRevenueLineHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<CollectRevenueLine, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(CollectRevenueLine command, CancellationToken cancellationToken)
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

        var lines = found.Value;
        var line = lines.SingleOrDefault(l => l.Id == command.LineId);
        if (line is null)
        {
            return Error.NotFound();
        }

        if (line.IsCollected)
        {
            return RevenueLine.AlreadyCollected();
        }

        var invalid = CollectionRules.Check(line.Amount, command.Amount, command.CollectedOn, command.Note, now!.Today)
            ?? CollectionRules.CheckRoom(lines.Count, line.Amount, command.Amount!.Value);
        if (invalid is not null)
        {
            return invalid;
        }

        var job = await db.Jobs.SingleAsync(j => j.Id == command.JobId, cancellationToken).ConfigureAwait(false);
        var lineAmount = line.Amount;
        var collected = line.Collect(command.Amount!.Value, command.CollectedOn!.Value, command.Note, line.Position + 1);
        if (!collected.IsSuccess)
        {
            return collected.Error!;
        }

        if (collected.Value is { } remainder)
        {
            foreach (var later in lines.Where(l => l.Position > line.Position))
            {
                later.MoveTo(later.Position + 1);
            }

            db.RevenueLines.Add(remainder);
        }

        job.RecordCollection(now.Now);
        db.EventLog.Add(JobEvents.Of(job, "job.revenue-line-collected", currentUser, now.Now, new
        {
            lineId = line.Id,
            period = line.Period.ToString(),
            lineAmount,
            amount = line.Amount,
            collectedOn = line.CollectedOn,
            note = line.CollectionNote,
            remainder = collected.Value is { } rest ? new { lineId = rest.Id, amount = rest.Amount } : null,
        }));

        return await CollectionLines.SaveAsync(db, currentUser, job, now.Today, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>What the collection commands share: the job and its lines, in the order the rules ask, and the save.</summary>
internal static class CollectionLines
{
    /// <summary>Null: no such job here. A failure: cancelled, or an old version. Else the job's lines, tracked.</summary>
    public static async Task<Result<List<RevenueLine>>?> FindAsync(
        IAppDbContext db, Guid jobId, uint version, CancellationToken cancellationToken)
    {
        var job = await db.Jobs.SingleOrDefaultAsync(j => j.Id == jobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            return null;
        }

        if (job.Status == JobStatus.Cancelled)
        {
            return Job.Cancelled();
        }

        if (JobAccess.CheckVersion(job, version) is { } stale)
        {
            return stale;
        }

        return await db.RevenueLines
            .Where(l => l.JobId == jobId)
            .OrderBy(l => l.Position)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<Result<JobDetailDto>> SaveAsync(
        IAppDbContext db, ICurrentUser currentUser, Job job, DateOnly today, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return JobAccess.StaleVersion(); // changed between our read and our write
        }

        return (await JobDetails.LoadAsync(db, currentUser, job.Id, today, cancellationToken).ConfigureAwait(false))!;
    }
}
