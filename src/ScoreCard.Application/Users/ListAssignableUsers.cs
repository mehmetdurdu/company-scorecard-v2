using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Quotes;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Users;

public sealed record AssignableUserDto(Guid Id, string DisplayName, Role Role);

/// <summary>Users who can be a quote's responsible user (Owner, Sales): the "Sorumlu" filter and the Owner's picker.</summary>
public sealed record ListAssignableUsers : IQuery<Result<IReadOnlyList<AssignableUserDto>>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Readers;
}

public sealed class ListAssignableUsersHandler(IAppDbContext db)
    : IQueryHandler<ListAssignableUsers, Result<IReadOnlyList<AssignableUserDto>>>
{
    public async ValueTask<Result<IReadOnlyList<AssignableUserDto>>> Handle(ListAssignableUsers query, CancellationToken cancellationToken)
    {
        var roles = QuoteAccess.ResponsibleRoles.ToList();
        var users = await db.TenantUsers
            .Where(u => roles.Contains(u.Role))
            .OrderBy(u => u.DisplayName)
            .Select(u => new AssignableUserDto(u.Id, u.DisplayName, u.Role))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return users;
    }
}
