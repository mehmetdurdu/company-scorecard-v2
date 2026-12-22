using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>Appends the next revision (Requirement 4), based on the quote version the caller saw (Requirement 8).</summary>
public sealed record AddRevision(Guid QuoteId, uint Version, decimal Amount, string? ScopeNote)
    : ICommand<Result<QuoteDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Writers;
}

public sealed class AddRevisionHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<AddRevision, Result<QuoteDetailDto>>
{
    public async ValueTask<Result<QuoteDetailDto>> Handle(AddRevision command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        var quote = now is null
            ? null
            : await db.Quotes.Include(q => q.Revisions)
                .SingleOrDefaultAsync(q => q.Id == command.QuoteId, cancellationToken)
                .ConfigureAwait(false);
        if (quote is null)
        {
            return Error.NotFound();
        }

        if (QuoteAccess.CheckWrite(currentUser, quote, command.Version) is { } refused)
        {
            return refused;
        }

        var amount = Money.Create(command.Amount);
        if (!amount.IsSuccess)
        {
            return amount.Error!;
        }

        var revision = quote.AddRevision(amount.Value, command.ScopeNote, now!.Today, now.Now, currentUser.UserId);
        if (!revision.IsSuccess)
        {
            return revision.Error!;
        }

        db.EventLog.Add(QuoteEvents.Of(quote, "quote.revision-added", currentUser, now.Now, new
        {
            revision = revision.Value.Label,
            amount = revision.Value.Amount.Amount,
        }));
        return await QuoteWrites.SaveAsync(db, currentUser, quote.Id, now.Today, cancellationToken).ConfigureAwait(false);
    }
}

internal static class QuoteWrites
{
    /// <summary>
    /// Saves; a concurrent change since the quote was loaded (row version, or a revision number taken
    /// meanwhile) is the same conflict as a stale request (Requirement 8).
    /// </summary>
    public static async Task<Result<QuoteDetailDto>> SaveAsync(
        IAppDbContext db, ICurrentUser user, Guid quoteId, DateOnly today, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException
                                           || ex.InnerException is System.Data.Common.DbException { SqlState: "23505" })
        {
            // The row version moved, or the (quote_id, number) unique index caught a parallel revision.
            return QuoteAccess.StaleVersion();
        }

        return (await QuoteDetails.LoadAsync(db, user, quoteId, today, cancellationToken).ConfigureAwait(false))!;
    }
}
