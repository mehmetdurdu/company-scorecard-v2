namespace ScoreCard.Domain.Common;

public enum ErrorKind
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    BusinessRule,
    LockedOut,
}

/// <summary>An expected failure (docs/conventions.md, Error handling). Code is stable and machine-readable.</summary>
public sealed record Error(string Code, string Message, ErrorKind Kind)
{
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static Error NotFound(string code = "not-found") => new(code, "Kayıt bulunamadı.", ErrorKind.NotFound);

    public static Error Unauthorized(string code = "auth/unauthenticated") =>
        new(code, "Bu işlem için giriş yapmanız gerekiyor.", ErrorKind.Unauthorized);

    public static Error Forbidden(string code = "auth/forbidden") =>
        new(code, "Bu işlem için yetkiniz yok.", ErrorKind.Forbidden);

    /// <summary>One invalid field; the message is shown under that field (S-6, S-7).</summary>
    public static Error Validation(string field, string message, string code = "validation") =>
        new(code, "Girilen bilgiler geçersiz.", ErrorKind.Validation)
        {
            FieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] },
        };

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorKind.BusinessRule);
}
