using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Organizations;

/// <summary>The tenant itself: its id is the tenant id (docs/domain.md, Kurum / Kiracı).</summary>
public sealed class Organization : ITenantOwned
{
    public const string DefaultTimeZoneId = "Europe/Istanbul";

    private Organization(Guid id, string name, string timeZoneId)
    {
        Id = id;
        TenantId = id;
        Name = name;
        TimeZoneId = timeZoneId;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public string TimeZoneId { get; private set; }

    /// <summary>Equal to <see cref="Id"/>; stored so the tenant filter is one generic rule (AD-4).</summary>
    public Guid TenantId { get; private set; }

    public static Organization Create(Guid id, string name, string timeZoneId = DefaultTimeZoneId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(timeZoneId);
        return new Organization(id, name.Trim(), timeZoneId);
    }
}
