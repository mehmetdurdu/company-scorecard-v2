using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Expenses;

/// <summary>A rename that changed the name: before and after.</summary>
public sealed record CategoryRename(string OldName, string NewName);

/// <summary>
/// An expense category the organization defines (docs/domain.md, Gider kategorisi; spec 0007, Requirement 7). A new name
/// shows on the category's past expenses too: an expense holds the category's id, not its name.
/// </summary>
public sealed class ExpenseCategory : ITenantOwned
{
    // For materialization from storage only.
    private ExpenseCategory()
    {
        Name = string.Empty;
        NameKey = string.Empty;
    }

    private ExpenseCategory(Guid id, Guid tenantId, string name, DateTimeOffset now)
    {
        Id = id;
        TenantId = tenantId;
        Name = CategoryRules.Name(name);
        NameKey = CategoryRules.Key(name);
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    /// <summary>The uniqueness key (<see cref="CategoryRules.Key"/>); a unique index holds it per organization.</summary>
    public string NameKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Row version (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    /// <summary>A new category from a name that passed <see cref="CategoryRules.Check"/>.</summary>
    public static ExpenseCategory Create(Guid id, Guid tenantId, string name, DateTimeOffset now) => new(id, tenantId, name, now);

    /// <summary>Renames to a name that passed <see cref="CategoryRules.Check"/>; null when it is the same name.</summary>
    public CategoryRename? Rename(string name)
    {
        var trimmed = CategoryRules.Name(name);
        if (string.Equals(trimmed, Name, StringComparison.Ordinal))
        {
            return null;
        }

        var old = Name;
        Name = trimmed;
        NameKey = CategoryRules.Key(trimmed);
        return new CategoryRename(old, trimmed);
    }
}
