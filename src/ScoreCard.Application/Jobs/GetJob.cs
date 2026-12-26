using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// The selected job's panel (S-1, S-7, S-9, S-10). <see cref="Version"/> is sent back with every write
/// (Requirement 9); <see cref="CanEdit"/> hides the actions the caller may not take (S-10). The revenue plan
/// (spec 0004) comes with it: <see cref="CanEditPlan"/> is the Owner or Finance on an AKTİF job; GECİKTİ is computed
/// with the organization's today. <see cref="CanCollect"/> (spec 0005): the Owner or Finance on a planned job that is
/// not cancelled; a fully collected plan is not edited.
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
    RevenuePlanDto? RevenuePlan,
    uint Version,
    bool CanEdit,
    bool CanEditPlan,
    bool CanCollect);

/// <summary>One job. Another organization's id is "not found" (Requirement 13).</summary>
public sealed record GetJob(Guid Id) : IQuery<Result<JobDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.Readers;
}

public sealed class GetJobHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : IQueryHandler<GetJob, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(GetJob query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        var detail = now is null
            ? null
            : await JobDetails.LoadAsync(db, currentUser, query.Id, now.Today, cancellationToken).ConfigureAwait(false);
        return detail is null ? Error.NotFound() : detail;
    }
}

internal static class JobDetails
{
    public static async Task<JobDetailDto?> LoadAsync(
        IAppDbContext db, ICurrentUser user, Guid jobId, DateOnly today, CancellationToken cancellationToken)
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
        var userIds = new[] { job.CreatedBy, job.ClosedBy ?? job.CreatedBy, job.RevenuePlanUpdatedBy ?? job.CreatedBy }.Distinct().ToList();
        var names = await db.TenantUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken)
            .ConfigureAwait(false);
        var plan = job.HasRevenuePlan ? await LoadPlanAsync(db, job, names, today, cancellationToken).ConfigureAwait(false) : null;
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
            job.HasRevenuePlan,
            plan,
            job.Version,
            JobAccess.CanWrite(user) && !job.Status.IsFinal(),
            JobAccess.CanWritePlan(user) && !job.Status.IsFinal() && plan is not { Remaining: 0 }, // fully collected: no edit
            JobAccess.CanCollect(user) && job.Status != JobStatus.Cancelled && plan is not null); // spec 0005, S7
    }

    private static async Task<RevenuePlanDto> LoadPlanAsync(
        IAppDbContext db, Job job, Dictionary<Guid, string> names, DateOnly today, CancellationToken cancellationToken)
    {
        var lines = await db.RevenueLines.AsNoTracking()
            .Where(l => l.JobId == job.Id)
            .OrderBy(l => l.Position)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new RevenuePlanDto(
            job.RevenuePlanTemplate!.Value,
            job.RevenuePlanInstallments,
            job.RevenuePlanFirstPeriod?.ToString(),
            lines.Select(l => new RevenueLineDto(
                l.Period.ToString(), l.Amount, l.Status, l.IsOverdue(today), l.Id, l.CollectedOn, l.CollectionNote)).ToList(),
            lines.Sum(l => l.Amount), // decimal: no kuruş lost (AC-14)
            job.RevenuePlanUpdatedAt!.Value,
            names.GetValueOrDefault(job.RevenuePlanUpdatedBy!.Value, string.Empty),
            lines.Where(l => l.IsCollected).Sum(l => l.Amount),
            lines.Where(l => l.IsOverdue(today)).Sum(l => l.Amount),
            lines.Where(l => !l.IsCollected).Sum(l => l.Amount));
    }
}
