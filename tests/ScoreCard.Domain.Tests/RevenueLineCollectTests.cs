using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0005, Requirements 1, 2, 4, 7, 8 and BR-10: collecting, splitting and undoing a line.</summary>
public class RevenueLineCollectTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);
    private static readonly Period November = new(2026, 11);

    private static Job NewJob(decimal amount = 95_000m) =>
        Job.Direct(Guid.NewGuid(), Guid.NewGuid(), new JobNumber(5), "Bakım", Guid.NewGuid(),
            Money.Create(amount).Value, new DateOnly(2026, 10, 15), Today, Now, Guid.NewGuid()).Value;

    private static RevenueLine OneLine(Job job, decimal amount = 95_000m) =>
        RevenueLine.For(job, [new PlanLine(November, amount)])[0];

    [Fact]
    public void Full_MarksCollected_KeepsDateAndNote()
    {
        var line = OneLine(NewJob());

        var remainder = line.Collect(95_000m, new DateOnly(2026, 12, 20), "  EFT 4471 ", 1).Value;

        remainder.ShouldBeNull();
        line.Status.ShouldBe(RevenueLineStatus.Collected);
        line.Amount.ShouldBe(95_000m);
        line.CollectedOn.ShouldBe(new DateOnly(2026, 12, 20));
        line.CollectionNote.ShouldBe("EFT 4471");
    }

    [Fact]
    public void Partial_SplitsLine_TotalKept()
    {
        var job = NewJob();
        var line = OneLine(job);

        var remainder = line.Collect(30_000.50m, Today, null, 1).Value!;

        line.Status.ShouldBe(RevenueLineStatus.Collected);
        line.Amount.ShouldBe(30_000.50m);
        remainder.Status.ShouldBe(RevenueLineStatus.Pending);
        remainder.Amount.ShouldBe(64_999.50m);
        remainder.Period.ShouldBe(November);
        remainder.JobId.ShouldBe(job.Id);
        remainder.TenantId.ShouldBe(job.TenantId);
        remainder.Position.ShouldBe(1); // right below the collected part (G1)
        (line.Amount + remainder.Amount).ShouldBe(95_000m);
        remainder.CollectedOn.ShouldBeNull();
    }

    [Theory]
    [InlineData("0.01", "94999.99")]
    [InlineData("94999.99", "0.01")]
    public void Partial_KurusBounds(string collected, string left)
    {
        var line = OneLine(NewJob());
        var amount = decimal.Parse(collected, System.Globalization.CultureInfo.InvariantCulture);

        var remainder = line.Collect(amount, Today, null, 1).Value!;

        remainder.Amount.ShouldBe(decimal.Parse(left, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Remainder_CollectableAgain_PartlyThenFully()
    {
        var line = OneLine(NewJob());
        var rest = line.Collect(30_000m, Today, null, 1).Value!;

        var restOfRest = rest.Collect(5_000m, Today, null, 2).Value!;
        restOfRest.Collect(60_000m, Today, null, 3).Value.ShouldBeNull();

        restOfRest.Status.ShouldBe(RevenueLineStatus.Collected);
        (line.Amount + rest.Amount + restOfRest.Amount).ShouldBe(95_000m);
    }

    [Fact]
    public void CollectCollected_Rejected_NothingChanges()
    {
        var line = OneLine(NewJob());
        line.Collect(95_000m, new DateOnly(2026, 12, 20), "ilk", 1);

        var again = line.Collect(10_000m, Today, "ikinci", 1);

        again.Error!.Code.ShouldBe("job/line-already-collected");
        line.Amount.ShouldBe(95_000m);
        line.CollectedOn.ShouldBe(new DateOnly(2026, 12, 20));
        line.CollectionNote.ShouldBe("ilk");
    }

    [Fact]
    public void Undo_BackToPending_DateAndNoteGone_AmountAndPeriodKept()
    {
        var line = OneLine(NewJob());
        line.Collect(30_000m, Today, "not", 1);

        line.UndoCollection().ShouldBeNull();

        line.Status.ShouldBe(RevenueLineStatus.Pending);
        line.Amount.ShouldBe(30_000m); // a split line is not merged back with its remainder
        line.Period.ShouldBe(November);
        line.CollectedOn.ShouldBeNull();
        line.CollectionNote.ShouldBeNull();
    }

    [Fact]
    public void Undo_PendingLine_Rejected() =>
        OneLine(NewJob()).UndoCollection()!.Code.ShouldBe("job/line-not-collected");

    [Fact]
    public void Collected_NeverOverdue()
    {
        var line = OneLine(NewJob());
        line.IsOverdue(Today).ShouldBeTrue(); // November is over on 26 December

        line.Collect(95_000m, Today, null, 1);

        line.IsOverdue(Today).ShouldBeFalse();
    }

    [Fact]
    public void RecordCollection_ActiveAndCompleted_MovesTheRevision_KeepsPlanUpdated()
    {
        var job = NewJob();
        var revision = job.RevenuePlanRevision;
        var later = Now.AddHours(1);

        job.RecordCollection(later).ShouldBeNull();
        job.Apply(JobAction.Complete, null, Today, later, Guid.NewGuid()).IsSuccess.ShouldBeTrue();
        job.RecordCollection(later.AddHours(1)).ShouldBeNull();

        job.RevenuePlanRevision.ShouldBe(revision + 2);
        job.UpdatedAt.ShouldBe(later.AddHours(1));
        job.RevenuePlanUpdatedAt.ShouldBeNull(); // A-1: a collection is no plan edit
        job.RevenuePlanUpdatedBy.ShouldBeNull();
    }

    [Fact]
    public void RecordCollection_CancelledJob_Rejected()
    {
        var job = NewJob();
        job.Apply(JobAction.Cancel, null, Today, Now, Guid.NewGuid());
        var revision = job.RevenuePlanRevision;

        job.RecordCollection(Now)!.Message.ShouldBe("İş iptal edilmiş, tahsilat işlenemez.");

        job.RevenuePlanRevision.ShouldBe(revision);
    }
}
