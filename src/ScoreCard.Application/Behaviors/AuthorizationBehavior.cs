using Mediator;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;

namespace ScoreCard.Application.Behaviors;

/// <summary>Pipeline step 2: RBAC. Default deny — a request that declares no roles is refused.</summary>
public sealed class AuthorizationBehavior<TMessage, TResponse>(ICurrentUser currentUser)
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
        if (!currentUser.IsAuthenticated)
        {
            return ValueTask.FromResult(TResponse.Fail(Error.Unauthorized()));
        }

        if (!TMessage.AllowedRoles.Contains(currentUser.Role))
        {
            return ValueTask.FromResult(TResponse.Fail(Error.Forbidden()));
        }

        return next(message, cancellationToken);
    }
}
