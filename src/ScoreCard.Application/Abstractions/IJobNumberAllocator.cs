using ScoreCard.Domain.Jobs;

namespace ScoreCard.Application.Abstractions;

/// <summary>Allocates the next İŞ-NNN number of the caller's organization; never reset by the year (spec 0003, Requirement 3).</summary>
public interface IJobNumberAllocator
{
    Task<JobNumber> NextAsync(CancellationToken cancellationToken);
}
