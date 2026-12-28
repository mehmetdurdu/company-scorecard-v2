using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Expenses;
using ScoreCard.Application.Scorecard;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Tests;

/// <summary>AC-10, the expense access matrix as code (spec 0007, Requirement 13; S7; docs/security.md RBAC "Gider").</summary>
public class ExpenseAccessTests
{
    private sealed class User(Role role) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid UserId { get; } = Guid.NewGuid();

        public Guid TenantId => Guid.Empty;

        public Role Role => role;

        public string DisplayName => "t";
    }

    [Theory]
    [InlineData(Role.Owner, true)]
    [InlineData(Role.Finance, true)]
    [InlineData(Role.Sales, false)]
    [InlineData(Role.Viewer, false)]
    public void ReadAndWrite_OwnerAndFinanceOnly(Role role, bool expected)
    {
        ExpenseAccess.CanWrite(new User(role)).ShouldBe(expected);
        ExpenseAccess.Writers.Contains(role).ShouldBe(expected);
        ExpenseAccess.Readers.Contains(role).ShouldBe(expected);
    }

    [Fact]
    public void Requests_DeclareTheirRoles()
    {
        GetExpenses.AllowedRoles.ShouldBe(ExpenseAccess.Readers);
        GetExpenseCategories.AllowedRoles.ShouldBe(ExpenseAccess.Readers);
        AddExpense.AllowedRoles.ShouldBe(ExpenseAccess.Writers);
        UpdateExpense.AllowedRoles.ShouldBe(ExpenseAccess.Writers);
        DeleteExpense.AllowedRoles.ShouldBe(ExpenseAccess.Writers);
        AddExpenseCategory.AllowedRoles.ShouldBe(ExpenseAccess.Writers);
        RenameExpenseCategory.AllowedRoles.ShouldBe(ExpenseAccess.Writers);
        DeleteExpenseCategory.AllowedRoles.ShouldBe(ExpenseAccess.Writers);
    }

    [Fact]
    public void Scorecard_CardAndBreakdown_ReadByEveryRole() => GetScorecard.AllowedRoles.ShouldBe(Roles.All);

    [Fact]
    public void Errors_Messages()
    {
        ExpenseAccess.StaleVersion().Message.ShouldStartWith("Bu gider siz bakarken değişti");
        ExpenseAccess.Deleted().Message.ShouldBe("Bu gider silinmiş.");
        ExpenseAccess.Deleted().Code.ShouldBe("expense/deleted");
        ExpenseAccess.CategoryNotFound().Code.ShouldBe("expense-category/not-found");
    }
}
