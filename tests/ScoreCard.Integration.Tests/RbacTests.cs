using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>docs/security.md RBAC matrix, "Karne" column: every role reads.</summary>
public class RbacTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Theory]
    [InlineData("sahip@boreas.example")]
    [InlineData("satis@boreas.example")]
    [InlineData("finans@boreas.example")]
    [InlineData("izleyici@boreas.example")]
    public async Task Scorecard_EachRole_CanRead(string email)
    {
        var session = await SignInAsync(email);

        var response = await session.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", session.AccessToken));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
