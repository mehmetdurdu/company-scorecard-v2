using ScoreCard.Domain.Common;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Quotes;

namespace ScoreCard.Domain.Tests;

/// <summary>Primary keys are UUID v7 (docs/conventions.md, Data rules; review 0002 round 1, L-3).</summary>
public class IdentifierTests
{
    [Fact]
    public void QuoteRevision_And_EventLogEntry_Ids_AreVersion7()
    {
        var now = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var actor = Guid.CreateVersion7();
        var quote = Quote.Open(Guid.CreateVersion7(), Guid.CreateVersion7(), new QuoteNumber(2026, 1), "Depo", Guid.CreateVersion7(),
            actor, new DateOnly(2027, 1, 19), Money.Create(100m).Value, null, new DateOnly(2026, 12, 20), now, actor).Value;
        var entry = EventLogEntry.Create(Guid.CreateVersion7(), "Quote", quote.Id, "QuoteOpened", actor, now, "{}");

        quote.Revisions[0].Id.Version.ShouldBe(7);
        entry.Id.Version.ShouldBe(7);
    }
}
