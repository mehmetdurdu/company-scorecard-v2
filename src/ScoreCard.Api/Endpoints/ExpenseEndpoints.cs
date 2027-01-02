using System.Globalization;
using Mediator;
using Microsoft.AspNetCore.Mvc;
using ScoreCard.Api.Http;
using ScoreCard.Application.Expenses;

namespace ScoreCard.Api.Endpoints;

/// <summary>
/// An expense as typed (spec 0007): the date as "YYYY-MM-DD", the amount as typed (AD-6); everything nullable, judged by
/// the handler, so a malformed value is a field error, never a bare 400 (0005 <c>CollectionRequest</c> precedent).
/// </summary>
public sealed record ExpenseRequest(string? Date, Guid? CategoryId, string? Description, AmountInput Amount)
{
    public DateOnly? ParsedDate() => ExpenseDates.Parse(Date);
}

/// <summary>An edit: the version it is based on (Requirement 12), then the fields as typed.</summary>
public sealed record ExpenseUpdateRequest(uint Version, string? Date, Guid? CategoryId, string? Description, AmountInput Amount)
{
    public DateOnly? ParsedDate() => ExpenseDates.Parse(Date);
}

/// <summary>A delete's body: the version it is based on (plan R5).</summary>
public sealed record VersionRequest(uint Version);

public sealed record ExpenseCategoryRequest(string? Name);

public sealed record ExpenseCategoryRenameRequest(uint Version, string? Name);

internal static class ExpenseDates
{
    public static DateOnly? Parse(string? text) =>
        DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}

/// <summary>
/// Giderler API (spec 0007). Every route declares its isolation (AC-11); id routes are probed by the suite. Writes carry
/// the version; DELETE takes it in the body (plan R5) and answers 204.
/// </summary>
public static class ExpenseEndpoints
{
    public const string ExpenseProbe = "expense";
    public const string CategoryProbe = "expense-category";

    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/expenses", async (string? month, Guid? categoryId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetExpenses(month, categoryId), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPost("/api/expenses", async (ExpenseRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new AddExpense(body.ParsedDate(), body.CategoryId, body.Description, body.Amount.Value), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPut("/api/expenses/{id:guid}", async (Guid id, ExpenseUpdateRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateExpense(
                    id, body.Version, body.ParsedDate(), body.CategoryId, body.Description, body.Amount.Value), ct)).ToHttp())
            .IsolatedByResourceId(ExpenseProbe);

        app.MapDelete("/api/expenses/{id:guid}", async (Guid id, [FromBody] VersionRequest body, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new DeleteExpense(id, body.Version), ct);
                return result.IsSuccess ? Results.NoContent() : ResultHttp.Problem(result.Error!);
            })
            .IsolatedByResourceId(ExpenseProbe);

        app.MapGet("/api/expense-categories", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetExpenseCategories(), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPost("/api/expense-categories", async (ExpenseCategoryRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new AddExpenseCategory(body.Name), ct)).ToHttp())
            .CurrentTenantOnly();

        app.MapPut("/api/expense-categories/{id:guid}", async (Guid id, ExpenseCategoryRenameRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RenameExpenseCategory(id, body.Version, body.Name), ct)).ToHttp())
            .IsolatedByResourceId(CategoryProbe);

        app.MapDelete("/api/expense-categories/{id:guid}", async (Guid id, [FromBody] VersionRequest body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteExpenseCategory(id, body.Version), ct)).ToHttp())
            .IsolatedByResourceId(CategoryProbe);

        return app;
    }
}
