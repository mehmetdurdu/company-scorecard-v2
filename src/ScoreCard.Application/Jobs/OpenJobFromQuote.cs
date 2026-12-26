using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// "İş aç" on a won quote (Requirement 1): the job takes the quote's customer and its last revision's
/// amount — never what a request says (AC-2). <see cref="Title"/> null keeps the quote's title. A
/// quote becomes one job at most, even under concurrent requests (BR-3, AC-3; plan R1).
/// </summary>
public sealed record OpenJobFromQuote(Guid QuoteId, string? Title, DateOnly? StartDate)
    : ICommand<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.Writers;
}

public sealed class OpenJobFromQuoteHandler(
    IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock, IJobNumberAllocator numbers)
    : ICommandHandler<OpenJobFromQuote, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(OpenJobFromQuote command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        var quote = now is null
            ? null
            : await db.Quotes.AsNoTracking().Include(q => q.Revisions)
                .SingleOrDefaultAsync(q => q.Id == command.QuoteId, cancellationToken)
                .ConfigureAwait(false);
        if (quote is null)
        {
            return Error.NotFound(); // another organization's quote too: its existence never leaks
        }

        if (await ExistingJobOfAsync(quote.Id, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            return JobAccess.AlreadyConverted(existing);
        }

        // Validated first, numbered last: an invalid request burns no number.
        var draft = Job.FromQuote(Guid.CreateVersion7(), new JobNumber(1), quote, command.Title, command.StartDate, now!.Today, now.Now, currentUser.UserId);
        if (!draft.IsSuccess)
        {
            return draft.Error!;
        }

        var number = await numbers.NextAsync(cancellationToken).ConfigureAwait(false);
        var job = Job.FromQuote(draft.Value.Id, number, quote, command.Title, command.StartDate, now.Today, now.Now, currentUser.UserId).Value;
        db.Jobs.Add(job);
        db.EventLog.Add(JobEvents.Of(job, "job.opened", currentUser, now.Now, new
        {
            number = job.Number,
            sourceQuote = quote.Number,
            customer = job.CustomerId,
            amount = job.ContractAmount.Amount,
            startDate = job.StartDate,
        }));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is System.Data.Common.DbException { SqlState: "23505" })
        {
            // Another request turned the quote into a job in the meantime (one-job-per-quote index): same answer as above.
            if (await ExistingJobOfAsync(quote.Id, CancellationToken.None).ConfigureAwait(false) is { } raced)
            {
                return JobAccess.AlreadyConverted(raced);
            }

            throw;
        }

        return (await JobDetails.LoadAsync(db, currentUser, job.Id, now!.Today, cancellationToken).ConfigureAwait(false))!;
    }

    private Task<string?> ExistingJobOfAsync(Guid quoteId, CancellationToken cancellationToken) =>
        db.Jobs.AsNoTracking().Where(j => j.SourceQuoteId == quoteId).Select(j => j.Number).FirstOrDefaultAsync(cancellationToken);
}
