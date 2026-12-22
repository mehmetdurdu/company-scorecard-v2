using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Infrastructure.Seed;

namespace ScoreCard.Integration.Tests.Infrastructure;

/// <summary>Helpers for the job suites: speak the job API like the web app does.</summary>
public abstract class JobTest(ApiFixture fixture) : QuoteTest(fixture)
{
    /// <summary>Seeded Boreas jobs (DemoSeeder): 1 = AKTİF from quote 7, 2 = TAMAMLANDI, 3 = İPTAL, 4 = AKTİF direct.</summary>
    protected static Guid BoreasJob(int position) => DemoSeeder.JobId(0, position);

    /// <summary>Boreas' won quote still awaiting its job (DemoSeeder, quote 1: Depo otomasyonu — R1 380.000).</summary>
    protected static Guid AwaitingQuote => BoreasQuote(1);

    protected const string Today = "2026-12-20";

    protected static Task<HttpResponseMessage> OpenFromQuoteAsync(Session session, Guid quoteId, object? body = null) =>
        SendAsync(session, HttpMethod.Post, $"/api/quotes/{quoteId}/job", body ?? new { startDate = Today });

    protected static Task<HttpResponseMessage> OpenDirectAsync(Session session, object body) =>
        SendAsync(session, HttpMethod.Post, "/api/jobs", body);

    protected static Task<HttpResponseMessage> TransitionJobAsync(Session session, JsonElement job, string action, string? note = null) =>
        SendAsync(session, HttpMethod.Post, $"/api/jobs/{Id(job)}/transitions", new { version = Version(job), action, note });

    protected static async Task<JsonElement> GetJobAsync(Session session, Guid id) =>
        await JsonAsync(await SendAsync(session, HttpMethod.Get, $"/api/jobs/{id}"));

    protected static async Task<JsonElement> ListAsync(Session session, string? status = null) =>
        await JsonAsync(await SendAsync(session, HttpMethod.Get, status is null ? "/api/jobs" : $"/api/jobs?status={status}"));

    /// <summary>Opens a direct job for an existing customer; returns its detail.</summary>
    protected static async Task<JsonElement> OpenDirectForAsync(Session session, string customerQuery = "vega", string amount = "50000.00")
    {
        var customers = await JsonAsync(await SendAsync(session, HttpMethod.Get, $"/api/customers?q={customerQuery}"));
        var customerId = customers.GetProperty("options")[0].GetProperty("id").GetGuid();
        var response = await OpenDirectAsync(session, new { customerId, title = "Test işi", amount, startDate = Today });
        response.EnsureSuccessStatusCode();
        return await JsonAsync(response);
    }

    protected async Task<int> JobCountAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return await db.Jobs.CountAsync();
    }
}
