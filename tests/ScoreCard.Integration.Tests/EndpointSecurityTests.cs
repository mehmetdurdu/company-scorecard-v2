using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class EndpointSecurityTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    // docs/security.md: anonymous only in PublicQuotes and the authentication endpoints. Exactness is the behavior.
    private static readonly string[] AnonymousAllowList = ["POST /api/auth/login", "POST /api/auth/refresh"];

    [Fact]
    public async Task EveryEndpoint_RequiresAuth_ExceptAllowList()
    {
        var endpoints = Fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        string Key(RouteEndpoint e) => $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0]} {e.RoutePattern.RawText}";

        endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null).Select(Key).OrderBy(k => k, StringComparer.Ordinal)
            .ShouldBe(AnonymousAllowList.OrderBy(k => k, StringComparer.Ordinal));

        var client = NewClient();
        foreach (var endpoint in endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null))
        {
            var method = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0];
            var url = endpoint.RoutePattern.RawText!.Replace("{id:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal);
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, Key(endpoint));
        }
    }
}
