using ScoreCard.Domain.Expenses;

namespace ScoreCard.Domain.Tests;

/// <summary>Spec 0007, Requirement 3 (AC-3): an edit returns what changed; an unchanged save changes nothing.</summary>
public class ExpenseTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.CreateVersion7();
    private static readonly ExpenseSnapshot Rent = new(new DateOnly(2026, 12, 1), Guid.CreateVersion7(), "Ofis kirası", 35_000m);

    [Fact]
    public void Update_Unchanged_ReturnsNull()
    {
        var expense = Expense.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Rent, Created, Actor);

        expense.Update(Rent with { }, Created.AddHours(1), Guid.CreateVersion7()).ShouldBeNull();

        expense.UpdatedAt.ShouldBe(Created);
        expense.UpdatedBy.ShouldBe(Actor);
    }

    [Fact]
    public void Update_Changed_OldAndNew()
    {
        var expense = Expense.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Rent, Created, Actor);
        var editor = Guid.CreateVersion7();
        var changed = Rent with { Amount = 35_000.01m, Date = new DateOnly(2026, 11, 30) };

        var change = expense.Update(changed, Created.AddHours(1), editor);

        change.ShouldBe(new ExpenseChange(Rent, changed));
        expense.Values.ShouldBe(changed);
        expense.UpdatedAt.ShouldBe(Created.AddHours(1));
        expense.UpdatedBy.ShouldBe(editor);
        expense.CreatedBy.ShouldBe(Actor);
    }
}
