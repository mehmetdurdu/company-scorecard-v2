using Mediator;
using ScoreCard.Api.Http;
using ScoreCard.Application.Jobs;
using ScoreCard.Domain.Jobs;

namespace ScoreCard.Api.Endpoints;

/// <summary>A job from a won quote: the title (null keeps the quote's) and the start date only — amount and customer come from the quote (AC-2).</summary>
public sealed record OpenJobFromQuoteRequest(string? Title, DateOnly? StartDate);

public sealed record OpenDirectJobRequest(
    Guid? CustomerId,
    string? NewCustomerTitle,
    string? NewCustomerContact,
    string? Title,
    AmountInput Amount,
    DateOnly? StartDate);

public sealed record JobTransitionRequest(uint Version, JobAction Action, string? Note);

/// <summary>
/// A plan line: "YYYY-MM" and the amount as a decimal string (AD-6: the client sends what the user typed). A collected
/// line comes back with its id, unchanged (spec 0005, Requirement 6; plan check round 1, L-1).
/// </summary>
public sealed record RevenuePlanLineRequest(string? Period, AmountInput Amount, Guid? Id = null);

/// <summary>
/// "Tahsilatı kaydet" (spec 0005): the date as "YYYY-MM-DD", the amount as typed; everything nullable, judged by the
/// handler after the job and the line are found.
/// </summary>
public sealed record CollectionRequest(uint Version, string? CollectedOn, AmountInput Amount, string? Note)
{
    public DateOnly? Date() =>
        DateOnly.TryParseExact(CollectedOn?.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var date) ? date : null;
}

public sealed record UncollectRequest(uint Version);

/// <summary>
/// The revenue plan editor's body (spec 0004). Everything nullable, read by the handler — so another organization's
/// job is "not found" before the body is judged (L-1). No lines on preview = make the template's lines.
/// </summary>
public sealed record RevenuePlanRequest(
    uint Version, string? Template, int? Installments, string? FirstPeriod, IReadOnlyList<RevenuePlanLineRequest>? Lines)
{
    public IReadOnlyList<RevenuePlanLineInput>? LineInputs() =>
        Lines?.Select(l => new RevenuePlanLineInput(l?.Period, l?.Amount.Value, l?.Id)).ToList();
}

/// <summary>İş ve Gelir Planı API (spec 0003). Every route declares its isolation (AC-11); id routes are probed by the suite.</summary>
public static class JobEndpoints
{
    public const string JobProbe = "job";

    public static IEndpointRouteBuilder MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/jobs", async (JobStatusFilter? status, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetJobs(status ?? JobStatusFilter.Active), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapGet("/api/jobs/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetJob(id), ct)).ToHttp())
            .IsolatedByResourceId(JobProbe);

        app.MapPost("/api/jobs", async (OpenDirectJobRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new OpenDirectJob(
                    body.CustomerId, body.NewCustomerTitle, body.NewCustomerContact, body.Title, body.Amount.Value, body.StartDate), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPost("/api/jobs/{id:guid}/transitions", async (Guid id, JobTransitionRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new TransitionJob(id, body.Version, body.Action, body.Note), ct)).ToHttp())
            .IsolatedByResourceId(JobProbe);

        app.MapPost("/api/jobs/{id:guid}/revenue-plan/preview", async (Guid id, RevenuePlanRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new PreviewRevenuePlan(id, body.Template, body.Installments, body.FirstPeriod, body.LineInputs()), ct)).ToHttp())
            .IsolatedByResourceId(JobProbe);

        app.MapPut("/api/jobs/{id:guid}/revenue-plan", async (Guid id, RevenuePlanRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SaveRevenuePlan(id, body.Version, body.Template, body.Installments, body.FirstPeriod, body.LineInputs()), ct)).ToHttp())
            .IsolatedByResourceId(JobProbe);

        app.MapPost("/api/jobs/{id:guid}/revenue-lines/{lineId:guid}/collect", async (Guid id, Guid lineId, CollectionRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CollectRevenueLine(id, lineId, body.Version, body.Date(), body.Amount.Value, body.Note), ct)).ToHttp())
            .IsolatedByResourceId(JobProbe);

        app.MapPost("/api/jobs/{id:guid}/revenue-lines/{lineId:guid}/undo-collection", async (Guid id, Guid lineId, UncollectRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UncollectRevenueLine(id, lineId, body.Version), ct)).ToHttp())
            .IsolatedByResourceId(JobProbe);

        app.MapPost("/api/quotes/{id:guid}/job", async (Guid id, OpenJobFromQuoteRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new OpenJobFromQuote(id, body.Title, body.StartDate), ct)).ToHttp())
            .IsolatedByResourceId(QuoteEndpoints.QuoteProbe);

        return app;
    }
}
