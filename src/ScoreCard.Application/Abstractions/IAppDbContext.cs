using Microsoft.EntityFrameworkCore;
using ScoreCard.Domain.Organizations;

namespace ScoreCard.Application.Abstractions;

/// <summary>
/// The persistence seam (AD-2 exception). Every set is tenant-filtered by the implementation; a
/// handler never filters by tenant itself and never calls IgnoreQueryFilters (Known traps).
/// </summary>
public interface IAppDbContext
{
    DbSet<Organization> Organizations { get; }
}
