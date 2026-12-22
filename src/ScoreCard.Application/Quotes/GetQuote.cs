using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Jobs;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>The job a won quote became (spec 0003, Requirement 11).</summary>
public sealed record QuoteJobDto(Guid Id, string Number, string Address);

public sealed record QuoteRevisionDto(string Label, decimal Amount, string? ScopeNote, DateOnly CreatedOn, string CreatedBy);

/// <summary>
/// The selected quote's panel (S-1, S-7…S-10). <see cref="Version"/> is sent back with every write
/// (Requirement 8); <see cref="CanEdit"/> hides the actions the caller may not take (S-10).
/// <see cref="Job"/> is the job a won quote became; <see cref="CanOpenJob"/> shows "İş aç" (spec 0003, Requirement 11).
/// </summary>
public sealed record QuoteDetailDto(
    Guid Id,
    string Number,
    string Title,
    Guid CustomerId,
    string CustomerTitle,
    Guid OwnerUserId,
    string OwnerName,
    DateOnly ValidUntil,
    bool Expired,
    QuoteStatus Status,
    LossReason? LossReason,
    decimal CurrentAmount,
    string CurrentRevision,
    uint Version,
    bool CanEdit,
    bool CanReassign,
    IReadOnlyList<QuoteRevisionDto> Revisions,
    QuoteJobDto? Job,
    bool CanOpenJob);

/// <summary>One quote with its revision chain. Another organization's id is "not found" (Requirement 11).</summary>
public sealed record GetQuote(Guid Id) : IQuery<Result<QuoteDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Readers;
}

public sealed class GetQuoteHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : IQueryHandler<GetQuote, Result<QuoteDetailDto>>
{
    public async ValueTask<Result<QuoteDetailDto>> Handle(GetQuote query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var detail = await QuoteDetails.LoadAsync(db, currentUser, query.Id, now.Today, cancellationToken).ConfigureAwait(false);
        return detail is null ? Error.NotFound() : detail;
    }
}

internal static class QuoteDetails
{
    public static async Task<QuoteDetailDto?> LoadAsync(
        IAppDbContext db, ICurrentUser user, Guid quoteId, DateOnly today, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.AsNoTracking().Include(q => q.Revisions)
            .SingleOrDefaultAsync(q => q.Id == quoteId, cancellationToken)
            .ConfigureAwait(false);
        if (quote is null)
        {
            return null;
        }

        var customerTitle = await db.Customers.AsNoTracking()
            .Where(c => c.Id == quote.CustomerId)
            .Select(c => c.Title)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        var userIds = quote.Revisions.Select(r => r.CreatedBy).Append(quote.OwnerUserId).Distinct().ToList();
        var names = await db.TenantUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken)
            .ConfigureAwait(false);
        var job = await db.Jobs.AsNoTracking()
            .Where(j => j.SourceQuoteId == quote.Id)
            .Select(j => new { j.Id, j.Number, j.Sequence })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var last = quote.Revisions.MaxBy(r => r.Number)!;
        var editable = QuoteAccess.CanEdit(user, quote) && quote.Status.IsOpen();
        return new QuoteDetailDto(
            quote.Id,
            quote.Number,
            quote.Title,
            quote.CustomerId,
            customerTitle,
            quote.OwnerUserId,
            names.GetValueOrDefault(quote.OwnerUserId, string.Empty),
            quote.ValidUntil,
            quote.IsExpired(today),
            quote.Status,
            quote.LossReason,
            last.Amount.Amount,
            last.Label,
            quote.Version,
            editable,
            user.Role == Role.Owner && quote.Status.IsOpen(),
            [.. quote.Revisions.OrderBy(r => r.Number).Select(r => new QuoteRevisionDto(
                r.Label, r.Amount.Amount, r.ScopeNote, r.CreatedOn, names.GetValueOrDefault(r.CreatedBy, string.Empty)))],
            job is null ? null : new QuoteJobDto(job.Id, job.Number, new JobNumber(job.Sequence).ToAddress()),
            job is null && quote.Status == QuoteStatus.Won && JobAccess.CanWrite(user));
    }
}
