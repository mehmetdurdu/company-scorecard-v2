using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>Tamamlandı · İptal et (+ optional note) on an AKTİF job (Requirement 5).</summary>
public sealed record TransitionJob(Guid JobId, uint Version, JobAction Action, string? Note)
    : ICommand<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.Writers;
}

internal sealed class TransitionJobValidator : AbstractValidator<TransitionJob>
{
    public TransitionJobValidator()
    {
        RuleFor(x => x.Action).IsInEnum().WithMessage("Bilinmeyen işlem.");
    }
}

public sealed class TransitionJobHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<TransitionJob, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(TransitionJob command, CancellationToken cancellationToken)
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

        if (JobAccess.CheckVersion(job, command.Version) is { } stale)
        {
            return stale;
        }

        var from = job.Apply(command.Action, command.Note, now!.Today, now.Now, currentUser.UserId);
        if (!from.IsSuccess)
        {
            return from.Error!;
        }

        db.EventLog.Add(JobEvents.Of(job, "job.status-changed", currentUser, now.Now, new
        {
            from = from.Value.ToString(),
            to = job.Status.ToString(),
            note = job.CancelNote,
        }));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return JobAccess.StaleVersion(); // changed between our read and our write
        }

        return (await JobDetails.LoadAsync(db, currentUser, job.Id, now!.Today, cancellationToken).ConfigureAwait(false))!;
    }
}
