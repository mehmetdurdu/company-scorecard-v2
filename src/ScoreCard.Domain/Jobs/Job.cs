using ScoreCard.Domain.Common;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Domain.Jobs;

/// <summary>
/// A contract (docs/domain.md, İş): opened from a won quote or directly. Its contract amount never
/// changes once opened (spec 0003, Requirement 6); its status follows BR-4 and a final job never
/// changes again. A job opened from a quote stays bound to it: one quote, at most one job (BR-3).
/// </summary>
public sealed class Job : ITenantOwned
{
    public const int TitleMaxLength = 200;
    public const int CancelNoteMaxLength = 2000;

    // For materialization from storage only.
    private Job()
    {
        Number = string.Empty;
        Title = string.Empty;
    }

    private Job(
        Guid id, Guid tenantId, JobNumber number, string title, Guid customerId, Guid? sourceQuoteId, Money amount,
        DateOnly startDate, DateTimeOffset now, Guid actorUserId)
    {
        Id = id;
        TenantId = tenantId;
        Sequence = number.Sequence;
        Number = number.ToString();
        Title = title;
        CustomerId = customerId;
        SourceQuoteId = sourceQuoteId;
        ContractAmount = amount;
        StartDate = startDate;
        Status = JobStatus.Active;
        CreatedBy = actorUserId;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public int Sequence { get; private set; }

    /// <summary>İŞ-NNN; never changes.</summary>
    public string Number { get; private set; }

    public string Title { get; private set; }

    public Guid CustomerId { get; private set; }

    /// <summary>The won quote the job was opened from; null for a direct job.</summary>
    public Guid? SourceQuoteId { get; private set; }

    public Money ContractAmount { get; private set; }

    public DateOnly StartDate { get; private set; }

    public JobStatus Status { get; private set; }

    public string? CancelNote { get; private set; }

    /// <summary>The day the job reached a final status (organization time zone); written once.</summary>
    public DateOnly? ClosedOn { get; private set; }

    public Guid? ClosedBy { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The revenue plan's template; null until a plan is set (spec 0004).</summary>
    public AllocationTemplate? RevenuePlanTemplate { get; private set; }

    /// <summary>N of an equal-installment plan, kept so an unchanged plan keeps its template when edited (G2).</summary>
    public int? RevenuePlanInstallments { get; private set; }

    /// <summary>The first period the template was applied from (one-time and equal installments).</summary>
    public Period? RevenuePlanFirstPeriod { get; private set; }

    /// <summary>
    /// Raised by one on every plan save, whatever the clock says: the job row changes on every save, so its
    /// version does too and a save based on an older version is refused (Requirement 10; plan R2).
    /// </summary>
    public int RevenuePlanRevision { get; private set; }

    public DateTimeOffset? RevenuePlanUpdatedAt { get; private set; }

    public Guid? RevenuePlanUpdatedBy { get; private set; }

    public bool HasRevenuePlan => RevenuePlanRevision > 0;

    /// <summary>Row version (optimistic concurrency): a write based on an older version is refused (Requirement 9).</summary>
    public uint Version { get; private set; }

    public JobNumber JobNumber => new(Sequence);

    /// <summary>
    /// Every field error of an opening at once (Requirement 14: one submission shows them all). The amount
    /// is checked by <see cref="Money.Create"/>; pass its failure here so it joins the others.
    /// </summary>
    public static Error? CheckFields(string? title, DateOnly? startDate, DateOnly today, Error? amountError = null)
    {
        var errors = new List<Error>();
        if (CheckTitle(title) is { IsSuccess: false } titleResult)
        {
            errors.Add(titleResult.Error!);
        }

        if (JobStartDate.Check(startDate, today) is { IsSuccess: false } dateResult)
        {
            errors.Add(dateResult.Error!);
        }

        if (amountError is not null)
        {
            errors.Add(amountError);
        }

        return Merge(errors);
    }

    /// <summary>Opens a job from a won quote: its customer, and its last revision's amount (BR-3, Requirement 1).</summary>
    public static Result<Job> FromQuote(
        Guid id, JobNumber number, Quote quote, string? title, DateOnly? startDate, DateOnly today, DateTimeOffset now,
        Guid actorUserId)
    {
        ArgumentNullException.ThrowIfNull(quote);
        if (quote.Status != QuoteStatus.Won)
        {
            return NotWon();
        }

        var effectiveTitle = title ?? quote.Title; // the form starts with the quote's title; the user may change it
        if (CheckFields(effectiveTitle, startDate, today) is { } invalid)
        {
            return invalid;
        }

        return new Job(
            id, quote.TenantId, number, effectiveTitle.Trim(), quote.CustomerId, quote.Id, quote.CurrentAmount,
            startDate!.Value, now, actorUserId);
    }

    /// <summary>Opens a direct job: no quote, the amount entered by the user (Requirement 2).</summary>
    public static Result<Job> Direct(
        Guid id, Guid tenantId, JobNumber number, string? title, Guid customerId, Money amount, DateOnly? startDate,
        DateOnly today, DateTimeOffset now, Guid actorUserId)
    {
        if (CheckFields(title, startDate, today) is { } invalid)
        {
            return invalid;
        }

        return new Job(id, tenantId, number, title!.Trim(), customerId, null, amount, startDate!.Value, now, actorUserId);
    }

    /// <summary>Applies one status action (Requirement 5). Returns the status it left.</summary>
    public Result<JobStatus> Apply(JobAction action, string? note, DateOnly today, DateTimeOffset now, Guid actorUserId)
    {
        if (Status.IsFinal())
        {
            return Closed();
        }

        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        JobStatus? to = action switch
        {
            JobAction.Complete => JobStatus.Completed,
            JobAction.Cancel => JobStatus.Cancelled,
            _ => null,
        };
        if (to is null)
        {
            return Error.BusinessRule("job/invalid-transition", "İş bu durumdayken bu işlem yapılamaz.");
        }

        if (trimmedNote is not null && to != JobStatus.Cancelled)
        {
            return Error.Validation("note", "Not yalnız iptalde girilir.");
        }

        if (trimmedNote is { Length: > CancelNoteMaxLength })
        {
            return Error.Validation("note", "İptal notu en fazla 2.000 karakter olabilir.");
        }

        var from = Status;
        Status = to.Value;
        CancelNote = trimmedNote;
        ClosedOn = today;
        ClosedBy = actorUserId;
        UpdatedAt = now;
        return from;
    }

    /// <summary>
    /// Sets or replaces the revenue plan (spec 0004, Requirements 1–6, 8; spec 0005, Requirement 6). A final job's plan
    /// never changes; the lines must pass every line rule and sum to the contract amount; a plan whose pending lines
    /// differ from what its template makes for the amount left to plan is kept as manual (G2). Collected lines
    /// (<paramref name="collectedLines"/>) are locked: each must come back exactly once, by its id, with the same period
    /// and amount; no other line may carry an id (plan check round 1, M-4). Returns the accepted lines in plan order —
    /// period, a collected line before a pending one, then entry order (L-3) — and whether the save is a past-period
    /// correction (G3). The caller keeps the collected lines and replaces the pending ones.
    /// </summary>
    public Result<RevenuePlanChange> SetRevenuePlan(
        AllocationTemplate? template, int? installments, Period? firstPeriod, IReadOnlyList<PlanLineInput>? lines,
        IReadOnlyList<PlanLine> currentLines, DateOnly today, DateTimeOffset now, Guid actorUserId,
        IReadOnlyList<CollectedLine>? collectedLines = null)
    {
        ArgumentNullException.ThrowIfNull(currentLines);
        if (Status.IsFinal())
        {
            return Closed();
        }

        if (template is not { } chosen || !Enum.IsDefined(chosen))
        {
            return Error.Validation("template", "Dağıtım şablonu seçin.");
        }

        var collected = collectedLines ?? [];
        if (CheckCollectedLines(lines, collected) is { } locked)
        {
            return locked;
        }

        var checkedLines = Allocation.CheckLines(lines, ContractAmount, StartDate);
        if (!checkedLines.IsSuccess)
        {
            return checkedLines.Error!;
        }

        var ordered = lines!
            .Select((l, i) => (Line: new PlanLine(l.Period!.Value, l.Amount!.Value), l.Id, Index: i))
            .OrderBy(x => x.Line.Period)
            .ThenBy(x => x.Id is null ? 1 : 0)
            .ThenBy(x => x.Index)
            .ToList();
        var accepted = ordered.Select(x => x.Line).ToList();
        var pending = ordered.Where(x => x.Id is null).Select(x => x.Line).ToList();
        var left = ContractAmount.Amount - collected.Sum(c => c.Amount);
        var effective = chosen;
        if (chosen != AllocationTemplate.Manual)
        {
            var made = pending.Count == 0
                ? null
                : Allocation.FromTemplate(chosen, left, installments, firstPeriod, StartDate);
            if (made is not { IsSuccess: true } || !made.Value.SequenceEqual(pending))
            {
                effective = AllocationTemplate.Manual; // edited after the template made them (G2)
            }
        }

        var isFirst = !HasRevenuePlan;
        var pastPeriods = isFirst ? [] : PastPeriodsTouched(currentLines, accepted, Period.From(today));

        RevenuePlanTemplate = effective;
        RevenuePlanInstallments = effective == AllocationTemplate.EqualInstallments ? installments : null;
        RevenuePlanFirstPeriod = effective == AllocationTemplate.Manual ? null : (pending.Count > 0 ? pending[0] : accepted[0]).Period;
        RevenuePlanRevision++;
        RevenuePlanUpdatedAt = now;
        RevenuePlanUpdatedBy = actorUserId;
        UpdatedAt = now;
        return new RevenuePlanChange(effective, accepted, isFirst, pastPeriods, ordered.Select(x => x.Id).ToList());
    }

    /// <summary>
    /// A collection or its undo was recorded on one of this job's lines (spec 0005, Requirements 1, 4, 7, 10). A cancelled
    /// job takes none; a completed one does (S7). The job row changes on every collection, so its version moves and an
    /// open form or plan editor based on the old one is refused (plan R2). The plan's "son değişiklik" stays (A-1).
    /// </summary>
    public Error? RecordCollection(DateTimeOffset now)
    {
        if (Status == JobStatus.Cancelled)
        {
            return Cancelled();
        }

        RevenuePlanRevision++;
        UpdatedAt = now;
        return null;
    }

    private static Error? CheckCollectedLines(IReadOnlyList<PlanLineInput>? lines, IReadOnlyList<CollectedLine> collected)
    {
        var sent = lines?.Where(l => l.Id is not null).ToList() ?? [];
        var byId = collected.ToDictionary(c => c.Id);
        var seen = new HashSet<Guid>();
        foreach (var line in sent)
        {
            if (!byId.TryGetValue(line.Id!.Value, out var stored)
                || !seen.Add(stored.Id)
                || line.Period != stored.Period
                || line.Amount != stored.Amount)
            {
                return CollectedLineLocked();
            }
        }

        return seen.Count == collected.Count ? null : CollectedLineLocked();
    }

    /// <summary>
    /// G3: the periods before the current month where the old and the new lines differ — a line added, removed, or
    /// its amount or period changed (multiset difference of (period, amount)). A mere reorder touches nothing.
    /// </summary>
    public static IReadOnlyList<Period> PastPeriodsTouched(
        IReadOnlyList<PlanLine> before, IReadOnlyList<PlanLine> after, Period currentMonth)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var counts = new Dictionary<PlanLine, int>();
        foreach (var line in before)
        {
            counts[line] = counts.GetValueOrDefault(line) + 1;
        }

        foreach (var line in after)
        {
            counts[line] = counts.GetValueOrDefault(line) - 1;
        }

        return counts
            .Where(kv => kv.Value != 0 && kv.Key.Period < currentMonth)
            .Select(kv => kv.Key.Period)
            .Distinct()
            .Order()
            .ToList();
    }

    public static Error NotWon() => Error.BusinessRule("job/quote-not-won", "Bu teklif kazanılmış değil.");

    public static Error Closed() => Error.BusinessRule("job/closed", "İş sonuçlanmış, değiştirilemez.");

    public static Error Cancelled() => Error.BusinessRule("job/cancelled", "İş iptal edilmiş, tahsilat işlenemez.");

    public static Error CollectedLineLocked() =>
        Error.BusinessRule("job/collected-line-locked", "Tahsil edilmiş satır değiştirilemez.");

    private static Result<string> CheckTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Error.Validation("title", "Başlık boş olamaz.");
        }

        return trimmed.Length > TitleMaxLength
            ? Error.Validation("title", "Başlık en fazla 200 karakter olabilir.")
            : trimmed;
    }

    /// <summary>Joins field errors into one validation error; null when there is none.</summary>
    public static Error? Merge(IReadOnlyCollection<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            return null;
        }

        if (errors.Count == 1)
        {
            return errors.First();
        }

        var fields = errors
            .SelectMany(e => e.FieldErrors ?? new Dictionary<string, string[]>(StringComparer.Ordinal))
            .GroupBy(kv => kv.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.SelectMany(kv => kv.Value).ToArray(), StringComparer.Ordinal);
        return Error.Validation("title", string.Empty) with { FieldErrors = fields };
    }
}
