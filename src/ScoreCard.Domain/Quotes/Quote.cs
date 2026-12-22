using ScoreCard.Domain.Common;

namespace ScoreCard.Domain.Quotes;

/// <summary>
/// A versioned sales quote (docs/domain.md, Teklif). Its current amount is its last revision's
/// (BR-1); its status follows the state machine of BR-2; a final quote never changes again.
/// </summary>
public sealed class Quote : ITenantOwned
{
    public const int TitleMaxLength = 200;

    private readonly List<QuoteRevision> _revisions = [];

    // For materialization from storage only.
    private Quote()
    {
        Number = string.Empty;
        Title = string.Empty;
    }

    private Quote(
        Guid id, Guid tenantId, QuoteNumber number, string title, Guid customerId, Guid ownerUserId,
        DateOnly validUntil, DateOnly createdOn, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        Year = number.Year;
        Sequence = number.Sequence;
        Number = number.ToString();
        Title = title;
        CustomerId = customerId;
        OwnerUserId = ownerUserId;
        ValidUntil = validUntil;
        Status = QuoteStatus.Draft;
        CreatedOn = createdOn;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public int Year { get; private set; }

    public int Sequence { get; private set; }

    /// <summary>TKF-YYYY-NNN; never changes.</summary>
    public string Number { get; private set; }

    public string Title { get; private set; }

    public Guid CustomerId { get; private set; }

    /// <summary>The responsible user (sorumlu): an Owner or Sales user of the same organization.</summary>
    public Guid OwnerUserId { get; private set; }

    public DateOnly ValidUntil { get; private set; }

    public QuoteStatus Status { get; private set; }

    public LossReason? LossReason { get; private set; }

    /// <summary>Creation date in the organization's time zone; the age of an open quote counts from it.</summary>
    public DateOnly CreatedOn { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Last change of any kind (revision, status, owner); orders the pipeline.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The day the quote reached a final status (organization time zone); written once.</summary>
    public DateOnly? ClosedOn { get; private set; }

    public IReadOnlyList<QuoteRevision> Revisions => _revisions;

    /// <summary>Row version (optimistic concurrency): a write based on an older version is refused (Requirement 8).</summary>
    public uint Version { get; private set; }

    public Money CurrentAmount => _revisions.MaxBy(r => r.Number)!.Amount;

    public static Result<Quote> Open(
        Guid id, Guid tenantId, QuoteNumber number, string? title, Guid customerId, Guid ownerUserId,
        DateOnly validUntil, Money amount, string? scopeNote, DateOnly today, DateTimeOffset now, Guid actorUserId)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Error.Validation("title", "Başlık boş olamaz.");
        }

        if (trimmed.Length > TitleMaxLength)
        {
            return Error.Validation("title", "Başlık en fazla 200 karakter olabilir.");
        }

        if (validUntil < today)
        {
            return Error.Validation("validUntil", "Geçerlilik tarihi bugünden önce olamaz.");
        }

        var quote = new Quote(id, tenantId, number, trimmed, customerId, ownerUserId, validUntil, today, now);
        var r0 = QuoteRevision.Create(tenantId, id, 0, amount, scopeNote, today, now, actorUserId);
        if (!r0.IsSuccess)
        {
            return r0.Error!;
        }

        quote._revisions.Add(r0.Value);
        return quote;
    }

    public bool IsExpired(DateOnly today) => IsExpired(Status, ValidUntil, today);

    /// <summary>An open quote is expired from the day after its validity date; the validity date itself is still valid (AC-8).</summary>
    public static bool IsExpired(QuoteStatus status, DateOnly validUntil, DateOnly today) => status.IsOpen() && validUntil < today;

    /// <summary>Appends the next revision; only in TASLAK or REVİZYONDA (Requirement 4).</summary>
    public Result<QuoteRevision> AddRevision(Money amount, string? scopeNote, DateOnly today, DateTimeOffset now, Guid actorUserId)
    {
        if (Status.IsFinal())
        {
            return Closed();
        }

        if (Status is not (QuoteStatus.Draft or QuoteStatus.InRevision))
        {
            return Error.BusinessRule("quote/revision-not-allowed", "Gönderilmiş teklife revizyon eklemek için önce \"Revizyona al\".");
        }

        var next = _revisions.Max(r => r.Number) + 1;
        var revision = QuoteRevision.Create(TenantId, Id, next, amount, scopeNote, today, now, actorUserId);
        if (!revision.IsSuccess)
        {
            return revision;
        }

        _revisions.Add(revision.Value);
        UpdatedAt = now;
        return revision;
    }

    /// <summary>Applies one status action (Requirement 5). Returns the status it left.</summary>
    public Result<QuoteStatus> Apply(QuoteAction action, LossReason? lossReason, DateOnly today, DateTimeOffset now)
    {
        if (Status.IsFinal())
        {
            return Closed();
        }

        var from = Status;
        QuoteStatus? to = (action, from) switch
        {
            (QuoteAction.Send, QuoteStatus.Draft or QuoteStatus.InRevision) => QuoteStatus.Sent,
            (QuoteAction.StartRevision, QuoteStatus.Sent) => QuoteStatus.InRevision,
            (QuoteAction.Win, QuoteStatus.Sent or QuoteStatus.InRevision) => QuoteStatus.Won,
            (QuoteAction.Lose, QuoteStatus.Sent or QuoteStatus.InRevision) => QuoteStatus.Lost,
            (QuoteAction.Abandon, _) => QuoteStatus.Abandoned,
            _ => null,
        };
        if (to is null)
        {
            return Error.BusinessRule("quote/invalid-transition", "Teklif bu durumdayken bu işlem yapılamaz.");
        }

        if (to == QuoteStatus.Lost && lossReason is null)
        {
            return Error.Validation("lossReason", "Kaybedilen teklif için neden seçin.");
        }

        Status = to.Value;
        LossReason = to == QuoteStatus.Lost ? lossReason : null;
        if (Status.IsFinal())
        {
            ClosedOn = today;
        }

        UpdatedAt = now;
        return from;
    }

    /// <summary>Changes the responsible user; open quotes only (G2). Who may do it is the caller's rule.</summary>
    public Result<Guid> Reassign(Guid newOwnerUserId, DateTimeOffset now)
    {
        if (Status.IsFinal())
        {
            return Closed();
        }

        var previous = OwnerUserId;
        OwnerUserId = newOwnerUserId;
        UpdatedAt = now;
        return previous;
    }

    private static Error Closed() =>
        Error.BusinessRule("quote/closed", "Teklif sonuçlanmış, değiştirilemez.");
}
