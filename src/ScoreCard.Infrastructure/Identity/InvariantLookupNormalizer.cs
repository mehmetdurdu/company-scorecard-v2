using System.Text;
using Microsoft.AspNetCore.Identity;

namespace ScoreCard.Infrastructure.Identity;

/// <summary>
/// Culture-free e-mail/user-name normalization (spec 0001, G2; Known traps: Turkish İ/ı). Invariant
/// upper-casing maps ı→I but leaves İ (U+0130) untouched, so "SAHİP@…" typed on a Turkish keyboard
/// would miss "sahip@…"; İ is folded to I explicitly.
/// </summary>
public sealed class InvariantLookupNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => Normalize(name);

    public string? NormalizeEmail(string? email) => Normalize(email);

    private static string? Normalize(string? value) =>
        value?.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant().Replace('\u0130', 'I');
}
