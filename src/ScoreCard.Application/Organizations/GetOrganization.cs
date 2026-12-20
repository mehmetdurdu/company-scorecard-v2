using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Organizations;

public sealed record OrganizationDto(Guid Id, string Name, string TimeZoneId);

/// <summary>An organization by id. Another tenant's id is "not found" — existence never leaks (AC-8).</summary>
public sealed record GetOrganization(Guid Id) : IQuery<Result<OrganizationDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => Roles.All;
}

public sealed class GetOrganizationHandler(IAppDbContext db) : IQueryHandler<GetOrganization, Result<OrganizationDto>>
{
    public async ValueTask<Result<OrganizationDto>> Handle(GetOrganization query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var organization = await db.Organizations.AsNoTracking()
            .Where(o => o.Id == query.Id)
            .Select(o => new OrganizationDto(o.Id, o.Name, o.TimeZoneId))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return organization is null ? Error.NotFound() : organization;
    }
}
