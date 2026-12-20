namespace ScoreCard.Api.Http;

/// <summary>docs/security.md, Input &amp; output: baseline response headers.</summary>
public static class SecurityHeaders
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'self'";
            headers["X-Frame-Options"] = "DENY";
            await next(context).ConfigureAwait(false);
        });
}
