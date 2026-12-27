using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Domain.Tests;

public class RevenuePlanTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Period October = new(2026, 10);
    private static readonly Period December = new(2026, 12);

    private static Job NewJob(decimal amount = 775_000m, DateOnly? start = null) =>
        Job.Direct(Guid.NewGuid(), Guid.NewGuid(), new JobNumber(5), "Danışmanlık", Guid.NewGuid(),
            Money.Create(amount).Value, start ?? new DateOnly(2026, 10, 15), Today, Now, Actor).Value;

    private static PlanLineInput[] Inputs(IEnumerable<PlanLine> lines) =>
        lines.Select(l => new PlanLineInput(l.Period, l.Amount)).ToArray();

    private static Result<RevenuePlanChange> Set(
        Job job, AllocationTemplate? template, IReadOnlyList<PlanLineInput> lines, IReadOnlyList<PlanLine>? current = null,
        int? n = null, Period? first = null) =>
        job.SetRevenuePlan(template, n, first, lines, current ?? [], Today, Now, Actor);

    private static IReadOnlyList<PlanLine> SixInstallments(Job job) =>
        Allocation.EqualInstallments(job.ContractAmount, 6, October, job.StartDate).Value;

    [Fact]
    public void FirstPlan_EqualInstallments_KeepsTemplateAndParameters()
    {
        var job = NewJob();

        var change = Set(job, AllocationTemplate.EqualInstallments, Inputs(SixInstallments(job)), n: 6, first: October).Value;

        change.Template.ShouldBe(AllocationTemplate.EqualInstallments);
        change.IsFirst.ShouldBeTrue();
        change.IsPastPeriodCorrection.ShouldBeFalse(); // G3: a first plan is never a correction, past periods or not
        job.HasRevenuePlan.ShouldBeTrue();
        job.RevenuePlanInstallments.ShouldBe(6);
        job.RevenuePlanFirstPeriod.ShouldBe(October);
        job.RevenuePlanRevision.ShouldBe(1);
        job.RevenuePlanUpdatedBy.ShouldBe(Actor);
    }

    [Fact]
    public void EditedAfterTheTemplate_KeptAsManual()
    {
        var job = NewJob();
        var lines = SixInstallments(job).ToList();
        lines[0] = lines[0] with { Amount = lines[0].Amount + 1m };
        lines[1] = lines[1] with { Amount = lines[1].Amount - 1m };

        var change = Set(job, AllocationTemplate.EqualInstallments, Inputs(lines), n: 6, first: October).Value;

        change.Template.ShouldBe(AllocationTemplate.Manual);
        job.RevenuePlanInstallments.ShouldBeNull();
        job.RevenuePlanFirstPeriod.ShouldBeNull();
    }

    [Fact]
    public void UnchangedEqualPlan_KeepsTemplate()
    {
        var job = NewJob();
        var lines = SixInstallments(job);
        Set(job, AllocationTemplate.EqualInstallments, Inputs(lines), n: 6, first: October).IsSuccess.ShouldBeTrue();

        // The editor reopens the plan with its stored parameters and saves it unchanged (L-2).
        var again = Set(job, AllocationTemplate.EqualInstallments, Inputs(lines), lines, job.RevenuePlanInstallments,
            job.RevenuePlanFirstPeriod).Value;

        again.Template.ShouldBe(AllocationTemplate.EqualInstallments);
        again.IsPastPeriodCorrection.ShouldBeFalse();
        job.RevenuePlanRevision.ShouldBe(2); // every save changes the job row, whatever the clock (plan R2)
    }

    [Fact]
    public void PastPeriodCorrection_ChangeInAPastPeriod_Flagged()
    {
        var job = NewJob();
        var before = SixInstallments(job);
        Set(job, AllocationTemplate.EqualInstallments, Inputs(before), n: 6, first: October).IsSuccess.ShouldBeTrue();
        var after = before.ToList();
        after[0] = after[0] with { Amount = after[0].Amount - 1_000m }; // October 2026: past
        after[3] = after[3] with { Amount = after[3].Amount + 1_000m }; // January 2027: future

        var change = Set(job, AllocationTemplate.Manual, Inputs(after), before).Value;

        change.IsPastPeriodCorrection.ShouldBeTrue();
        change.PastPeriodsTouched.ShouldBe([October]);
    }

    [Fact]
    public void PastPeriodCorrection_OnlyFutureAndCurrentPeriods_NotFlagged()
    {
        var job = NewJob();
        var before = SixInstallments(job);
        Set(job, AllocationTemplate.EqualInstallments, Inputs(before), n: 6, first: October).IsSuccess.ShouldBeTrue();
        var after = before.ToList();
        after[2] = after[2] with { Amount = after[2].Amount - 1_000m }; // December 2026: the current month
        after[5] = after[5] with { Amount = after[5].Amount + 1_000m }; // March 2027

        var change = Set(job, AllocationTemplate.Manual, Inputs(after), before).Value;

        change.IsPastPeriodCorrection.ShouldBeFalse();
    }

    [Fact]
    public void PastPeriodCorrection_LineMovedOutOfAPastPeriod_Flagged()
    {
        var job = NewJob();
        var before = SixInstallments(job);
        Set(job, AllocationTemplate.EqualInstallments, Inputs(before), n: 6, first: October).IsSuccess.ShouldBeTrue();
        var after = before.ToList();
        after[1] = after[1] with { Period = December }; // November → December

        var change = Set(job, AllocationTemplate.Manual, Inputs(after), before).Value;

        change.PastPeriodsTouched.ShouldBe([new Period(2026, 11)]);
    }

    [Fact]
    public void PastPeriodsTouched_ReorderOnly_Nothing()
    {
        var lines = new[] { new PlanLine(October, 1m), new PlanLine(October, 2m) };

        Job.PastPeriodsTouched(lines, [lines[1], lines[0]], December).ShouldBeEmpty();
    }

    [Fact]
    public void ZeroLines_Rejected()
    {
        var job = NewJob();
        Set(job, AllocationTemplate.EqualInstallments, Inputs(SixInstallments(job)), n: 6, first: October).IsSuccess.ShouldBeTrue();

        var result = Set(job, AllocationTemplate.Manual, [], SixInstallments(job));

        result.Error!.FieldErrors!.ShouldContainKey("lines");
        job.RevenuePlanRevision.ShouldBe(1);
    }

    [Fact]
    public void TotalMismatch_Rejected_JobUnchanged()
    {
        var job = NewJob(285_000m);

        var result = Set(job, AllocationTemplate.Manual, [new PlanLineInput(December, 290_000m)]);

        result.Error!.Code.ShouldBe("revenue-plan/total-mismatch");
        job.HasRevenuePlan.ShouldBeFalse();
    }

    [Fact]
    public void NoTemplate_Rejected()
    {
        var job = NewJob(285_000m);

        var result = Set(job, null, [new PlanLineInput(December, 285_000m)]);

        result.Error!.FieldErrors!["template"][0].ShouldBe("Dağıtım şablonu seçin.");
    }

    [Theory]
    [InlineData(JobAction.Complete)]
    [InlineData(JobAction.Cancel)]
    public void FinalJob_Rejected(JobAction action)
    {
        var job = NewJob(285_000m);
        job.Apply(action, null, Today, Now, Actor).IsSuccess.ShouldBeTrue();

        var result = Set(job, AllocationTemplate.OneTime, [new PlanLineInput(December, 285_000m)], first: December);

        result.Error!.Code.ShouldBe("job/closed");
        job.HasRevenuePlan.ShouldBeFalse();
    }

    [Theory]
    [InlineData("2026-11", "2026-12-01", true)]
    [InlineData("2026-11", "2026-11-30", false)]
    [InlineData("2026-12", "2026-12-26", false)]
    public void Overdue_PendingLineAfterItsPeriodsLastDay(string period, string today, bool overdue)
    {
        var job = NewJob(285_000m);
        var line = RevenueLine.For(job, [new PlanLine(Period.TryParse(period)!.Value, 285_000m)])[0];

        line.IsOverdue(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(overdue);
        line.Status.ShouldBe(RevenueLineStatus.Pending); // computed, never stored (BR-5)
    }
}
