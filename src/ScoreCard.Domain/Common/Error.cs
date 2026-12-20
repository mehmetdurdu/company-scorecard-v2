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
}
