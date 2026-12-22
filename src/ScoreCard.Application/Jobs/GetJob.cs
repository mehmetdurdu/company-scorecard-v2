using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// The selected job's panel (S-1, S-7, S-9, S-10). <see cref="Version"/> is sent back with every write
/// (Requirement 9); <see cref="CanEdit"/> hides the actions the caller may not take (S-10). No job has a
/// revenue plan in this slice (Requirement 7): <see cref="HasRevenuePlan"/> is always false.
/// </summary>
public sealed record JobDetailDto(
    Guid Id,
    string Number,
    string Address,
    string Title,
    Guid CustomerId,
    string CustomerTitle,
    decimal ContractAmount,
    DateOnly StartDate,
    JobStatus Status,
    Guid? SourceQuoteId,
    string? SourceQuoteNumber,
    string OpenedBy,
    DateTimeOffset OpenedAt,
    DateOnly? ClosedOn,
    string? ClosedBy,
    string? CancelNote,
    bool HasRevenuePlan,
    uint Version,
    bool CanEdit);

/// <summary>One job. Another organization's id is "not found" (Requirement 13).</summary>
public sealed record GetJob(Guid Id) : IQuery<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.Readers;
}

public sealed class GetJobHandler(IAppDbContext db, ICurrentUser currentUser) : IQueryHandler<GetJob, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(GetJob query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var detail = await JobDetails.LoadAsync(db, currentUser, query.Id, cancellationToken).ConfigureAwait(false);
        return detail is null ? Error.NotFound() : detail;
    }
}

internal static class JobDetails
{
    public static async Task<JobDetailDto?> LoadAsync(IAppDbContext db, ICurrentUser user, Guid jobId, CancellationToken cancellationToken)
    {
        var job = await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.Id == jobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            return null;
        }

        var customerTitle = await db.Customers.AsNoTracking()
            .Where(c => c.Id == job.CustomerId)
            .Select(c => c.Title)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        var sourceQuoteNumber = job.SourceQuoteId is { } quoteId
            ? await db.Quotes.AsNoTracking().Where(q => q.Id == quoteId).Select(q => q.Number).SingleAsync(cancellationToken).ConfigureAwait(false)
            : null;
        var userIds = new[] { job.CreatedBy, job.ClosedBy ?? job.CreatedBy }.Distinct().ToList();
        var names = await db.TenantUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken)
            .ConfigureAwait(false);
        return new JobDetailDto(
            job.Id,
            job.Number,
            job.JobNumber.ToAddress(),
            job.Title,
            job.CustomerId,
            customerTitle,
            job.ContractAmount.Amount,
            job.StartDate,
            job.Status,
            job.SourceQuoteId,
            sourceQuoteNumber,
            names.GetValueOrDefault(job.CreatedBy, string.Empty),
            job.CreatedAt,
            job.ClosedOn,
            job.ClosedBy is { } closer ? names.GetValueOrDefault(closer, string.Empty) : null,
            job.CancelNote,
            HasRevenuePlan: false,
            job.Version,
            JobAccess.CanWrite(user) && !job.Status.IsFinal());
    }
}
