using Microsoft.EntityFrameworkCore;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Application.Abstractions;

/// <summary>"Now" and "today" for the caller's organization: today, ages and quarters follow its time zone.</summary>
public sealed record OrganizationNow(DateTimeOffset Now, DateOnly Today, int Month, CalendarQuarter Quarter, string OrganizationName);

public interface IOrganizationClock
{
    /// <summary>Null when the caller's organization does not exist (or there is no tenant).</summary>
    Task<OrganizationNow?> NowAsync(CancellationToken cancellationToken);
}

internal sealed class OrganizationClock(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IOrganizationClock
{
    public async Task<OrganizationNow?> NowAsync(CancellationToken cancellationToken)
    {
        var organization = await db.Organizations.AsNoTracking()
            .Where(o => o.Id == currentUser.TenantId)
            .Select(o => new { o.Name, o.TimeZoneId })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (organization is null)
        {
            return null;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.TimeZoneId);
        var now = clock.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var today = DateOnly.FromDateTime(local.DateTime);
        return new OrganizationNow(now, today, local.Month, CalendarQuarter.From(today), organization.Name);
    }
}
