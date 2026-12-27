using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Scorecard;
using ScoreCard.Application.Targets;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Tests;

/// <summary>AC-10, the target access matrix as code (spec 0006, Requirement 12; S1; docs/security.md RBAC "Hedef").</summary>
public class TargetAccessTests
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
    [InlineData(Role.Sales, false)]
    [InlineData(Role.Finance, false)]
    [InlineData(Role.Viewer, false)]
    public void ReadAndWrite_OwnerOnly(Role role, bool expected)
    {
        TargetAccess.CanWrite(new User(role)).ShouldBe(expected);
        TargetAccess.Writers.Contains(role).ShouldBe(expected);
        TargetAccess.Readers.Contains(role).ShouldBe(expected);
    }

    [Fact]
    public void Requests_DeclareTheirRoles()
    {
        GetTargets.AllowedRoles.ShouldBe(TargetAccess.Readers);
        SaveTargets.AllowedRoles.ShouldBe(TargetAccess.Writers);
    }

    [Fact]
    public void Scorecard_ReadByEveryRole() => GetScorecard.AllowedRoles.ShouldBe(Roles.All);
}
