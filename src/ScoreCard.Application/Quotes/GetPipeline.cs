using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>Status filter of the pipeline (Requirement 9): open (default), all, or one status.</summary>
public enum PipelineStatusFilter
{
    Open = 0,
    All = 1,
    Draft = 2,
    Sent = 3,
    InRevision = 4,
    Won = 5,
    Lost = 6,
    Abandoned = 7,
}

public sealed record PipelineItemDto(
    Guid Id,
    string Number,
    string CurrentRevision,
    string Title,
    string CustomerTitle,
    decimal CurrentAmount,
    QuoteStatus Status,
    LossReason? LossReason,
    int? AgeDays,
    bool Expired,
    Guid OwnerUserId,
    string OwnerName,
    bool HasJob);

/// <summary>
/// The pipeline header and list. Every filter (status, quarter, owner) narrows the list and the open figures
/// (AC-8); won/lost and win rate follow the quarter and owner only, never the status filter, so the default
/// "Açık" view still shows the quarter's win rate (Requirement 9; review 0002 round 1, M-1).
/// Win rates are whole percentages, null when nothing was won or lost (shown as "—").
/// </summary>
public sealed record PipelineDto(
    string Quarter,
    decimal OpenTotal,
    int OpenCount,
    int InRevisionCount,
    int WonCount,
    int LostCount,
    int? WinRateByCount,
    int? WinRateByAmount,
    IReadOnlyList<PipelineItemDto> Items);

/// <summary>Teklif Hattı (Requirement 9). Never cached: freshness over speed (docs/domain.md, Pipeline).</summary>
public sealed record GetPipeline(PipelineStatusFilter Status, int? Year, int? Quarter, Guid? OwnerUserId)
    : IQuery<Result<PipelineDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Readers;
}

/// <summary>Period filter comes as a pair inside a sane range: an out-of-range year is a 400, not a 500 (review 0002 round 1, L-2).</summary>
internal sealed class GetPipelineValidator : AbstractValidator<GetPipeline>
{
    public GetPipelineValidator()
    {
        RuleFor(x => x.Year)
            .NotNull()
            .When(x => x.Quarter is not null)
            .OverridePropertyName("year")
            .WithMessage("Dönem için yıl ve çeyrek birlikte verilir.");
        RuleFor(x => x.Quarter)
            .NotNull()
            .When(x => x.Year is not null)
            .OverridePropertyName("quarter")
            .WithMessage("Dönem için yıl ve çeyrek birlikte verilir.");
        RuleFor(x => x.Year)
            .InclusiveBetween(2000, 9998)
            .When(x => x.Year is not null)
            .OverridePropertyName("year")
            .WithMessage("Yıl 2000 ile 9998 arasında olmalı.");
        RuleFor(x => x.Quarter)
            .InclusiveBetween(1, 4)
            .When(x => x.Quarter is not null)
            .OverridePropertyName("quarter")
            .WithMessage("Çeyrek 1 ile 4 arasında olmalı.");
    }
}

