using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class AuthEndpointsTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokenAndOwnOrganization()
    {
        var session = await SignInAsync(BoreasOwner);

        var response = await session.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", session.AccessToken));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("organizationName").GetString().ShouldBe("Boreas Mühendislik A.Ş.");
        body.GetProperty("userDisplayName").GetString().ShouldBe("Selim Boreas");
        body.GetProperty("role").GetString().ShouldBe("Owner");
        body.GetProperty("quarter").GetString().ShouldBe("2026 Q4");
        body.GetProperty("month").GetInt32().ShouldBe(12);
        // Spec 0002 fills the open-pipeline card, spec 0006 the target and overdue cards (plan 0006 R1 a, R-02,
        // MehmetDurdu25, 2026-12-27), spec 0007 the income − expense card — always filled (plan 0007 R1 a, R-02,
        // MehmetDurdu25, 2026-12-28).
        var cards = body.GetProperty("heroCards").EnumerateArray()
            .ToDictionary(c => c.GetProperty("key").GetString()!, c => c.GetProperty("value").ValueKind);
        cards["month-income-minus-expense"].ShouldBe(JsonValueKind.String);
        cards["target-vs-actual"].ShouldBe(JsonValueKind.String);
        cards["overdue-collections"].ShouldBe(JsonValueKind.String);
        cards["open-pipeline"].ShouldBe(JsonValueKind.String);
    }

    [Fact]
    public async Task Scorecard_QuarterAndMonth_FollowOrganizationTimeZone()
    {
        // Review 0001, L-3: 2026-12-31 21:30 UTC is already 2027-01-01 in Europe/Istanbul.
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero));
        var session = await SignInAsync(BoreasOwner);

        var body = await (await session.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", session.AccessToken)))
            .Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("quarter").GetString().ShouldBe("2027 Q1");
        body.GetProperty("month").GetInt32().ShouldBe(1);
    }

    [Theory]
    [InlineData("SAHIP@BOREAS.EXAMPLE")]
    [InlineData("SAHİP@BOREAS.EXAMPLE")]
    [InlineData("  Sahip@Boreas.Example ")]
    public async Task Login_EmailDifferentCase_Succeeds(string email)
    {
        var response = await LoginAsync(NewClient(), email);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_SameProblem()
    {
        var wrongPassword = await LoginAsync(NewClient(), BoreasOwner, "wrong-password-123");
        var unknownEmail = await LoginAsync(NewClient(), "kimse@boreas.example", "wrong-password-123");

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var a = await wrongPassword.Content.ReadFromJsonAsync<JsonElement>();
        var b = await unknownEmail.Content.ReadFromJsonAsync<JsonElement>();
        a.GetProperty("code").GetString().ShouldBe("auth/invalid-credentials");
        b.GetProperty("code").GetString().ShouldBe("auth/invalid-credentials");
        a.GetProperty("title").GetString().ShouldBe("E-posta veya parola hatalı.");
        b.GetProperty("title").GetString().ShouldBe(a.GetProperty("title").GetString());
        RefreshCookieOf(wrongPassword).ShouldBeNull();
    }

    [Fact]
    public async Task Responses_CarrySecurityHeaders()
    {
        var response = await LoginAsync(NewClient(), BoreasOwner);

        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("frame-ancestors 'none'");
        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
    }
}
