using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Infrastructure.Seed;

namespace ScoreCard.Integration.Tests.Infrastructure;

/// <summary>Helpers for the job suites: speak the job API like the web app does.</summary>
public abstract class JobTest(ApiFixture fixture) : QuoteTest(fixture)
{
    /// <summary>Seeded Boreas jobs (DemoSeeder): 1 = AKTİF from quote 7 (3-installment plan), 2 = TAMAMLANDI (one-time plan), 3 = İPTAL, 4 = AKTİF direct (no plan).</summary>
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

    /// <summary>Saves a plan on the job's current version (spec 0004): template, optional N and first period, lines.</summary>
    protected static Task<HttpResponseMessage> SavePlanAsync(
        Session session, JsonElement job, string template, object[] lines, int? installments = null, string? firstPeriod = null,
        uint? version = null) =>
        SendAsync(session, HttpMethod.Put, $"/api/jobs/{Id(job)}/revenue-plan",
            new { version = version ?? Version(job), template, installments, firstPeriod, lines });

    protected static Task<HttpResponseMessage> PreviewPlanAsync(Session session, Guid jobId, object body) =>
        SendAsync(session, HttpMethod.Post, $"/api/jobs/{jobId}/revenue-plan/preview", body);

    protected static object Line(string period, string amount) => new { period, amount };

    /// <summary>The lines of a job's plan as (period, amount) text pairs, in plan order.</summary>
    protected static IReadOnlyList<(string Period, string Amount)> PlanLines(JsonElement job) =>
        job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray()
            .Select(l => (l.GetProperty("period").GetString()!, l.GetProperty("amount").GetString()!))
            .ToList();

    /// <summary>A collected line sent back with its id (spec 0005, Requirement 6).</summary>
    protected static object Line(string period, string amount, Guid id) => new { period, amount, id };

    /// <summary>"Tahsilatı kaydet" on the job's current version (spec 0005).</summary>
    protected static Task<HttpResponseMessage> CollectAsync(
        Session session, JsonElement job, Guid lineId, string amount, string? collectedOn = Today, string? note = null,
        uint? version = null) =>
        SendAsync(session, HttpMethod.Post, $"/api/jobs/{Id(job)}/revenue-lines/{lineId}/collect",
            new { version = version ?? Version(job), collectedOn, amount, note });

    /// <summary>"Tahsilatı geri al" on the job's current version (spec 0005).</summary>
    protected static Task<HttpResponseMessage> UncollectAsync(Session session, JsonElement job, Guid lineId, uint? version = null) =>
        SendAsync(session, HttpMethod.Post, $"/api/jobs/{Id(job)}/revenue-lines/{lineId}/undo-collection",
            new { version = version ?? Version(job) });

    /// <summary>Opens a direct job and gives it a plan of equal lines (default: 3 × ₺95.000 from October 2026, today December).</summary>
    protected static async Task<JsonElement> PlannedJobAsync(
        Session session, string amount = "285000.00", params (string Period, string Amount)[] lines)
    {
        var job = await OpenDirectForAsync(session, amount: amount);
        lines = lines.Length > 0 ? lines : [("2026-10", "95000"), ("2026-11", "95000"), ("2026-12", "95000")];
        var response = await SavePlanAsync(session, job, "Manual", [.. lines.Select(l => Line(l.Period, l.Amount))]);
        response.EnsureSuccessStatusCode();
        return await JsonAsync(response);
    }

    protected static JsonElement PlanLine(JsonElement job, int index) => job.GetProperty("revenuePlan").GetProperty("lines")[index];

    protected static Guid LineId(JsonElement job, int index) => PlanLine(job, index).GetProperty("id").GetGuid();

    /// <summary>The plan's lines as "period amount status" in plan order (spec 0005).</summary>
    protected static IReadOnlyList<string> PlanRows(JsonElement job) =>
        job.GetProperty("revenuePlan").GetProperty("lines").EnumerateArray()
            .Select(l => $"{l.GetProperty("period").GetString()} {l.GetProperty("amount").GetString()} {l.GetProperty("status").GetString()}")
            .ToList();

    /// <summary>Tahsil edilen, Geciken, Kalan, Toplam as the API gives them (AD-6: never computed by the client).</summary>
    protected static (string Collected, string Overdue, string Remaining, string Total) PlanTotals(JsonElement job)
    {
        var plan = job.GetProperty("revenuePlan");
        return (plan.GetProperty("collected").GetString()!, plan.GetProperty("overdue").GetString()!,
            plan.GetProperty("remaining").GetString()!, plan.GetProperty("total").GetString()!);
    }

    protected async Task<int> LineCountAsync(Guid tenant, Guid jobId)
    {
        await using var db = ContextFor(tenant);
        return await db.RevenueLines.CountAsync(l => l.JobId == jobId);
    }

    protected async Task<int> JobCountAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return await db.Jobs.CountAsync();
    }
}
