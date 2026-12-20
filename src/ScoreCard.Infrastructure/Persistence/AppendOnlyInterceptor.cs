using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Infrastructure.Persistence;

/// <summary>
/// First of two append-only layers (plan R3): refuses to save a change to or a deletion of a revision
/// or an event-log line. The database triggers are the second layer, for SQL outside EF.
/// </summary>
public sealed class AppendOnlyInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Guard(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Guard(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void Guard(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var offender = context.ChangeTracker.Entries()
            .FirstOrDefault(e => e.Entity is QuoteRevision or EventLogEntry
                                 && e.State is EntityState.Modified or EntityState.Deleted);
        if (offender is not null)
        {
            throw new InvalidOperationException(
                $"{offender.Entity.GetType().Name} is append-only: it cannot be {offender.State.ToString().ToLowerInvariant()}.");
        }
    }
}
