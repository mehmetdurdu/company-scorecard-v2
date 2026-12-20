using ScoreCard.Domain.Quotes;

namespace ScoreCard.Application.Abstractions;

/// <summary>Allocates the next TKF-YYYY-NNN number of the caller's organization for a year (Requirement 3).</summary>
public interface IQuoteNumberAllocator
{
    Task<QuoteNumber> NextAsync(int year, CancellationToken cancellationToken);
}
