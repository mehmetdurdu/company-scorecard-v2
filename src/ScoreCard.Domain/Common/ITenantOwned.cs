namespace ScoreCard.Domain.Common;

/// <summary>
/// Marks an entity that belongs to exactly one tenant (organization). Every implementer carries a
/// global query filter (AD-4); a query without tenant context returns nothing.
/// </summary>
public interface ITenantOwned
{
    Guid TenantId { get; }
}
