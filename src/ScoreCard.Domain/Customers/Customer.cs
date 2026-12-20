using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Customers;

/// <summary>A light customer card: the anchor of quotes and jobs (docs/domain.md, Müşteri). Not a CRM record.</summary>
public sealed class Customer : ITenantOwned
{
    public const int TitleMaxLength = 200;
    public const int ContactMaxLength = 200;

    private Customer(Guid id, Guid tenantId, string title, string? contact, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        Title = title;
        NormalizedTitle = NormalizeTitle(title);
        Contact = contact;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Title { get; private set; }

    /// <summary>Unique per tenant: one customer per title, whatever the case, İ/ı or surrounding spaces.</summary>
    public string NormalizedTitle { get; private set; }

    public string? Contact { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// Trim, dotless ı folded to i, invariant upper case, dotted İ folded to I — so i, ı, I and İ all
    /// compare equal (Known traps: no culture-sensitive casing; the invariant mapping leaves ı and İ alone).
    /// </summary>
    public static string NormalizeTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        return title.Trim().Replace('ı', 'i').ToUpperInvariant().Replace('İ', 'I');
    }

    public static Result<Customer> Create(Guid id, Guid tenantId, string? title, string? contact, DateTimeOffset createdAt)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Error.Validation("customerTitle", "Müşteri unvanı boş olamaz.");
        }

        if (trimmed.Length > TitleMaxLength)
        {
            return Error.Validation("customerTitle", "Müşteri unvanı en fazla 200 karakter olabilir.");
        }

        var trimmedContact = string.IsNullOrWhiteSpace(contact) ? null : contact.Trim();
        if (trimmedContact is { Length: > ContactMaxLength })
        {
            return Error.Validation("customerContact", "İletişim bilgisi en fazla 200 karakter olabilir.");
        }

        return new Customer(id, tenantId, trimmed, trimmedContact, createdAt);
    }
}
