using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Expenses;

/// <summary>An expense's values (spec 0007, Requirement 6): what the event log keeps as old and new.</summary>
public sealed record ExpenseSnapshot(DateOnly Date, Guid CategoryId, string Description, decimal Amount);

/// <summary>An edit that changed something: the values before and after.</summary>
public sealed record ExpenseChange(ExpenseSnapshot Old, ExpenseSnapshot New);

/// <summary>
/// A one-time expense of the organization (docs/domain.md, Gider; spec 0007, Requirements 3–5): a date, a category, a
/// description and an amount. Deleted for good (G3); its old values stay in the event log. Its version moves on every
/// write, so a write based on an older one is refused (Requirement 12).
/// </summary>
public sealed class Expense : ITenantOwned
{
    // For materialization from storage only.
    private Expense()
    {
        Description = string.Empty;
    }

    private Expense(Guid id, Guid tenantId, ExpenseSnapshot values, DateTimeOffset now, Guid actorUserId)
    {
        Id = id;
        TenantId = tenantId;
        Date = values.Date;
        CategoryId = values.CategoryId;
        Description = values.Description;
        Amount = values.Amount;
        CreatedAt = now;
        CreatedBy = actorUserId;
        UpdatedAt = now;
        UpdatedBy = actorUserId;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public DateOnly Date { get; private set; }

    public Guid CategoryId { get; private set; }

    public string Description { get; private set; }

    public decimal Amount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid UpdatedBy { get; private set; }

    /// <summary>Row version (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    public ExpenseSnapshot Values => new(Date, CategoryId, Description, Amount);

    /// <summary>A new expense from values that passed <see cref="ExpenseRules.Check"/>.</summary>
    public static Expense Create(Guid id, Guid tenantId, ExpenseSnapshot values, DateTimeOffset now, Guid actorUserId)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new Expense(id, tenantId, values, now, actorUserId);
    }

    /// <summary>
    /// Applies values that passed <see cref="ExpenseRules.Check"/> (Requirement 3). Null when nothing changed: no write,
    /// no event.
    /// </summary>
    public ExpenseChange? Update(ExpenseSnapshot values, DateTimeOffset now, Guid actorUserId)
    {
        ArgumentNullException.ThrowIfNull(values);
        var old = Values;
        if (old == values)
        {
            return null;
        }

        Date = values.Date;
        CategoryId = values.CategoryId;
        Description = values.Description;
        Amount = values.Amount;
        UpdatedAt = now;
        UpdatedBy = actorUserId;
        return new ExpenseChange(old, values);
    }
}
