using Mediator;
using ScoreCard.Api.Http;
using ScoreCard.Application.Scorecard;

namespace ScoreCard.Api.Endpoints;

public static class ScorecardEndpoints
{
    public static IEndpointRouteBuilder MapScorecardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/scorecard", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetScorecard(), ct)).ToHttp())
            .CurrentTenantOnly();
        return app;
    }
}
