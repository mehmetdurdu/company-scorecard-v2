using ScoreCard.Api.Http;
using ScoreCard.Domain.Common;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Api.Endpoints;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record AccessTokenResponse(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Sign-in, silent refresh, sign-out. The refresh token travels only in an httpOnly cookie.</summary>
public static class AuthEndpoints
{
    public const string RefreshCookie = "sc_refresh";

    public static readonly Error SessionExpired =
        new("auth/session-expired", "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.", ErrorKind.Unauthorized);

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/login", async (LoginRequest request, LoginService login, HttpContext http, CancellationToken ct) =>
            {
                var result = await login.SignInAsync(request.Email ?? string.Empty, request.Password ?? string.Empty, ct);
                return result.IsSuccess ? Issue(http, result.Value) : ResultHttp.Problem(result.Error!);
            })
            .AllowAnonymous()
            .AnonymousByDesign("sign-in");

        group.MapPost("/refresh", async (TokenService tokens, HttpContext http, CancellationToken ct) =>
            {
                var raw = http.Request.Cookies[RefreshCookie];
                var pair = raw is null ? null : await tokens.RefreshAsync(raw, ct);
                if (pair is null)
                {
                    ClearCookie(http);
                    return ResultHttp.Problem(SessionExpired);
                }

                return Issue(http, pair);
            })
            .AllowAnonymous()
            .AnonymousByDesign("silent refresh: the access token may already be expired");

        group.MapPost("/logout", async (TokenService tokens, HttpContext http, CancellationToken ct) =>
            {
                // The fallback policy and the session check guarantee a valid sub and sid here.
                var userId = Guid.Parse(http.User.FindFirst("sub")!.Value);
                var session = Guid.Parse(http.User.FindFirst(ScoreCardClaims.Session)!.Value);
                await tokens.SignOutAsync(userId, session, http.Request.Cookies[RefreshCookie], ct);

                ClearCookie(http);
                return Results.NoContent();
            })
            .CurrentTenantOnly();

        return app;
    }

    private static IResult Issue(HttpContext http, TokenPair pair)
    {
        http.Response.Cookies.Append(RefreshCookie, pair.RefreshToken, CookieOptions(pair.RefreshTokenExpiresAt));
        return Results.Ok(new AccessTokenResponse(pair.AccessToken, pair.AccessTokenExpiresAt));
    }

    private static void ClearCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, CookieOptions(null));

    private static CookieOptions CookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires,
    };
}
