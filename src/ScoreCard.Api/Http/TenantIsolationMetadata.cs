namespace ScoreCard.Api.Http;

public enum TenantIsolationKind
{
    /// <summary>Anonymous by design (sign-in, refresh). The allow-list of docs/security.md.</summary>
    Anonymous,

    /// <summary>Acts only on the caller's own tenant; takes no resource id.</summary>
    CurrentTenantOnly,

    /// <summary>Takes a resource id; another tenant's id must yield 404 (the isolation suite probes it).</summary>
    ByResourceId,
}

/// <summary>
/// Every endpoint declares how it is isolated. The isolation regression suite enumerates all endpoints
/// and fails for one without this metadata, so a new endpoint cannot skip the tenant check (AC-8).
/// </summary>
public sealed record TenantIsolationMetadata(TenantIsolationKind Kind, string? ProbeResource = null, string? Reason = null);

public static class TenantIsolationExtensions
{
    public static TBuilder AnonymousByDesign<TBuilder>(this TBuilder builder, string reason)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new TenantIsolationMetadata(TenantIsolationKind.Anonymous, Reason: reason));

    public static TBuilder CurrentTenantOnly<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new TenantIsolationMetadata(TenantIsolationKind.CurrentTenantOnly));

    public static TBuilder IsolatedByResourceId<TBuilder>(this TBuilder builder, string probeResource)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new TenantIsolationMetadata(TenantIsolationKind.ByResourceId, probeResource));
}
