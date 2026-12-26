using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>The screen's status filter (Requirement 10): Aktif (default) · Tümü · one final status.</summary>
public enum JobStatusFilter
{
    Active = 1,
    All = 2,
    Completed = 3,
    Cancelled = 4,
}

public sealed record JobListItemDto(
    Guid Id,
    string Number,
    string Address,
    string Title,
    Guid? SourceQuoteId,
    string? SourceQuoteNumber,
    string CustomerTitle,
    decimal ContractAmount,
    JobStatus Status,
    DateOnly StartDate,
    bool HasRevenuePlan);

/// <summary>The header line: all time, whatever the filter (G4).</summary>
public sealed record JobSummaryDto(decimal ActiveTotal, int Active, int Completed, int Cancelled);

/// <summary><see cref="Today"/> is the organization's today: the forms' default start date (Requirement 4).</summary>
public sealed record JobListDto(JobSummaryDto Summary, IReadOnlyList<JobListItemDto> Items, bool CanOpen, DateOnly Today);

/// <summary>
/// İş ve Gelir Planı (Requirement 10): the all-time header, and the list — AKTİF first, then the final
/// jobs; the latest opened on top in each group. No paging; never cached. Only the caller's
/// organization's jobs count (Requirement 13). No amount of a job reaches the scorecard (Requirement 7).
/// </summary>
public sealed record GetJobs(JobStatusFilter Status) : IQuery<Result<JobListDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.Readers;
}

public sealed class GetJobsHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : IQueryHandler<GetJobs, Result<JobListDto>>
{
    public async ValueTask<Result<JobListDto>> Handle(GetJobs query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!Enum.IsDefined(query.Status))
        {
            return Error.Validation("status", "Bilinmeyen durum filtresi.");
        }

        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var rows = await (
                from job in db.Jobs.AsNoTracking()
                join customer in db.Customers.AsNoTracking() on job.CustomerId equals customer.Id
                join quote in db.Quotes.AsNoTracking() on job.SourceQuoteId equals (Guid?)quote.Id into quotes
                from quote in quotes.DefaultIfEmpty()
                select new { Job = job, CustomerTitle = customer.Title, QuoteNumber = quote == null ? null : quote.Number })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Money is a value converter: summed here, in decimal, so no cent is lost (AC-9).
        var active = rows.Where(r => r.Job.Status == JobStatus.Active).ToList();
        var summary = new JobSummaryDto(
            active.Sum(r => r.Job.ContractAmount.Amount),
            active.Count,
            rows.Count(r => r.Job.Status == JobStatus.Completed),
            rows.Count(r => r.Job.Status == JobStatus.Cancelled));

        var items = rows
            .Where(r => query.Status switch
            {
                JobStatusFilter.Active => r.Job.Status == JobStatus.Active,
                JobStatusFilter.Completed => r.Job.Status == JobStatus.Completed,
                JobStatusFilter.Cancelled => r.Job.Status == JobStatus.Cancelled,
                _ => true,
            })
            .OrderBy(r => r.Job.Status.IsFinal())
            .ThenByDescending(r => r.Job.CreatedAt)
            .ThenByDescending(r => r.Job.Sequence)
            .Select(r => new JobListItemDto(
                r.Job.Id,
                r.Job.Number,
                r.Job.JobNumber.ToAddress(),
                r.Job.Title,
                r.Job.SourceQuoteId,
                r.QuoteNumber,
                r.CustomerTitle,
                r.Job.ContractAmount.Amount,
                r.Job.Status,
                r.Job.StartDate,
                r.Job.HasRevenuePlan))
            .ToList();

        return new JobListDto(summary, items, JobAccess.CanWrite(currentUser), now.Today);
    }
}
