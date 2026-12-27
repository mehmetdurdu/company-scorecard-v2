using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Jobs;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Tests;

/// <summary>AC-10, the job access matrix as code (docs/security.md, RBAC "İş / Gelir"; spec 0003 K2).</summary>
public class JobAccessTests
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
    public void CanWrite_OwnerOnly(Role role, bool expected)
    {
        JobAccess.CanWrite(new User(role)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(Role.Owner, true)]
    [InlineData(Role.Finance, true)]
    [InlineData(Role.Sales, false)]
    [InlineData(Role.Viewer, false)]
    public void PlanWriters_OwnerAndFinance(Role role, bool expected)
    {
        JobAccess.CanWritePlan(new User(role)).ShouldBe(expected);
        JobAccess.PlanWriters.Contains(role).ShouldBe(expected);
    }

    [Fact]
    public void PlanRequests_DeclarePlanWriters()
    {
        PreviewRevenuePlan.AllowedRoles.ShouldBe(JobAccess.PlanWriters);
        SaveRevenuePlan.AllowedRoles.ShouldBe(JobAccess.PlanWriters);
    }

    [Theory]
    [InlineData(Role.Owner, true)]
    [InlineData(Role.Finance, true)]
    [InlineData(Role.Sales, false)]
    [InlineData(Role.Viewer, false)]
    public void CollectionWriters(Role role, bool expected)
    {
        // Spec 0005, Requirement 11: the Owner and Finance collect and undo; Sales reads; Viewer has no job screen.
        JobAccess.CanCollect(new User(role)).ShouldBe(expected);
        JobAccess.CollectionWriters.Contains(role).ShouldBe(expected);
        CollectRevenueLine.AllowedRoles.ShouldBe(JobAccess.CollectionWriters);
        UncollectRevenueLine.AllowedRoles.ShouldBe(JobAccess.CollectionWriters);
    }

    [Fact]
    public void Matrix_ReadersAndWriters()
    {
        JobAccess.Readers.ShouldBe([Role.Owner, Role.Sales, Role.Finance], ignoreOrder: true);
        JobAccess.Writers.ShouldBe([Role.Owner]);
    }

    [Fact]
    public void Requests_DeclareTheMatrix()
    {
        GetJobs.AllowedRoles.ShouldBe(JobAccess.Readers);
        GetJob.AllowedRoles.ShouldBe(JobAccess.Readers);
        OpenJobFromQuote.AllowedRoles.ShouldBe(JobAccess.Writers);
        OpenDirectJob.AllowedRoles.ShouldBe(JobAccess.Writers);
        TransitionJob.AllowedRoles.ShouldBe(JobAccess.Writers);
    }

    [Fact]
    public void CheckVersion_StaleIsConflict()
    {
        var today = new DateOnly(2026, 12, 22);
        var job = Job.Direct(Guid.NewGuid(), Guid.NewGuid(), new JobNumber(1), "x", Guid.NewGuid(), Money.Create(1m).Value,
            today, today, DateTimeOffset.UnixEpoch, Guid.NewGuid()).Value;

        JobAccess.CheckVersion(job, job.Version).ShouldBeNull();
        var stale = JobAccess.CheckVersion(job, job.Version + 1);
        stale!.Kind.ShouldBe(ErrorKind.Conflict);
        stale.Message.ShouldStartWith("Bu iş siz bakarken değişti");
    }
}
