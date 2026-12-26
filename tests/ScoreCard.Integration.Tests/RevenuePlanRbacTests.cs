using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0004, AC-11: the Owner and Finance set plans; Sales reads them; Viewer has no access.</summary>
public class RevenuePlanRbacTests(ApiFixture fixture) : JobTest(fixture)
{
    [Theory]
    [InlineData("sahip", HttpStatusCode.OK)]
    [InlineData("finans", HttpStatusCode.OK)]
    [InlineData("satis", HttpStatusCode.Forbidden)]
    [InlineData("izleyici", HttpStatusCode.Forbidden)]
    public async Task PreviewAndSave_ByRole(string role, HttpStatusCode expected)
    {
        var owner = await AsAsync("sahip");
        var session = await AsAsync(role);
        var job = await GetJobAsync(owner, BoreasJob(4)); // AKTİF, no plan

        var preview = await PreviewPlanAsync(session, Id(job), new { template = "OneTime" });
        var save = await SavePlanAsync(session, job, "Manual", [Line("2027-01", job.GetProperty("contractAmount").GetString()!)]);

        preview.StatusCode.ShouldBe(expected);
        save.StatusCode.ShouldBe(expected);
        (await LineCountAsync(Boreas, Id(job))).ShouldBe(expected == HttpStatusCode.OK ? 1 : 0);
    }

    [Theory]
    [InlineData("sahip", true, true)]
    [InlineData("finans", true, false)]
    [InlineData("satis", false, false)]
    public async Task Panel_PlanVisible_ActionsByRole(string role, bool canEditPlan, bool canEdit)
    {
        var session = await AsAsync(role);

        var job = await GetJobAsync(session, BoreasJob(1)); // AKTİF, with a plan

        job.GetProperty("revenuePlan").GetProperty("lines").GetArrayLength().ShouldBeGreaterThan(0);
        job.GetProperty("canEditPlan").GetBoolean().ShouldBe(canEditPlan);
        job.GetProperty("canEdit").GetBoolean().ShouldBe(canEdit); // Finance never sees Tamamlandı / İptal et
    }

    [Fact]
    public async Task Viewer_CannotReadThePlan()
    {
        var viewer = await AsAsync("izleyici");

        (await SendAsync(viewer, HttpMethod.Get, $"/api/jobs/{BoreasJob(1)}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
