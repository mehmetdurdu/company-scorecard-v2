using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Infrastructure.Seed;

namespace ScoreCard.Integration.Tests.Infrastructure;

/// <summary>Helpers for the quote suites: sign in by role, speak the quote API like the web app does.</summary>
public abstract class QuoteTest(ApiFixture fixture) : IntegrationTest(fixture)
{
    protected static readonly Guid Boreas = DemoSeeder.Organizations[0].Id;
    protected static readonly Guid Ege = DemoSeeder.Organizations[1].Id;

    /// <summary>Seeded Boreas quotes (DemoSeeder): 3 = REVİZYONDA (Owner), 4 = GÖNDERİLDİ (Sales), 6 = TASLAK (Sales), 1 = KAZANILDI.</summary>
    protected static Guid BoreasQuote(int position) => DemoSeeder.QuoteId(0, position);

    protected static string Email(string local, int organization = 0) => $"{local}@{DemoSeeder.Organizations[organization].Domain}";

    protected Task<Session> AsAsync(string local, int organization = 0) => SignInAsync(Email(local, organization));

    protected async Task<Guid> UserIdAsync(string local, int organization = 0)
    {
        var email = Email(local, organization);
        await using var db = ContextFor(DemoSeeder.Organizations[organization].Id);
        return await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    protected static async Task<HttpResponseMessage> SendAsync(Session session, HttpMethod method, string url, object? body = null)
    {
        var request = Authorized(method, url, session.AccessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await session.Client.SendAsync(request);
    }

    protected static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    protected static async Task<JsonElement> GetQuoteAsync(Session session, Guid id) =>
        await JsonAsync(await SendAsync(session, HttpMethod.Get, $"/api/quotes/{id}"));

    protected static Task<HttpResponseMessage> OpenAsync(Session session, object body) =>
        SendAsync(session, HttpMethod.Post, "/api/quotes", body);

    /// <summary>Opens a quote for an existing customer; returns its detail.</summary>
    protected static async Task<JsonElement> OpenForAsync(Session session, string customerQuery = "vega", string amount = "100000.00", Guid? owner = null)
    {
        var customers = await JsonAsync(await SendAsync(session, HttpMethod.Get, $"/api/customers?q={customerQuery}"));
        var customerId = customers.GetProperty("options")[0].GetProperty("id").GetGuid();
        var response = await OpenAsync(session, new { customerId, title = "Test teklifi", amount, ownerUserId = owner });
        response.EnsureSuccessStatusCode();
        return await JsonAsync(response);
    }

    protected static Task<HttpResponseMessage> ReviseAsync(Session session, JsonElement quote, string amount, string? scopeNote = null) =>
        SendAsync(session, HttpMethod.Post, $"/api/quotes/{Id(quote)}/revisions", new { version = Version(quote), amount, scopeNote });

    protected static Task<HttpResponseMessage> TransitionAsync(Session session, JsonElement quote, string action, string? lossReason = null) =>
        SendAsync(session, HttpMethod.Post, $"/api/quotes/{Id(quote)}/transitions", new { version = Version(quote), action, lossReason });

    protected static Task<HttpResponseMessage> ReassignAsync(Session session, JsonElement quote, Guid ownerUserId) =>
        SendAsync(session, HttpMethod.Put, $"/api/quotes/{Id(quote)}/owner", new { version = Version(quote), ownerUserId });

    protected static Guid Id(JsonElement quote) => quote.GetProperty("id").GetGuid();

    protected static uint Version(JsonElement quote) => quote.GetProperty("version").GetUInt32();

    protected static string Code(JsonElement problem) => problem.GetProperty("code").GetString()!;
}
