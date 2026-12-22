using Mediator;
using ScoreCard.Api.Http;
using ScoreCard.Application.Customers;
using ScoreCard.Application.Quotes;
using ScoreCard.Application.Users;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Api.Endpoints;

public sealed record OpenQuoteRequest(
    Guid? CustomerId,
    string? NewCustomerTitle,
    string? NewCustomerContact,
    string? Title,
    AmountInput Amount,
    string? ScopeNote,
    DateOnly? ValidUntil,
    Guid? OwnerUserId);

public sealed record AddRevisionRequest(uint Version, AmountInput Amount, string? ScopeNote);

public sealed record TransitionRequest(uint Version, QuoteAction Action, LossReason? LossReason);

public sealed record ReassignRequest(uint Version, Guid OwnerUserId);

/// <summary>Teklif Hattı API (spec 0002). Every route declares its isolation (AC-10); id routes are probed by the suite.</summary>
public static class QuoteEndpoints
{
    public const string QuoteProbe = "quote";

    public static IEndpointRouteBuilder MapQuoteEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/quotes", async (PipelineStatusFilter? status, int? year, int? quarter, Guid? owner, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPipeline(status ?? PipelineStatusFilter.Open, year, quarter, owner), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapGet("/api/quotes/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetQuote(id), ct)).ToHttp())
            .IsolatedByResourceId(QuoteProbe);

        app.MapPost("/api/quotes", async (OpenQuoteRequest body, ISender sender, CancellationToken ct) =>
                body.Amount.Value is not { } amount
                    ? AmountNotANumber()
                    : (await sender.Send(new OpenQuote(
                        body.CustomerId, body.NewCustomerTitle, body.NewCustomerContact, body.Title, amount,
                        body.ScopeNote, body.ValidUntil, body.OwnerUserId), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPost("/api/quotes/{id:guid}/revisions", async (Guid id, AddRevisionRequest body, ISender sender, CancellationToken ct) =>
                body.Amount.Value is not { } amount
                    ? AmountNotANumber()
                    : (await sender.Send(new AddRevision(id, body.Version, amount, body.ScopeNote), ct)).ToHttp())
            .IsolatedByResourceId(QuoteProbe);

        app.MapPost("/api/quotes/{id:guid}/transitions", async (Guid id, TransitionRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new TransitionQuote(id, body.Version, body.Action, body.LossReason), ct)).ToHttp())
            .IsolatedByResourceId(QuoteProbe);

        app.MapPut("/api/quotes/{id:guid}/owner", async (Guid id, ReassignRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReassignQuote(id, body.Version, body.OwnerUserId), ct)).ToHttp())
            .IsolatedByResourceId(QuoteProbe);

        return app;
    }

    private static IResult AmountNotANumber() => ResultHttp.Problem(Error.Validation("amount", AmountInput.NotANumber));

    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/customers", async (string? q, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SearchCustomers(q), ct)).ToHttp())
            .CurrentTenantOnly();
        return app;
    }

    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users/assignable", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListAssignableUsers(), ct)).ToHttp())
            .CurrentTenantOnly();
        return app;
    }
}
