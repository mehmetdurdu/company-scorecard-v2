using Mediator;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;

namespace ScoreCard.Application.Behaviors;

/// <summary>Pipeline step 3: tenant context. No tenant → nothing runs (the DB filter is the second line).</summary>
public sealed class TenantBehavior<TMessage, TResponse>(ICurrentUser currentUser)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage, IAuthorizedRequest
    where TResponse : IFailable<TResponse>
{
    public ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);
        return currentUser.TenantId == Guid.Empty
            ? ValueTask.FromResult(TResponse.Fail(Error.Unauthorized("auth/no-tenant")))
            : next(message, cancellationToken);
    }
}
