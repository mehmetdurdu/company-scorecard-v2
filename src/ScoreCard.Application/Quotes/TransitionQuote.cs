using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>Gönder · Revizyona al · Kazanıldı · Kaybedildi (+ neden) · Vazgeçildi (Requirement 5).</summary>
public sealed record TransitionQuote(Guid QuoteId, uint Version, QuoteAction Action, LossReason? LossReason)
    : ICommand<Result<QuoteDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Writers;
}

internal sealed class TransitionQuoteValidator : AbstractValidator<TransitionQuote>
{
    public TransitionQuoteValidator()
    {
        RuleFor(x => x.Action).IsInEnum().WithMessage("Bilinmeyen işlem.");
        RuleFor(x => x.LossReason).IsInEnum().When(x => x.LossReason is not null).WithMessage("Bilinmeyen kayıp nedeni.");
    }
}

public sealed class TransitionQuoteHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : ICommandHandler<TransitionQuote, Result<QuoteDetailDto>>
{
    public async ValueTask<Result<QuoteDetailDto>> Handle(TransitionQuote command, CancellationToken cancellationToken)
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

        var from = quote.Apply(command.Action, command.LossReason, now!.Today, now.Now);
        if (!from.IsSuccess)
        {
            return from.Error!;
        }

        db.EventLog.Add(QuoteEvents.Of(quote, "quote.status-changed", currentUser, now.Now, new
        {
            from = from.Value.ToString(),
            to = quote.Status.ToString(),
            lossReason = quote.LossReason?.ToString(),
        }));
        return await QuoteWrites.SaveAsync(db, currentUser, quote.Id, now.Today, cancellationToken).ConfigureAwait(false);
    }
}
