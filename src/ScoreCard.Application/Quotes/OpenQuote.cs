using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Quotes;

/// <summary>
/// Opens a quote in TASLAK with R0 (Requirement 2). The customer is an existing one
/// (<see cref="CustomerId"/>) or a new one added on the spot (<see cref="NewCustomerTitle"/>, Requirement 1).
/// Sales is always the responsible user; Owner may pick an Owner or Sales user (default: itself).
/// </summary>
public sealed record OpenQuote(
    Guid? CustomerId,
    string? NewCustomerTitle,
    string? NewCustomerContact,
    string? Title,
    decimal Amount,
    string? ScopeNote,
    DateOnly? ValidUntil,
    Guid? OwnerUserId) : ICommand<Result<QuoteDetailDto>>, IAuthorizedRequest
{
    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Writers;
}

internal sealed class OpenQuoteValidator : AbstractValidator<OpenQuote>
{
    public OpenQuoteValidator()
    {
        RuleFor(x => x.CustomerId)
            .NotNull()
            .When(x => string.IsNullOrWhiteSpace(x.NewCustomerTitle))
            .OverridePropertyName("customer")
            .WithMessage("Bir müşteri seçin ya da yeni müşteri ekleyin.");
        RuleFor(x => x.NewCustomerTitle)
            .Empty()
            .When(x => x.CustomerId is not null)
            .OverridePropertyName("customerTitle")
            .WithMessage("Mevcut müşteri seçildiğinde yeni müşteri unvanı verilmez.");
    }
}

public sealed class OpenQuoteHandler(
    IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock, IQuoteNumberAllocator numbers)
    : ICommandHandler<OpenQuote, Result<QuoteDetailDto>>
{
    public async ValueTask<Result<QuoteDetailDto>> Handle(OpenQuote command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var owner = await ResolveOwnerAsync(command.OwnerUserId, cancellationToken).ConfigureAwait(false);
        if (!owner.IsSuccess)
        {
            return owner.Error!;
        }

        var amount = Money.Create(command.Amount);
        if (!amount.IsSuccess)
        {
            return amount.Error!;
        }

        Customer? newCustomer = null;
        Guid customerId;
        if (command.CustomerId is { } existingId)
        {
            if (!await db.Customers.AnyAsync(c => c.Id == existingId, cancellationToken).ConfigureAwait(false))
            {
                return Error.NotFound("customer/not-found");
            }

            customerId = existingId;
        }
        else
        {
            var created = Customer.Create(Guid.CreateVersion7(), currentUser.TenantId, command.NewCustomerTitle, command.NewCustomerContact, now.Now);
            if (!created.IsSuccess)
            {
                return created.Error!;
            }

            if (await DuplicateOfAsync(created.Value.NormalizedTitle, cancellationToken).ConfigureAwait(false) is { } duplicate)
            {
                return duplicate;
            }

            newCustomer = created.Value;
            customerId = newCustomer.Id;
        }

        var validUntil = command.ValidUntil ?? now.Today.AddDays(30);
        if (validUntil < now.Today)
        {
            return Error.Validation("validUntil", "Geçerlilik tarihi bugünden önce olamaz.");
        }

        var quote = Quote.Open(
            Guid.CreateVersion7(), currentUser.TenantId, new QuoteNumber(now.Today.Year, 1), command.Title, customerId,
            owner.Value, validUntil, amount.Value, command.ScopeNote, now.Today, now.Now, currentUser.UserId);
        if (!quote.IsSuccess)
        {
            return quote.Error!;
        }

        // Validated first, numbered last: an invalid request burns no number.
        var number = await numbers.NextAsync(now.Today.Year, cancellationToken).ConfigureAwait(false);
        var numbered = Quote.Open(
            quote.Value.Id, currentUser.TenantId, number, command.Title, customerId,
            owner.Value, validUntil, amount.Value, command.ScopeNote, now.Today, now.Now, currentUser.UserId).Value;

        if (newCustomer is not null)
        {
            db.Customers.Add(newCustomer);
            db.EventLog.Add(EventLogEntry.Create(
                newCustomer.TenantId, "customer", newCustomer.Id, "customer.created", currentUser.UserId, now.Now,
                System.Text.Json.JsonSerializer.Serialize(new { title = newCustomer.Title })));
        }

        db.Quotes.Add(numbered);
        db.EventLog.Add(QuoteEvents.Of(numbered, "quote.opened", currentUser, now.Now, new
        {
            number = numbered.Number,
            revision = "R0",
            amount = numbered.CurrentAmount.Amount,
            owner = numbered.OwnerUserId,
        }));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException) when (newCustomer is not null)
        {
            // Someone added the same customer title in the meantime (unique index): same answer as above.
            var duplicate = await DuplicateOfAsync(newCustomer.NormalizedTitle, CancellationToken.None).ConfigureAwait(false);
            if (duplicate is null)
            {
                throw;
            }

            return duplicate;
        }

        return (await QuoteDetails.LoadAsync(db, currentUser, numbered.Id, now.Today, cancellationToken).ConfigureAwait(false))!;
    }

    private async Task<Result<Guid>> ResolveOwnerAsync(Guid? requested, CancellationToken cancellationToken)
    {
        if (currentUser.Role != Role.Owner)
        {
            // Sales opens its own quotes only; naming someone else is not its call.
            return requested is null || requested == currentUser.UserId ? currentUser.UserId : Error.Forbidden();
        }

        var ownerId = requested ?? currentUser.UserId;
        return await ResponsibleUsers.CheckAsync(db, ownerId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Error?> DuplicateOfAsync(string normalizedTitle, CancellationToken cancellationToken)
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

/// <summary>A quote's responsible user must be an Owner or Sales user of the caller's organization.</summary>
internal static class ResponsibleUsers
{
    public static async Task<Result<Guid>> CheckAsync(IAppDbContext db, Guid userId, CancellationToken cancellationToken)
    {
        var role = await db.TenantUsers
            .Where(u => u.Id == userId)
            .Select(u => (Role?)u.Role)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (role is null)
        {
            return Error.NotFound("user/not-found"); // another organization's user: existence never leaks
        }

        return QuoteAccess.ResponsibleRoles.Contains(role.Value)
            ? userId
            : Error.Validation("ownerUserId", "Sorumlu yalnız sahip ya da satış rolündeki bir kullanıcı olabilir.");
    }
}
