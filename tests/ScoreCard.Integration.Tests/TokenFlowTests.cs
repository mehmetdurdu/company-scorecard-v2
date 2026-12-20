using System.Net;
using System.Net.Http.Json;
using ScoreCard.Api.Endpoints;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class TokenFlowTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private static async Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        await client.SendAsync(WithRefreshCookie(HttpMethod.Post, "/api/auth/refresh", refreshToken));

    [Fact]
    public async Task Access_After15Minutes_Rejected()
    {
        var s = await SignInAsync(BoreasOwner);
        Fixture.Clock.Advance(TimeSpan.FromMinutes(14));
        (await s.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", s.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.OK);

        Fixture.Clock.Advance(TimeSpan.FromMinutes(1));

        (await s.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", s.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_Rotates_OldRejected()
    {
        var s = await SignInAsync(BoreasOwner);
        Fixture.Clock.Advance(TimeSpan.FromMinutes(15));

        var first = await RefreshAsync(s.Client, s.RefreshToken);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = RefreshCookieOf(first);
        rotated.ShouldNotBeNull();
        rotated.ShouldNotBe(s.RefreshToken);
        var access = (await first.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
        (await s.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", access))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await RefreshAsync(s.Client, s.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_Reuse_RevokesFamily()
    {
        var s = await SignInAsync(BoreasOwner);
        var rotated = RefreshCookieOf(await RefreshAsync(s.Client, s.RefreshToken))!;

        var replay = await RefreshAsync(s.Client, s.RefreshToken);

        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshAsync(s.Client, rotated)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await s.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", s.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_ParallelReuse_OnlyOneWins_AndFamilyRevoked()
    {
        // Review 0001, M-1: two requests presenting the same refresh token at once.
        var s = await SignInAsync(BoreasOwner);
        await using var slow = SlowDatabase.On(Fixture.Factory);
        HttpClient Device() => slow.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => RefreshAsync(Device(), s.RefreshToken)));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.Unauthorized);
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBeLessThanOrEqualTo(1);
        responses.ShouldContain(r => r.StatusCode == HttpStatusCode.Unauthorized, "the second use is reuse");
        foreach (var rotated in responses.Select(RefreshCookieOf).OfType<string>())
        {
            (await RefreshAsync(s.Client, rotated)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        // Review 0001 round 2, L-1: whatever the interleaving, reuse ended the family — its access token too.
        (await s.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", s.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_After14Days_Rejected()
    {
        var s = await SignInAsync(BoreasOwner);
        Fixture.Clock.Advance(TimeSpan.FromDays(14));

        var response = await RefreshAsync(s.Client, s.RefreshToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString().ShouldBe("auth/session-expired");
    }

    [Fact]
    public async Task Refresh_RotationKeepsOriginal14DayLimit()
    {
        var s = await SignInAsync(BoreasOwner);
        Fixture.Clock.Advance(TimeSpan.FromDays(13));
        var rotated = RefreshCookieOf(await RefreshAsync(s.Client, s.RefreshToken))!;

        Fixture.Clock.Advance(TimeSpan.FromDays(1));

        (await RefreshAsync(s.Client, rotated)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_WithoutCookie_StillEndsThisSession()
    {
        // Review 0001, L-1: the access token's session ends even when no refresh cookie arrives.
        var laptop = await SignInAsync(BoreasOwner);

        var logout = await laptop.Client.SendAsync(Authorized(HttpMethod.Post, "/api/auth/logout", laptop.AccessToken));

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await laptop.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", laptop.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshAsync(laptop.Client, laptop.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_WithAnotherUsersCookie_DoesNotEndTheirSession()
    {
        var mine = await SignInAsync(BoreasOwner);
        var theirs = await SignInAsync("finans@boreas.example");

        await mine.Client.SendAsync(WithRefreshCookie(HttpMethod.Post, "/api/auth/logout", theirs.RefreshToken, mine.AccessToken));

        (await RefreshAsync(theirs.Client, theirs.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_RevokesOnlyThisSession()
    {
        var laptop = await SignInAsync(BoreasOwner);
        var phone = await SignInAsync(BoreasOwner);

        var logout = await laptop.Client.SendAsync(
            WithRefreshCookie(HttpMethod.Post, "/api/auth/logout", laptop.RefreshToken, laptop.AccessToken));

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await laptop.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", laptop.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await phone.Client.SendAsync(Authorized(HttpMethod.Get, "/api/scorecard", phone.AccessToken))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RefreshAsync(laptop.Client, laptop.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshAsync(phone.Client, phone.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
