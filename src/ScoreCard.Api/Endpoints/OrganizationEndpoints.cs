using Mediator;
using ScoreCard.Api.Http;
using ScoreCard.Application.Organizations;

namespace ScoreCard.Api.Endpoints;

public static class OrganizationEndpoints
{
    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/organizations/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetOrganization(id), ct)).ToHttp())
            .IsolatedByResourceId("organization");
        return app;
    }
}
