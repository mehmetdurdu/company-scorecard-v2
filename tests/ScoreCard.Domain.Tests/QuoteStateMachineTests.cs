using ScoreCard.Domain.Common;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Domain.Tests;

public class QuoteStateMachineTests
{
    private static readonly DateOnly Today = new(2026, 12, 20);
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();

    private static Money M(decimal amount) => Money.Create(amount).Value;

    private static Quote NewQuote(decimal amount = 100_000m) =>
        Quote.Open(Guid.NewGuid(), Guid.NewGuid(), new QuoteNumber(2026, 1), "Depo otomasyonu", Guid.NewGuid(), Actor,
            Today.AddDays(30), M(amount), "60 gün teslim", Today, Now, Actor).Value;

    /// <summary>Drives a fresh quote to the given status through allowed actions only.</summary>
    private static Quote QuoteIn(QuoteStatus status)
    {
        var q = NewQuote();
        var path = status switch
        {
            QuoteStatus.Draft => [],
            QuoteStatus.Sent => [QuoteAction.Send],
            QuoteStatus.InRevision => [QuoteAction.Send, QuoteAction.StartRevision],
            QuoteStatus.Won => [QuoteAction.Send, QuoteAction.Win],
            QuoteStatus.Lost => [QuoteAction.Send, QuoteAction.Lose],
            QuoteStatus.Abandoned => new[] { QuoteAction.Abandon },
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
        foreach (var action in path)
        {
            q.Apply(action, LossReason.Price, Today, Now).IsSuccess.ShouldBeTrue();
        }

        q.Status.ShouldBe(status);
        return q;
    }

    public static TheoryData<QuoteStatus, QuoteAction, QuoteStatus?> Transitions()
    {
        var allowed = new Dictionary<(QuoteStatus, QuoteAction), QuoteStatus>
        {
            [(QuoteStatus.Draft, QuoteAction.Send)] = QuoteStatus.Sent,
            [(QuoteStatus.Draft, QuoteAction.Abandon)] = QuoteStatus.Abandoned,
            [(QuoteStatus.Sent, QuoteAction.StartRevision)] = QuoteStatus.InRevision,
            [(QuoteStatus.Sent, QuoteAction.Win)] = QuoteStatus.Won,
            [(QuoteStatus.Sent, QuoteAction.Lose)] = QuoteStatus.Lost,
            [(QuoteStatus.Sent, QuoteAction.Abandon)] = QuoteStatus.Abandoned,
            [(QuoteStatus.InRevision, QuoteAction.Send)] = QuoteStatus.Sent,
            [(QuoteStatus.InRevision, QuoteAction.Win)] = QuoteStatus.Won,
            [(QuoteStatus.InRevision, QuoteAction.Lose)] = QuoteStatus.Lost,
            [(QuoteStatus.InRevision, QuoteAction.Abandon)] = QuoteStatus.Abandoned,
        };
        var data = new TheoryData<QuoteStatus, QuoteAction, QuoteStatus?>();
        foreach (var from in Enum.GetValues<QuoteStatus>())
        {
            foreach (var action in Enum.GetValues<QuoteAction>())
            {
                data.Add(from, action, allowed.TryGetValue((from, action), out var to) ? to : null);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Transitions))]
    public void Transition_EveryStatusAndAction_FollowsBr2(QuoteStatus from, QuoteAction action, QuoteStatus? expected)
    {
        var q = QuoteIn(from);
        var before = q.UpdatedAt;

        var result = q.Apply(action, LossReason.Competitor, Today, Now.AddHours(1));

        if (expected is null)
        {
            result.IsSuccess.ShouldBeFalse();
            result.Error!.Kind.ShouldBe(ErrorKind.BusinessRule);
            result.Error.Code.ShouldBe(from.IsFinal() ? "quote/closed" : "quote/invalid-transition");
            q.Status.ShouldBe(from);
            q.UpdatedAt.ShouldBe(before);
        }
        else
        {
            result.IsSuccess.ShouldBeTrue();
            result.Value.ShouldBe(from);
            q.Status.ShouldBe(expected.Value);
            q.ClosedOn.ShouldBe(expected.Value.IsFinal() ? Today : null);
        }
    }

    [Fact]
    public void Transition_LoseWithoutReason_Rejected()
    {
        var q = QuoteIn(QuoteStatus.Sent);

        var result = q.Apply(QuoteAction.Lose, null, Today, Now);

        result.Error!.Kind.ShouldBe(ErrorKind.Validation);
        result.Error.FieldErrors!.ShouldContainKey("lossReason");
        q.Status.ShouldBe(QuoteStatus.Sent);
        q.LossReason.ShouldBeNull();
    }

    [Fact]
    public void Transition_Lose_KeepsReason()
    {
        var q = QuoteIn(QuoteStatus.InRevision);

        q.Apply(QuoteAction.Lose, LossReason.Timing, Today, Now).IsSuccess.ShouldBeTrue();

        q.LossReason.ShouldBe(LossReason.Timing);
    }

    [Theory]
    [InlineData(QuoteStatus.Draft)]
    [InlineData(QuoteStatus.InRevision)]
    public void Revision_InDraftOrInRevision_AppendsNextNumber_AndBecomesCurrent(QuoteStatus status)
    {
        var q = QuoteIn(status);
        var first = q.Revisions[0];

        var r = q.AddRevision(M(90_000m), "kapsam daraldı", Today, Now.AddHours(1), Actor);

        r.IsSuccess.ShouldBeTrue();
        r.Value.Number.ShouldBe(1);
        r.Value.Label.ShouldBe("R1");
        q.CurrentAmount.Amount.ShouldBe(90_000m);
        q.Revisions.Count.ShouldBe(2);
        q.Revisions[0].ShouldBeSameAs(first);
        first.Amount.Amount.ShouldBe(100_000m);
        q.UpdatedAt.ShouldBe(Now.AddHours(1));
    }

    [Theory]
    [InlineData(QuoteStatus.Sent, "quote/revision-not-allowed")]
    [InlineData(QuoteStatus.Won, "quote/closed")]
    [InlineData(QuoteStatus.Lost, "quote/closed")]
    [InlineData(QuoteStatus.Abandoned, "quote/closed")]
    public void Revision_InSentOrFinal_Rejected(QuoteStatus status, string code)
    {
        var q = QuoteIn(status);

        var r = q.AddRevision(M(90_000m), null, Today, Now, Actor);

        r.Error!.Code.ShouldBe(code);
        q.Revisions.Count.ShouldBe(1);
    }

    [Fact]
    public void Revision_ScopeNoteOver2000_Rejected_2000Accepted()
    {
        var q = NewQuote();

        q.AddRevision(M(1m), new string('a', 2001), Today, Now, Actor).Error!.FieldErrors!.ShouldContainKey("scopeNote");
        q.AddRevision(M(1m), new string('a', 2000), Today, Now, Actor).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("", "title")]
    [InlineData("   ", "title")]
    public void Open_InvalidTitle_Rejected(string title, string field)
    {
        var r = Quote.Open(Guid.NewGuid(), Guid.NewGuid(), new QuoteNumber(2026, 1), title, Guid.NewGuid(), Actor,
            Today, M(1m), null, Today, Now, Actor);

        r.Error!.FieldErrors!.ShouldContainKey(field);
    }

    [Fact]
    public void Open_TitleLimits_And_ValidUntil()
    {
        Quote.Open(Guid.NewGuid(), Guid.NewGuid(), new QuoteNumber(2026, 1), new string('a', 200), Guid.NewGuid(), Actor,
            Today, M(1m), null, Today, Now, Actor).IsSuccess.ShouldBeTrue();
        Quote.Open(Guid.NewGuid(), Guid.NewGuid(), new QuoteNumber(2026, 1), new string('a', 201), Guid.NewGuid(), Actor,
            Today, M(1m), null, Today, Now, Actor).Error!.FieldErrors!.ShouldContainKey("title");
        Quote.Open(Guid.NewGuid(), Guid.NewGuid(), new QuoteNumber(2026, 1), "x", Guid.NewGuid(), Actor,
            Today.AddDays(-1), M(1m), null, Today, Now, Actor).Error!.FieldErrors!.ShouldContainKey("validUntil");
    }

    [Fact]
    public void Open_StartsAsDraftWithR0()
    {
        var q = NewQuote(395_000m);

        q.Status.ShouldBe(QuoteStatus.Draft);
        q.Number.ShouldBe("TKF-2026-001");
        q.Revisions.ShouldHaveSingleItem().Label.ShouldBe("R0");
        q.CurrentAmount.Amount.ShouldBe(395_000m);
    }

    [Fact]
    public void Reassign_OpenQuote_Changes_FinalRejected()
    {
        var open = QuoteIn(QuoteStatus.Sent);
        var newOwner = Guid.NewGuid();
        open.Reassign(newOwner, Now).Value.ShouldBe(Actor);
        open.OwnerUserId.ShouldBe(newOwner);

        var won = QuoteIn(QuoteStatus.Won);
        won.Reassign(newOwner, Now).Error!.Code.ShouldBe("quote/closed");
        won.OwnerUserId.ShouldBe(Actor);
    }

    [Fact]
    public void IsExpired_OnlyOpenQuotesPastValidUntil()
    {
        var q = NewQuote();

        q.IsExpired(Today.AddDays(30)).ShouldBeFalse();
        q.IsExpired(Today.AddDays(31)).ShouldBeTrue();
        q.Apply(QuoteAction.Abandon, null, Today, Now);
        q.IsExpired(Today.AddDays(31)).ShouldBeFalse();
    }
}
