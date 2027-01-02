using System.Text.Json;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Expenses;

namespace ScoreCard.Application.Expenses;

/// <summary>An expense's values in an event (spec 0007, Requirement 6): the category's name at the time, too.</summary>
public sealed record ExpenseEventValues(DateOnly Date, Guid CategoryId, string CategoryName, string Description, decimal Amount);

/// <summary>
/// The details of one <c>expense.added|changed|deleted</c> event (spec 0007, Requirement 6; BR-8, BR-12): the old and the
/// new values (null on add / delete), whether it is a past-period correction and of which ended months. The actor and
/// the time are the event's own. <see cref="Seed"/> marks the demo seed's events.
/// </summary>
public sealed record ExpenseEventData(
    ExpenseEventValues? Old, ExpenseEventValues? New, bool PastPeriodCorrection, IReadOnlyList<string> CorrectedPeriods, bool Seed = false);

/// <summary>
/// The details of one <c>expense-category.added|renamed|deleted</c> event (spec 0007, Requirement 7; G4): the old and
/// the new name. Never a past-period correction: no amount changes.
/// </summary>
public sealed record ExpenseCategoryEventData(string? OldName, string? NewName, bool Seed = false);

/// <summary>Event-log lines for expenses and their categories.</summary>
public static class ExpenseEvents
{
    public const string EntityType = "expense";
    public const string Added = "expense.added";
    public const string Changed = "expense.changed";
    public const string Deleted = "expense.deleted";

    public const string CategoryEntityType = "expense-category";
    public const string CategoryAdded = "expense-category.added";
    public const string CategoryRenamed = "expense-category.renamed";
    public const string CategoryDeleted = "expense-category.deleted";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// One expense write: <paramref name="old"/> null = added, <paramref name="new"/> null = deleted. The ended months it
    /// touches come from <see cref="ExpenseCorrection"/>; <paramref name="names"/> gives each category id its name.
    /// </summary>
    public static EventLogEntry Of(
        Expense expense, ExpenseSnapshot? old, ExpenseSnapshot? @new, IReadOnlyDictionary<Guid, string> names, DateOnly today,
        Guid actorUserId, DateTimeOffset at, bool seed = false)
    {
        ArgumentNullException.ThrowIfNull(expense);
        ArgumentNullException.ThrowIfNull(names);
        var type = old is null ? Added : @new is null ? Deleted : Changed;
        var corrected = ExpenseCorrection.CorrectedPeriods(old, @new, today);
        var data = new ExpenseEventData(
            Values(old, names), Values(@new, names), corrected.Count > 0, [.. corrected.Select(p => p.ToString())], seed);
        return EventLogEntry.Create(expense.TenantId, EntityType, expense.Id, type, actorUserId, at, JsonSerializer.Serialize(data, Json));
    }

    public static EventLogEntry OfCategory(
        ExpenseCategory category, string type, string? oldName, string? newName, Guid actorUserId, DateTimeOffset at, bool seed = false)
    {
        ArgumentNullException.ThrowIfNull(category);
        var data = new ExpenseCategoryEventData(oldName, newName, seed);
        return EventLogEntry.Create(
            category.TenantId, CategoryEntityType, category.Id, type, actorUserId, at, JsonSerializer.Serialize(data, Json));
    }

    public static ExpenseEventData Read(string data) =>
        JsonSerializer.Deserialize<ExpenseEventData>(data, Json) ?? throw new JsonException("Empty expense event.");

    public static ExpenseCategoryEventData ReadCategory(string data) =>
        JsonSerializer.Deserialize<ExpenseCategoryEventData>(data, Json) ?? throw new JsonException("Empty expense category event.");

    private static ExpenseEventValues? Values(ExpenseSnapshot? values, IReadOnlyDictionary<Guid, string> names) =>
        values is null
            ? null
            : new ExpenseEventValues(
                values.Date, values.CategoryId, names.GetValueOrDefault(values.CategoryId, string.Empty), values.Description, values.Amount);
}
