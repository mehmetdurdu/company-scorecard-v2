using ScoreCard.Domain.Targets;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0006, Requirement 2 (AC-1, AC-4): a save returns only the periods it changed.</summary>
public class TargetYearTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.CreateVersion7();

    private static decimal?[] Months(decimal? all) => Enumerable.Repeat(all, 12).ToArray();

    [Fact]
    public void Apply_ReturnsChangedPeriodsOnly()
    {
        var year = TargetYear.Create(Guid.CreateVersion7(), 2026, Now);
        year.Apply(Months(80_000m), new decimal?[4], Now, Actor).Count.ShouldBe(12);

        var months = Months(80_000m);
        months[10] = 70_000m; // change
        months[11] = null; // remove
        var changes = year.Apply(months, [null, null, null, 250_000m], Now.AddMinutes(1), Actor);

        changes.ShouldBe([
            new TargetChange(TargetPeriod.OfMonth(2026, 11), 80_000m, 70_000m),
            new TargetChange(TargetPeriod.OfMonth(2026, 12), 80_000m, null),
            new TargetChange(TargetPeriod.OfQuarter(2026, 4), null, 250_000m),
        ]);
        year.Months[10].ShouldBe(70_000m);
        year.Months[11].ShouldBeNull();
        year.Quarters[3].ShouldBe(250_000m);
        year.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Apply_NothingChanged_EmptyList_RowUntouched()
    {
        var year = TargetYear.Create(Guid.CreateVersion7(), 2026, Now);
        year.Apply(Months(80_000m), new decimal?[4], Now, Actor);
        year.Apply(Months(80_000m), new decimal?[4], Now.AddHours(1), Guid.CreateVersion7()).ShouldBeEmpty();
        year.UpdatedAt.ShouldBe(Now);
        year.UpdatedBy.ShouldBe(Actor);
    }

    [Fact]
    public void Apply_ZeroAndEmpty_AreDifferentValues()
    {
        var year = TargetYear.Create(Guid.CreateVersion7(), 2026, Now);
        var changes = year.Apply(Months(0m), new decimal?[4], Now, Actor);
        changes.Count.ShouldBe(12);
        changes.ShouldAllBe(c => c.Old == null && c.New == 0m);
        year.Apply(Months(null), new decimal?[4], Now, Actor).ShouldAllBe(c => c.Old == 0m && c.New == null);
    }

    [Fact]
    public void Apply_WrongShape_Throws() =>
        Should.Throw<ArgumentException>(() =>
            TargetYear.Create(Guid.CreateVersion7(), 2026, Now).Apply(new decimal?[11], new decimal?[4], Now, Actor));
}
