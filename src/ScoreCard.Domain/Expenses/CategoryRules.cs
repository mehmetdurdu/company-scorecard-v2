using System.Globalization;
using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Expenses;

/// <summary>
/// The expense category rules (spec 0007, Requirement 7; G4). Pure. The name is trimmed, 1–40 characters, unique in the
/// organization without regard to case under the Turkish rule ("kira" = "KİRA", "İ" = "i", "ı" ≠ "i"); 50 categories
/// at most per organization.
/// </summary>
public static class CategoryRules
{
    public const int NameMaxLength = 40;
    public const int MaxCount = 50;

    /// <summary>
    /// The one place that compares names in Turkish on purpose (plan R4; docs/conventions.md Known traps): everywhere
    /// else the invariant rule stays.
    /// </summary>
    private static readonly TextInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").TextInfo;

    /// <summary>The name as stored: trimmed.</summary>
    public static string Name(string? name) => name?.Trim() ?? string.Empty;

    /// <summary>The uniqueness key: the trimmed name upper-cased under the Turkish rule.</summary>
    public static string Key(string? name) => Turkish.ToUpper(Name(name));

    /// <summary>The name's field rule: null when it is valid.</summary>
    public static Error? Check(string? name)
    {
        var trimmed = Name(name);
        if (trimmed.Length == 0)
        {
            return Error.Validation("name", "Kategori adı zorunlu.");
        }

        return trimmed.Length > NameMaxLength ? Error.Validation("name", "Kategori adı en çok 40 karakter olabilir.") : null;
    }

    public static Error Duplicate() => Error.Validation("name", "Bu adla bir kategori zaten var.", "expense-category/duplicate");

    public static Error LimitReached() =>
        Error.BusinessRule("expense-category/limit", "Kurum başına en çok 50 kategori olur.");

    public static Error InUse() =>
        Error.BusinessRule("expense-category/in-use", "Kullanılan kategori silinemez.");
}
