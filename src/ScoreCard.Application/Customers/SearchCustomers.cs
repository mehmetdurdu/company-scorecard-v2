using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Quotes;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Customers;

public sealed record CustomerOptionDto(Guid Id, string Title, int QuoteCount);

/// <summary>
/// The customer picker of the new-quote form (S-6). <see cref="ExactMatch"/> is the customer whose
/// title equals the search (case, İ/ı and spaces ignored): the form suggests it instead of a duplicate.
/// </summary>
public sealed record CustomerSearchDto(IReadOnlyList<CustomerOptionDto> Options, CustomerOptionDto? ExactMatch);

public sealed record SearchCustomers(string? Query) : IQuery<Result<CustomerSearchDto>>, IAuthorizedRequest
{
    public const int Limit = 10;

    public static IReadOnlyCollection<Role> AllowedRoles => QuoteAccess.Writers;
}

public sealed class SearchCustomersHandler(IAppDbContext db) : IQueryHandler<SearchCustomers, Result<CustomerSearchDto>>
{
    public async ValueTask<Result<CustomerSearchDto>> Handle(SearchCustomers query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var normalized = Customer.NormalizeTitle(query.Query ?? string.Empty);
        var options = await db.Customers.AsNoTracking()
            .Where(c => normalized.Length == 0 || c.NormalizedTitle.Contains(normalized))
            .OrderBy(c => c.Title)
            .Take(SearchCustomers.Limit)
            .Select(c => new CustomerOptionDto(c.Id, c.Title, db.Quotes.Count(q => q.CustomerId == c.Id)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var exact = normalized.Length == 0
            ? null
            : await db.Customers.AsNoTracking()
                .Where(c => c.NormalizedTitle == normalized)
                .Select(c => new CustomerOptionDto(c.Id, c.Title, db.Quotes.Count(q => q.CustomerId == c.Id)))
                .SingleOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        return new CustomerSearchDto(options, exact);
    }
}
