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

        app.MapPost("/api/quotes/{id:guid}/job", async (Guid id, OpenJobFromQuoteRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new OpenJobFromQuote(id, body.Title, body.StartDate), ct)).ToHttp())
            .IsolatedByResourceId(QuoteEndpoints.QuoteProbe);

        return app;
    }
}
