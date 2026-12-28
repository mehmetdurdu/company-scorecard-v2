using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ScoreCard.Api.Http;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>
/// The isolation regression suite (docs/testing.md): enumerates every endpoint, so a new one is
/// covered without extra work — and one that declares no isolation turns this suite red.
/// </summary>
public class TenantIsolationTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private static readonly Guid Boreas = DemoSeeder.Organizations[0].Id;
    private static readonly Guid Ege = DemoSeeder.Organizations[1].Id;

    /// <summary>For each probe resource: (tenant A's own id, tenant B's id). Extend when a new resource gets an id route.</summary>
    private static readonly Dictionary<string, (Guid Own, Guid Other)> Probes = new(StringComparer.Ordinal)
    {
        ["organization"] = (Boreas, Ege),
        ["quote"] = (DemoSeeder.QuoteId(0, 4), DemoSeeder.QuoteId(1, 1)),
        ["job"] = (DemoSeeder.JobId(0, 4), DemoSeeder.JobId(1, 1)),
        ["expense"] = (DemoSeeder.ExpenseId(0, 1), DemoSeeder.ExpenseId(1, 1)),
        ["expense-category"] = (DemoSeeder.ExpenseCategoryId(0, 1), DemoSeeder.ExpenseCategoryId(1, 1)),
    };

    /// <summary>
    /// A write's valid body per probe resource (its action names differ); the version is stale on purpose. The job's is
    /// a superset: a status action and a revenue plan (spec 0004, L-1), so every job write reads it.
    /// </summary>
    private static readonly Dictionary<string, object> WriteBodies = new(StringComparer.Ordinal)
    {
        ["organization"] = new { version = 0 },
        ["quote"] = new { version = 0, action = "Send", amount = "10" },
        ["job"] = new { version = 0, action = "Complete", template = "OneTime", lines = new[] { new { period = "2026-12", amount = "1" } } },
        ["expense"] = new { version = 0, date = "2026-12-20", categoryId = DemoSeeder.ExpenseCategoryId(0, 1), description = "Prob", amount = "1" },
        ["expense-category"] = new { version = 0, name = "Prob" },
    };

    /// <summary>
    /// Writes that carry no version: the status that proves the own resource was reached. The own probe
    /// quote is GÖNDERİLDİ, so opening a job from it is refused as "not won" (422) — after it was found.
    /// </summary>
    private static readonly Dictionary<string, HttpStatusCode> OwnWriteReached = new(StringComparer.Ordinal)
    {
        ["/api/quotes/{id:guid}/job"] = HttpStatusCode.UnprocessableEntity,

        // The revenue plan preview writes nothing and takes no version: the own AKTİF job answers with its judgement.
        ["/api/jobs/{id:guid}/revenue-plan/preview"] = HttpStatusCode.OK,
    };

    private IReadOnlyList<RouteEndpoint> Endpoints() =>
        [.. Fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];

    [Fact]
    public void EveryProtectedEndpoint_DeclaresIsolationMetadata()
    {
        var missing = Endpoints()
            .Where(e => e.Metadata.GetMetadata<TenantIsolationMetadata>() is null)
            .Select(e => e.RoutePattern.RawText)
            .ToList();

        missing.ShouldBeEmpty("every endpoint declares TenantIsolationMetadata (AnonymousByDesign / CurrentTenantOnly / IsolatedByResourceId)");
    }

    [Fact]
    public void IsolationKind_MatchesRouteParameters()
    {
        // Review 0001, M-2: a route that takes an id must be probed — it cannot hide behind
        // CurrentTenantOnly or AnonymousByDesign, and a probed route must have something to probe.
        var wrong = Endpoints()
            .Select(e => (Route: e.RoutePattern, Kind: e.Metadata.GetMetadata<TenantIsolationMetadata>()?.Kind))
            .Where(x => x.Kind is not null)
            .Where(x => x.Kind == TenantIsolationKind.ByResourceId ? x.Route.Parameters.Count == 0 : x.Route.Parameters.Count > 0)
            .Select(x => $"{x.Route.RawText} ({x.Kind})")
            .ToList();

        wrong.ShouldBeEmpty("a route with parameters is IsolatedByResourceId; one without is not");
    }

    [Fact]
    public async Task EveryIsolatedEndpoint_OtherTenantId_Returns404()
    {
        var session = await SignInAsync(BoreasOwner);
        var isolated = Endpoints()
            .Select(e => (Endpoint: e, Meta: e.Metadata.GetMetadata<TenantIsolationMetadata>()))
            .Where(x => x.Meta?.Kind == TenantIsolationKind.ByResourceId)
            .ToList();
        isolated.ShouldNotBeEmpty();

        foreach (var (endpoint, meta) in isolated)
        {
            Probes.ShouldContainKey(meta!.ProbeResource!, $"no probe for '{meta.ProbeResource}' — add one so {endpoint.RoutePattern.RawText} is tested");
            var (own, other) = Probes[meta.ProbeResource!];
            var method = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0];

            var body = WriteBodies[meta.ProbeResource!];
            var ownResponse = await session.Client.SendAsync(Probe(method, Url(endpoint, own), session.AccessToken, body));
            var otherResponse = await session.Client.SendAsync(Probe(method, Url(endpoint, other), session.AccessToken, body));

            // Reads succeed on the own id. Writes carry version 0, which no row has: reaching the own
            // resource means its version check answers 409 — the other tenant's id must still be 404.
            var reached = method == HttpMethods.Get
                ? HttpStatusCode.OK
                : OwnWriteReached.GetValueOrDefault(endpoint.RoutePattern.RawText!, HttpStatusCode.Conflict);
            ownResponse.StatusCode.ShouldBe(reached, endpoint.RoutePattern.RawText);
            otherResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound, endpoint.RoutePattern.RawText);
            (await otherResponse.Content.ReadAsStringAsync()).ShouldNotContain("Ege", Case.Insensitive);
        }
    }

    [Fact]
    public async Task CurrentTenantEndpoints_ShowOnlyOwnOrganization()
    {
        foreach (var (email, expected) in new[] { (BoreasOwner, "Boreas Mühendislik A.Ş."), (EgeOwner, "Ege Liman İşletmeleri A.Ş.") })
        {
            var session = await SignInAsync(email);
            var body = await (await session.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", session.AccessToken)))
                .Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("organizationName").GetString().ShouldBe(expected);
        }
    }

    private static HttpRequestMessage Probe(string method, string url, string accessToken, object body)
    {
        var request = Authorized(new HttpMethod(method), url, accessToken);
        if (method != HttpMethods.Get)
        {
            request.Content = JsonContent.Create(body); // valid input, stale version
        }

        return request;
    }

    private static string Url(RouteEndpoint endpoint, Guid id) =>
        "/" + string.Join('/', endpoint.RoutePattern.PathSegments.Select(segment =>
            string.Concat(segment.Parts.Select(part => part switch
            {
                Microsoft.AspNetCore.Routing.Patterns.RoutePatternLiteralPart literal => literal.Content,
                Microsoft.AspNetCore.Routing.Patterns.RoutePatternParameterPart => id.ToString(),
                _ => string.Empty,
            }))));
}
