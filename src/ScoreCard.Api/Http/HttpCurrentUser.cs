using System.Globalization;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Users;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Api.Http;

/// <summary>The caller from the validated access token. Tenant comes only from the token's claim.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true && TenantId != Guid.Empty;

    public Guid UserId => ParseGuid("sub");

    public Guid TenantId => ParseGuid(ScoreCardClaims.Tenant);

    public Role Role => Enum.TryParse<Role>(Principal?.FindFirst(ScoreCardClaims.Role)?.Value, out var role) ? role : 0;

    public string DisplayName => Principal?.FindFirst(ScoreCardClaims.Name)?.Value ?? string.Empty;

    private Guid ParseGuid(string claim) =>
        Guid.TryParse(Principal?.FindFirst(claim)?.Value, CultureInfo.InvariantCulture, out var id) ? id : Guid.Empty;
}