public sealed class GetPipelineHandler(IAppDbContext db, IOrganizationClock clock)
    : IQueryHandler<GetPipeline, Result<PipelineDto>>
{
    public async ValueTask<Result<PipelineDto>> Handle(GetPipeline query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var quarter = query is { Year: { } y, Quarter: { } q } ? new CalendarQuarter(y, q) : now.Quarter;
        var first = new DateOnly(quarter.Year, ((quarter.Quarter - 1) * 3) + 1, 1);
        var last = first.AddMonths(3).AddDays(-1);

        // Open quotes whatever the quarter; final ones closed inside the quarter (G4). ≤ 2.000/year: one query.
        var quotes = db.Quotes.AsNoTracking()
            .Where(x => x.Status == QuoteStatus.Draft || x.Status == QuoteStatus.Sent || x.Status == QuoteStatus.InRevision
                        || (x.ClosedOn >= first && x.ClosedOn <= last));
        if (query.OwnerUserId is { } ownerId)
        {
            quotes = quotes.Where(x => x.OwnerUserId == ownerId);
        }

        var rows = await quotes
            .Select(x => new
            {
                x.Id,
                x.Number,
                x.Title,
                x.CustomerId,
                x.Status,
                x.LossReason,
                x.CreatedOn,
                x.ValidUntil,
                x.UpdatedAt,
                x.OwnerUserId,
                Last = x.Revisions.OrderByDescending(r => r.Number).Select(r => new { r.Number, r.Amount }).First(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var customerIds = rows.Select(r => r.CustomerId).Distinct().ToList();
        var customers = await db.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Title, cancellationToken)
            .ConfigureAwait(false);
        var users = await db.TenantUsers.ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken).ConfigureAwait(false);

        // A won quote "awaits its job" until one is opened from it (spec 0003, Req. 11; verify round 1, L-1).
        var wonIds = rows.Where(r => r.Status == QuoteStatus.Won).Select(r => r.Id).ToList();
        var converted = (await db.Jobs.AsNoTracking()
            .Where(j => j.SourceQuoteId != null && wonIds.Contains(j.SourceQuoteId.Value))
            .Select(j => j.SourceQuoteId!.Value)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false)).ToHashSet();

        var won = rows.Where(r => r.Status == QuoteStatus.Won).ToList();
        var lost = rows.Where(r => r.Status == QuoteStatus.Lost).ToList();
        rows = [.. rows.Where(r => Matches(query.Status, r.Status))];
        var open = rows.Where(r => r.Status.IsOpen()).ToList();
        var wonAmount = won.Sum(r => r.Last.Amount.Amount);
        var decidedAmount = wonAmount + lost.Sum(r => r.Last.Amount.Amount);

        var items = rows
            .OrderBy(r => r.Status.IsOpen() ? 0 : 1)
            .ThenByDescending(r => r.UpdatedAt)
            .Select(r => new PipelineItemDto(
                r.Id,
                r.Number,
                $"R{r.Last.Number}",
                r.Title,
                customers.GetValueOrDefault(r.CustomerId, string.Empty),
                r.Last.Amount.Amount,
                r.Status,
                r.LossReason,
                r.Status.IsOpen() ? now.Today.DayNumber - r.CreatedOn.DayNumber : null,
                Quote.IsExpired(r.Status, r.ValidUntil, now.Today),
                r.OwnerUserId,
                users.GetValueOrDefault(r.OwnerUserId, string.Empty),
                converted.Contains(r.Id)))
            .ToList();

        return new PipelineDto(
            quarter.ToString(),
            open.Sum(r => r.Last.Amount.Amount),
            open.Count,
            open.Count(r => r.Status == QuoteStatus.InRevision),
            won.Count,
            lost.Count,
            Percent(won.Count, won.Count + lost.Count),
            Percent(wonAmount, decidedAmount),
            items);
    }

    private static bool Matches(PipelineStatusFilter filter, QuoteStatus status) => filter switch
    {
        PipelineStatusFilter.Open => status.IsOpen(),
        PipelineStatusFilter.All => true,
        PipelineStatusFilter.Draft => status == QuoteStatus.Draft,
        PipelineStatusFilter.Sent => status == QuoteStatus.Sent,
        PipelineStatusFilter.InRevision => status == QuoteStatus.InRevision,
        PipelineStatusFilter.Won => status == QuoteStatus.Won,
        PipelineStatusFilter.Lost => status == QuoteStatus.Lost,
        PipelineStatusFilter.Abandoned => status == QuoteStatus.Abandoned,
        _ => false,
    };

    /// <summary>Whole percent, AwayFromZero (plan R8); null when the denominator is zero.</summary>
    public static int? Percent(decimal part, decimal whole) =>
        whole == 0 ? null : (int)decimal.Round(part * 100m / whole, 0, MidpointRounding.AwayFromZero);
}
