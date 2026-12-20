using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Scorecard;

/// <summary>
/// One hero card. Value is null while the chain has no data (S-2, "Henüz veri yok"). For the open
/// pipeline card Value is the open total and Count / SubCount the open and in-revision quotes (S-12).
/// </summary>
public sealed record HeroCardDto(string Key, decimal? Value, int? Count = null, int? SubCount = null);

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

public sealed class GetScorecardHandler(IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock)
    : IQueryHandler<GetScorecard, Result<ScorecardDto>>
{
    public static IReadOnlyList<string> HeroCardKeys { get; } =
        ["target-vs-actual", "open-pipeline", "month-income-minus-expense", "overdue-collections"];

    public async ValueTask<Result<ScorecardDto>> Handle(GetScorecard query, CancellationToken cancellationToken)
    {
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        // Open pipeline (Requirement 13): last revision amount of every open quote; tenant-filtered.
        var open = await db.Quotes.AsNoTracking()
            .Where(q => q.Status == QuoteStatus.Draft || q.Status == QuoteStatus.Sent || q.Status == QuoteStatus.InRevision)
            .Select(q => new { q.Status, Amount = q.Revisions.OrderByDescending(r => r.Number).Select(r => r.Amount).First() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var pipeline = open.Count == 0
            ? new HeroCardDto("open-pipeline", null)
            : new HeroCardDto("open-pipeline", open.Sum(o => o.Amount.Amount), open.Count, open.Count(o => o.Status == QuoteStatus.InRevision));

        return new ScorecardDto(
            now.OrganizationName,
            currentUser.DisplayName,
            currentUser.Role,
            now.Quarter.ToString(),
            now.Month,
            [.. HeroCardKeys.Select(k => k == pipeline.Key ? pipeline : new HeroCardDto(k, null))]);
    }
}
