using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Quotes;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Tests;

/// <summary>AC-9, the access matrix as code (docs/security.md, RBAC; plan R2).</summary>
public class QuoteAccessTests
{
    private static readonly Guid SalesA = Guid.NewGuid();
    private static readonly Guid SalesB = Guid.NewGuid();

    private sealed class User(Role role, Guid id) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid UserId => id;

        public Guid TenantId => Guid.Empty;

        public Role Role => role;

        public string DisplayName => "t";
    }

    private static Quote QuoteOwnedBy(Guid owner)
    {
        var today = new DateOnly(2026, 12, 20);
        return Quote.Open(Guid.NewGuid(), Guid.NewGuid(), new QuoteNumber(2026, 1), "x", Guid.NewGuid(), owner,
            today, Money.Create(1m).Value, null, today, DateTimeOffset.UnixEpoch, owner).Value;
    }

    [Theory]
    [InlineData(Role.Owner, true)]
    [InlineData(Role.Finance, false)]
    [InlineData(Role.Viewer, false)]
    public void CanEdit_ByRole(Role role, bool expected)
    {
        QuoteAccess.CanEdit(new User(role, Guid.NewGuid()), QuoteOwnedBy(SalesA)).ShouldBe(expected);
    }

    [Fact]
    public void CanEdit_Sales_OnlyOwnQuotes()
    {
        QuoteAccess.CanEdit(new User(Role.Sales, SalesA), QuoteOwnedBy(SalesA)).ShouldBeTrue();
        QuoteAccess.CanEdit(new User(Role.Sales, SalesB), QuoteOwnedBy(SalesA)).ShouldBeFalse();
    }

    [Fact]
    public void CheckWrite_OwnershipBeforeVersion()
    {
        var quote = QuoteOwnedBy(SalesA);

        QuoteAccess.CheckWrite(new User(Role.Sales, SalesB), quote, quote.Version + 1)!.Kind.ShouldBe(ErrorKind.Forbidden);
        QuoteAccess.CheckWrite(new User(Role.Sales, SalesA), quote, quote.Version + 1)!.Code.ShouldBe("quote/conflict");
        QuoteAccess.CheckWrite(new User(Role.Sales, SalesA), quote, quote.Version).ShouldBeNull();
    }

    [Fact]
    public void RoleSets_MatchMatrix()
    {
        QuoteAccess.Readers.ShouldBe([Role.Owner, Role.Sales, Role.Finance], ignoreOrder: true);
        QuoteAccess.Writers.ShouldBe([Role.Owner, Role.Sales], ignoreOrder: true);
        QuoteAccess.Assigners.ShouldBe([Role.Owner]);
        GetPipeline.AllowedRoles.ShouldNotContain(Role.Viewer);
        OpenQuote.AllowedRoles.ShouldNotContain(Role.Finance);
        ReassignQuote.AllowedRoles.ShouldBe([Role.Owner]);
    }

    [Theory]
    [InlineData(1, 2, 50)]
    [InlineData(2, 3, 67)]
    [InlineData(1, 8, 13)]
    [InlineData(0, 0, null)]
    public void Percent_WholeAwayFromZero_NullWhenNothingDecided(int part, int whole, int? expected)
    {
        GetPipelineHandler.Percent(part, whole).ShouldBe(expected);
    }
}
