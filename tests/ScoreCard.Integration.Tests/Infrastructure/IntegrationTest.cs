using System.Net.Http.Headers;
using System.Net.Http.Json;
using ScoreCard.Api.Endpoints;

namespace ScoreCard.Integration.Tests.Infrastructure;

/// <summary>Base: resets the database before each test; helpers speak HTTP like the web app does.</summary>
public abstract class IntegrationTest(ApiFixture fixture) : IAsyncLifetime
{
    public const string BoreasOwner = "sahip@boreas.example";
    public const string EgeOwner = "sahip@egeliman.example";

    protected ApiFixture Fixture { get; } = fixture;

    public async ValueTask InitializeAsync() => await Fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>A client with no cookie jar: the refresh cookie is handled explicitly, like a device.</summary>
    protected HttpClient NewClient() =>
        Fixture.Factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

    protected static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password = ApiFixture.DemoPassword) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    protected async Task<Session> SignInAsync(string email)
    {
        var client = NewClient();
        var response = await LoginAsync(client, email);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();
        return new Session(client, body!.AccessToken, RefreshCookieOf(response)!);
    }

    protected static string? RefreshCookieOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Select(c => c.Split(';')[0])
                .Where(c => c.StartsWith(AuthEndpoints.RefreshCookie + "=", StringComparison.Ordinal))
                .Select(c => c[(AuthEndpoints.RefreshCookie.Length + 1)..])
                .FirstOrDefault(v => v.Length > 0)
            : null;

    protected static HttpRequestMessage Authorized(HttpMethod method, string url, string accessToken)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    protected static HttpRequestMessage WithRefreshCookie(HttpMethod method, string url, string refreshToken, string? accessToken = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("Cookie", $"{AuthEndpoints.RefreshCookie}={refreshToken}");
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return request;
    }

    protected sealed record Session(HttpClient Client, string AccessToken, string RefreshToken);
}
