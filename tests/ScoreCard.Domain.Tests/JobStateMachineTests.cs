using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Domain.Tests;

public class JobStateMachineTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Guid Tenant = Guid.NewGuid();

    private static Money M(decimal amount) => Money.Create(amount).Value;

    private static Quote QuoteIn(QuoteStatus status)
    {
        var q = Quote.Open(Guid.NewGuid(), Tenant, new QuoteNumber(2026, 1), "Depo otomasyonu", Guid.NewGuid(), Actor,
            Today.AddDays(30), M(395_000m), null, Today, Now, Actor).Value;
        if (status is QuoteStatus.Draft)
        {
            return q;
        }

        if (status is QuoteStatus.Abandoned)
        {
            q.Apply(QuoteAction.Abandon, null, Today, Now).IsSuccess.ShouldBeTrue();
            return q;
        }

        q.Apply(QuoteAction.Send, null, Today, Now).IsSuccess.ShouldBeTrue();
        var next = status switch
        {
            QuoteStatus.Sent => (QuoteAction?)null,
            QuoteStatus.InRevision => QuoteAction.StartRevision,
            QuoteStatus.Won => QuoteAction.Win,
            QuoteStatus.Lost => QuoteAction.Lose,
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
        if (next is { } action)
        {
            q.Apply(action, LossReason.Price, Today, Now).IsSuccess.ShouldBeTrue();
        }

        if (status is QuoteStatus.InRevision)
        {
            q.AddRevision(M(380_000m), null, Today, Now, Actor).IsSuccess.ShouldBeTrue();
        }

        q.Status.ShouldBe(status);
        return q;
    }

    private static Job ActiveJob() =>
        Job.Direct(Guid.NewGuid(), Tenant, new JobNumber(1), "Bakım sözleşmesi", Guid.NewGuid(), M(120_000m), Today, Today,
            Now, Actor).Value;

    [Fact]
    public void FromQuote_Won_TakesCustomerAndLastRevisionAmount_Active()
    {
        var quote = QuoteIn(QuoteStatus.Sent);
        quote.Apply(QuoteAction.StartRevision, null, Today, Now).IsSuccess.ShouldBeTrue();
        quote.AddRevision(M(380_000.55m), null, Today, Now, Actor).IsSuccess.ShouldBeTrue();
        quote.Apply(QuoteAction.Win, null, Today, Now).IsSuccess.ShouldBeTrue();

        var job = Job.FromQuote(Guid.NewGuid(), new JobNumber(7), quote, null, Today, Today, Now, Actor).Value;

        job.Status.ShouldBe(JobStatus.Active);
        job.Number.ShouldBe("İŞ-007");
        job.CustomerId.ShouldBe(quote.CustomerId);
        job.ContractAmount.Amount.ShouldBe(380_000.55m);
        job.SourceQuoteId.ShouldBe(quote.Id);
        job.Title.ShouldBe(quote.Title);
        job.TenantId.ShouldBe(quote.TenantId);
        quote.Status.ShouldBe(QuoteStatus.Won);
    }

    [Fact]
    public void FromQuote_TitleMayBeChanged()
    {
        var job = Job.FromQuote(Guid.NewGuid(), new JobNumber(1), QuoteIn(QuoteStatus.Won), "  Depo otomasyonu — sözleşme  ",
            Today.AddDays(-10), Today, Now, Actor).Value;

        job.Title.ShouldBe("Depo otomasyonu — sözleşme");
        job.StartDate.ShouldBe(Today.AddDays(-10));
    }

    [Theory]
    [InlineData(QuoteStatus.Draft)]
    [InlineData(QuoteStatus.Sent)]
    [InlineData(QuoteStatus.InRevision)]
    [InlineData(QuoteStatus.Lost)]
    [InlineData(QuoteStatus.Abandoned)]
    public void FromQuote_NotWon_Rejected(QuoteStatus status)
    {
        var result = Job.FromQuote(Guid.NewGuid(), new JobNumber(1), QuoteIn(status), null, Today, Today, Now, Actor);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("job/quote-not-won");
    }

    [Fact]
    public void Direct_AllFieldErrorsAtOnce()
    {
        var amount = Money.Create(0m);

        var error = Job.CheckFields("   ", null, Today, amount.Error);

        error.ShouldNotBeNull();
        error.Kind.ShouldBe(ErrorKind.Validation);
        error.FieldErrors!.Keys.OrderBy(k => k, StringComparer.Ordinal).ShouldBe(["amount", "startDate", "title"]);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Direct_TitleLimit(int length, bool accepted)
    {
        var result = Job.Direct(Guid.NewGuid(), Tenant, new JobNumber(1), new string('T', length), Guid.NewGuid(), M(1m),
            Today, Today, Now, Actor);

        result.IsSuccess.ShouldBe(accepted);
    }

    [Theory]
    [InlineData(JobAction.Complete, JobStatus.Completed)]
    [InlineData(JobAction.Cancel, JobStatus.Cancelled)]
    public void Transition_FromActive_Allowed_ClosedOnceWithActor(JobAction action, JobStatus expected)
    {
        var job = ActiveJob();
        var closer = Guid.NewGuid();

        var from = job.Apply(action, null, Today.AddDays(3), Now.AddDays(3), closer);

        from.Value.ShouldBe(JobStatus.Active);
        job.Status.ShouldBe(expected);
        job.ClosedOn.ShouldBe(Today.AddDays(3));
        job.ClosedBy.ShouldBe(closer);
        job.UpdatedAt.ShouldBe(Now.AddDays(3));
    }

    [Fact]
    public void Transition_CompleteBeforeStartDate_Allowed()
    {
        var job = Job.Direct(Guid.NewGuid(), Tenant, new JobNumber(1), "İleri tarihli", Guid.NewGuid(), M(10m),
            Today.AddDays(100), Today, Now, Actor).Value;

        job.Apply(JobAction.Complete, null, Today, Now, Actor).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Müşteri vazgeçti  ", "Müşteri vazgeçti")]
    public void Cancel_NoteOptional_Trimmed(string? note, string? stored)
    {
        var job = ActiveJob();

        job.Apply(JobAction.Cancel, note, Today, Now, Actor).IsSuccess.ShouldBeTrue();

        job.CancelNote.ShouldBe(stored);
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void Cancel_NoteLimit(int length, bool accepted)
    {
        var job = ActiveJob();

        var result = job.Apply(JobAction.Cancel, new string('n', length), Today, Now, Actor);

        result.IsSuccess.ShouldBe(accepted);
        job.Status.ShouldBe(accepted ? JobStatus.Cancelled : JobStatus.Active);
    }

    [Fact]
    public void Complete_WithNote_Rejected()
    {
        var job = ActiveJob();

        job.Apply(JobAction.Complete, "not", Today, Now, Actor).Error!.FieldErrors!.Keys.ShouldBe(["note"]);
        job.Status.ShouldBe(JobStatus.Active);
    }

    [Theory]
    [InlineData(JobAction.Complete, JobAction.Complete)]
    [InlineData(JobAction.Complete, JobAction.Cancel)]
    [InlineData(JobAction.Cancel, JobAction.Complete)]
    [InlineData(JobAction.Cancel, JobAction.Cancel)]
    public void Transition_FromFinal_Rejected_Unchanged(JobAction first, JobAction second)
    {
        var job = ActiveJob();
        job.Apply(first, null, Today, Now, Actor).IsSuccess.ShouldBeTrue();
        var status = job.Status;

        var result = job.Apply(second, null, Today.AddDays(1), Now.AddDays(1), Guid.NewGuid());

        result.Error!.Code.ShouldBe("job/closed");
        result.Error.Message.ShouldBe("İş sonuçlanmış, değiştirilemez.");
        job.Status.ShouldBe(status);
        job.ClosedOn.ShouldBe(Today);
        job.ClosedBy.ShouldBe(Actor);
    }
}
