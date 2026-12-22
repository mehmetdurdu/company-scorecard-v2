using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;

namespace ScoreCard.Application.Customers;

/// <summary>The customer an opening names: an existing one of the caller's organization, or a new one added on the spot.</summary>
public sealed record CustomerPick(Guid Id, Customer? Created);

/// <summary>
/// "Pick an existing customer or add a new one" — one rule for every form that opens something for a
/// customer (spec 0002 Requirement 1, spec 0003 Requirement 2): the title rule ignores case, İ/ı and
/// surrounding spaces, and an existing customer is suggested instead of a duplicate.
/// </summary>
internal static class CustomerChoice
{
    /// <summary>The customer part's field errors, without the database: none chosen, both given, an invalid new title or contact.</summary>
    public static Error? CheckFields(Guid? customerId, string? newTitle, string? newContact)
    {
        if (customerId is null && string.IsNullOrWhiteSpace(newTitle))
        {
            return Error.Validation("customer", "Bir müşteri seçin ya da yeni müşteri ekleyin.");
        }

        if (customerId is not null && !string.IsNullOrWhiteSpace(newTitle))
        {
            return Error.Validation("customerTitle", "Mevcut müşteri seçildiğinde yeni müşteri unvanı verilmez.");
        }

        return customerId is null && Customer.Create(Guid.Empty, Guid.Empty, newTitle, newContact, default) is { IsSuccess: false } invalid
            ? invalid.Error
            : null;
    }

    /// <summary>
    /// Resolves the pick: another organization's customer is "not found" (its existence never leaks); a new
    /// title that matches an existing customer is a conflict naming that customer.
    /// </summary>
    public static async Task<Result<CustomerPick>> ResolveAsync(
        IAppDbContext db, ICurrentUser user, Guid? customerId, string? newTitle, string? newContact, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (customerId is { } existingId)
        {
            return await db.Customers.AnyAsync(c => c.Id == existingId, cancellationToken).ConfigureAwait(false)
                ? new CustomerPick(existingId, null)
                : Error.NotFound("customer/not-found");
        }

        var created = Customer.Create(Guid.CreateVersion7(), user.TenantId, newTitle, newContact, now);
        if (!created.IsSuccess)
        {
            return created.Error!;
        }

        if (await DuplicateOfAsync(db, created.Value.NormalizedTitle, cancellationToken).ConfigureAwait(false) is { } duplicate)
        {
            return duplicate;
        }

        return new CustomerPick(created.Value.Id, created.Value);
    }

    /// <summary>Adds a picked new customer and its event line to the unit of work (nothing for an existing one).</summary>
    public static void AddIfNew(IAppDbContext db, CustomerPick pick, ICurrentUser user, DateTimeOffset now)
    {
        if (pick.Created is not { } customer)
        {
            return;
        }

        db.Customers.Add(customer);
        db.EventLog.Add(EventLogEntry.Create(
            customer.TenantId, "customer", customer.Id, "customer.created", user.UserId, now,
            JsonSerializer.Serialize(new { title = customer.Title })));
    }

    /// <summary>The conflict for a title that already exists in the organization, or null.</summary>
    public static async Task<Error?> DuplicateOfAsync(IAppDbContext db, string normalizedTitle, CancellationToken cancellationToken)
    {
        var existing = await db.Customers.AsNoTracking()
            .Where(c => c.NormalizedTitle == normalizedTitle)
            .Select(c => c.Title)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return existing is null
            ? null
            : Error.Conflict("customer/duplicate", $"\"{existing}\" zaten kayıtlı. Mevcut müşteriyi seçin.") with
            {
                FieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["customerTitle"] = [existing] },
            };
    }
}
