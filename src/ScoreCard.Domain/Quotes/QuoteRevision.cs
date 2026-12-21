using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Quotes;

/// <summary>
/// One version of a quote (R0, R1, …). Append-only (BR-1): never changed or deleted once written;
/// the persistence layer refuses updates and deletes as well.
/// </summary>
public sealed class QuoteRevision : ITenantOwned
{
    public const int ScopeNoteMaxLength = 2000;

    private QuoteRevision(
        Guid id, Guid tenantId, Guid quoteId, int number, Money amount, string? scopeNote,
        DateOnly createdOn, DateTimeOffset createdAt, Guid createdBy)
    {
        Id = id;
        TenantId = tenantId;
        QuoteId = quoteId;
        Number = number;
        Amount = amount;
        ScopeNote = scopeNote;
        CreatedOn = createdOn;
        CreatedAt = createdAt;
        CreatedBy = createdBy;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid QuoteId { get; private set; }

    /// <summary>0 for R0, 1 for R1, … — unique per quote.</summary>
    public int Number { get; private set; }

    public Money Amount { get; private set; }

    public string? ScopeNote { get; private set; }

    /// <summary>The revision date in the organization's time zone.</summary>
    public DateOnly CreatedOn { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public string Label => $"R{Number}";

    internal static Result<QuoteRevision> Create(
        Guid tenantId, Guid quoteId, int number, Money amount, string? scopeNote,
        DateOnly createdOn, DateTimeOffset createdAt, Guid createdBy)
    {
        var note = string.IsNullOrWhiteSpace(scopeNote) ? null : scopeNote.Trim();
        if (note is { Length: > ScopeNoteMaxLength })
        {
            return Error.Validation("scopeNote", "Kapsam notu en fazla 2.000 karakter olabilir.");
        }

        return new QuoteRevision(Guid.CreateVersion7(), tenantId, quoteId, number, amount, note, createdOn, createdAt, createdBy);
    }
}
