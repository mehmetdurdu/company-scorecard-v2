using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>Changes an open quote's responsible user — Owner only (G2); Sales cannot hand its quote over.</summary>
public sealed record ReassignQuote(Guid QuoteId, uint Version, Guid OwnerUserId)
    : ICommand<Result<QuoteDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Assigners;
}

public sealed class ReassignQuoteHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<ReassignQuote, Result<QuoteDetailDto>>
{
    public async ValueTask<Result<QuoteDetailDto>> Handle(ReassignQuote command, CancellationToken cancellationToken)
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

        var owner = await ResponsibleUsers.CheckAsync(db, command.OwnerUserId, cancellationToken).ConfigureAwait(false);
        if (!owner.IsSuccess)
        {
            return owner.Error!;
        }

        var previous = quote.Reassign(owner.Value, now!.Now);
        if (!previous.IsSuccess)
        {
            return previous.Error!;
        }

        db.EventLog.Add(QuoteEvents.Of(quote, "quote.owner-changed", currentUser, now.Now, new
        {
            from = previous.Value,
            to = quote.OwnerUserId,
        }));
        return await QuoteWrites.SaveAsync(db, currentUser, quote.Id, now.Today, cancellationToken).ConfigureAwait(false);
    }
}
