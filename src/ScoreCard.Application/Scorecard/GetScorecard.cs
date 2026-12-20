using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Scorecard;

/// <summary>One hero card. Value is null while the chain has no data (S-2, "Henüz veri yok").</summary>
public sealed record HeroCardDto(string Key, string? Value);

public sealed record ScorecardDto(
    string OrganizationName,
    string UserDisplayName,
    Role Role,
    string Quarter,
    int Month,
    IReadOnlyList<HeroCardDto> HeroCards);

/// <summary>The caller's scorecard. Walking skeleton: frame and context only, every figure empty.</summary>
public sealed record GetScorecard : IQuery<Result<ScorecardDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => Roles.All;
}

public sealed class GetScorecardHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : IQueryHandler<GetScorecard, Result<ScorecardDto>>
{
    public static IReadOnlyList<string> HeroCardKeys { get; } =
        ["target-vs-actual", "open-pipeline", "month-income-minus-expense", "overdue-collections"];

    public async ValueTask<Result<ScorecardDto>> Handle(GetScorecard query, CancellationToken cancellationToken)
    {
        var organization = await db.Organizations.AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == currentUser.TenantId, cancellationToken)
            .ConfigureAwait(false);
        if (organization is null)
        {
            return Error.NotFound();
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.TimeZoneId);
        var now = clock.GetUtcNow();
        var quarter = CalendarQuarter.Today(now, zone);
        return new ScorecardDto(
            organization.Name,
            currentUser.DisplayName,
            currentUser.Role,
            quarter.ToString(),
            TimeZoneInfo.ConvertTime(now, zone).Month,
            [.. HeroCardKeys.Select(k => new HeroCardDto(k, null))]);
    }
}
