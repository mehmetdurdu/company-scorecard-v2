using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// "Planı kaydet" (spec 0004, Requirements 1, 3, 5, 6, 8–10): sets or replaces the job's whole plan, based on the job's
/// version. Order: the job (another organization's → not found, L-1), a final job (→ "İş sonuçlanmış", even when the
/// version is old — Requirement 8), the version (→ "siz bakarken değişti"), then the plan rules. The old lines are
/// removed, the new ones added, the job row and the event lines written in one save: all or nothing. Spec 0005,
/// Requirement 6: collected lines are kept — they must come back unchanged, by id — and only move to their new place.
/// </summary>
public sealed record SaveRevenuePlan(
    Guid JobId,
    uint Version,
    string? Template,
    int? Installments,
    string? FirstPeriod,
    IReadOnlyList<RevenuePlanLineInput>? Lines) : ICommand<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.PlanWriters;
}

public sealed class SaveRevenuePlanHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<SaveRevenuePlan, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(SaveRevenuePlan command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        var job = now is null
            ? null
            : await db.Jobs.SingleOrDefaultAsync(j => j.Id == command.JobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            return Error.NotFound();
        }

        if (job.Status.IsFinal())
        {
            return Job.Closed();
        }

        if (JobAccess.CheckVersion(job, command.Version) is { } stale)
        {
            return stale;
        }

        var template = RevenuePlanInput.Template(command.Template);
        var first = RevenuePlanInput.FirstPeriod(command.FirstPeriod);
        if (Job.Merge(new[] { template.Error, first.Error }.OfType<Error>().ToList()) is { } invalid)
        {
            return invalid;
        }

        var stored = await db.RevenueLines
            .Where(l => l.JobId == job.Id)
            .OrderBy(l => l.Position)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var before = stored.Select(l => l.ToPlanLine()).ToList();
        var collected = stored.Where(l => l.IsCollected).ToDictionary(l => l.Id);
        var change = job.SetRevenuePlan(
            template.Value, command.Installments, first.Value, RevenuePlanInput.Lines(command.Lines), before, now!.Today,
            now.Now, currentUser.UserId, collected.Values.Select(l => l.ToCollectedLine()).ToList());
        if (!change.IsSuccess)
        {
            return change.Error!;
        }

        var plan = change.Value;
        db.RevenueLines.RemoveRange(stored.Where(l => !l.IsCollected));
        for (var i = 0; i < plan.Lines.Count; i++)
        {
            if (plan.IdAt(i) is { } id)
            {
                collected[id].MoveTo(i);
            }
            else
            {
                db.RevenueLines.Add(RevenueLine.Pending(job, plan.Lines[i], i));
            }
        }

        db.EventLog.Add(JobEvents.Of(job, plan.IsFirst ? "job.revenue-plan-set" : "job.revenue-plan-changed", currentUser, now.Now, new
        {
            template = plan.Template.ToString(),
            installments = job.RevenuePlanInstallments,
            lineCount = plan.Lines.Count,
            before = before.Select(l => new { period = l.Period.ToString(), amount = l.Amount }),
            after = plan.Lines.Select(l => new { period = l.Period.ToString(), amount = l.Amount }),
            pastPeriodCorrection = plan.IsPastPeriodCorrection,
        }));
        if (plan.IsPastPeriodCorrection)
        {
            // BR-12, G3: written once more, on its own, with the periods it touched.
            db.EventLog.Add(JobEvents.Of(job, "job.past-period-correction", currentUser, now.Now, new
            {
                periods = plan.PastPeriodsTouched.Select(p => p.ToString()),
            }));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return JobAccess.StaleVersion(); // changed between our read and our write (B-22: the message, if it closed)
        }

        return (await JobDetails.LoadAsync(db, currentUser, job.Id, now.Today, cancellationToken).ConfigureAwait(false))!;
    }
}
