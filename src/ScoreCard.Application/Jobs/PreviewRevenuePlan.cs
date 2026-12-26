using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// The editor's live view (spec 0004, Requirements 2–3; plan R1): writes nothing. With no <see cref="Lines"/> it
/// makes the template's lines ("Satırları oluştur"); with lines it judges them. Either way the total and its
/// difference from the contract amount come from here, not from the client (AD-6). The job is found before anything
/// in the body is read, so another organization's job is "not found" (L-1). Once lines are collected (spec 0005,
/// Requirement 6) a template makes the pending lines for what is left; the collected lines stay in the editor.
/// </summary>
public sealed record PreviewRevenuePlan(
    Guid JobId, string? Template, int? Installments, string? FirstPeriod, IReadOnlyList<RevenuePlanLineInput>? Lines)
    : IQuery<Result<RevenuePlanPreviewDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.PlanWriters;
}

public sealed class PreviewRevenuePlanHandler(IAppDbContext db)
    : IQueryHandler<PreviewRevenuePlan, Result<RevenuePlanPreviewDto>>
{
    public async ValueTask<Result<RevenuePlanPreviewDto>> Handle(PreviewRevenuePlan query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var job = await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.Id == query.JobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            return Error.NotFound();
        }

        if (job.Status.IsFinal())
        {
            return Job.Closed();
        }

        var collected = await db.RevenueLines.AsNoTracking()
            .Where(l => l.JobId == job.Id && l.Status == RevenueLineStatus.Collected)
            .SumAsync(l => l.Amount, cancellationToken)
            .ConfigureAwait(false);
        var remaining = job.ContractAmount.Amount - collected;
        if (query.Lines is null)
        {
            return Generate(job, query, collected, remaining);
        }

        var inputs = RevenuePlanInput.Lines(query.Lines)!;
        var checkedLines = Allocation.CheckLines(inputs, job.ContractAmount, job.StartDate);
        var readable = inputs.Where(l => l.Amount is not null).Sum(l => l.Amount!.Value);
        var difference = readable - job.ContractAmount.Amount;
        var lineErrors = checkedLines.Error is { Code: not "revenue-plan/total-mismatch" } error
            ? error.FieldErrors ?? new Dictionary<string, string[]>(StringComparer.Ordinal)
            : new Dictionary<string, string[]>(StringComparer.Ordinal);
        var lines = inputs
            .Where(l => l.Period is not null && l.Amount is not null)
            .Select(l => new PlanLineDto(l.Period!.Value.ToString(), l.Amount!.Value))
            .ToList();
        return new RevenuePlanPreviewDto(
            lines,
            readable,
            difference,
            checkedLines.IsSuccess,
            Allocation.TotalMismatch(readable, job.ContractAmount)?.FieldErrors?["total"][0],
            lineErrors,
            remaining);
    }

    private static Result<RevenuePlanPreviewDto> Generate(Job job, PreviewRevenuePlan query, decimal collected, decimal remaining)
    {
        var template = RevenuePlanInput.Template(query.Template);
        var first = RevenuePlanInput.FirstPeriod(query.FirstPeriod);
        if (Job.Merge(new[] { template.Error, first.Error }.OfType<Error>().ToList()) is { } invalid)
        {
            return invalid;
        }

        if (template.Value is not { } chosen)
        {
            return Error.Validation("template", "Dağıtım şablonu seçin.");
        }

        var made = Allocation.FromTemplate(chosen, remaining, query.Installments, first.Value, job.StartDate);
        if (!made.IsSuccess)
        {
            return made.Error!;
        }

        var total = collected + Allocation.Sum(made.Value);
        return new RevenuePlanPreviewDto(
            made.Value.Select(RevenuePlanInput.ToDto).ToList(),
            total,
            total - job.ContractAmount.Amount,
            Equal: true,
            Message: null,
            new Dictionary<string, string[]>(StringComparer.Ordinal),
            remaining);
    }
}
