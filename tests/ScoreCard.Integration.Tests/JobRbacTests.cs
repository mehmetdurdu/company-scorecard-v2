using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-10: only the Owner writes jobs; Sales and Finance read; Viewer has no access (docs/security.md RBAC).</summary>
public class JobRbacTests(ApiFixture fixture) : JobTest(fixture)
{
    [Theory]
    [InlineData("sahip", HttpStatusCode.OK)]
    [InlineData("satis", HttpStatusCode.OK)]
    [InlineData("finans", HttpStatusCode.OK)]
    [InlineData("izleyici", HttpStatusCode.Forbidden)]
    public async Task Reads_ByRole(string role, HttpStatusCode expected)
    {
        var session = await AsAsync(role);

        (await SendAsync(session, HttpMethod.Get, "/api/jobs")).StatusCode.ShouldBe(expected);
        (await SendAsync(session, HttpMethod.Get, "/api/jobs?status=All")).StatusCode.ShouldBe(expected);
        (await SendAsync(session, HttpMethod.Get, $"/api/jobs/{BoreasJob(1)}")).StatusCode.ShouldBe(expected);
    }

    [Theory]
    [InlineData("satis")]
    [InlineData("finans")]
    [InlineData("izleyici")]
    public async Task Writes_NotOwner_Forbidden_NothingChanges(string role)
    {
        var owner = await AsAsync("sahip");
        var session = await AsAsync(role);
        var job = await GetJobAsync(owner, BoreasJob(4));
        var quoteVersion = (await GetQuoteAsync(owner, AwaitingQuote)).GetProperty("version").GetUInt32();

        var fromQuote = await OpenFromQuoteAsync(session, AwaitingQuote);
        var direct = await OpenDirectAsync(session, new { newCustomerTitle = "Yetkisiz A.Ş.", title = "x", amount = "10", startDate = Today });
        var complete = await TransitionJobAsync(session, job, "Complete");
        var cancel = await TransitionJobAsync(session, job, "Cancel", "not");

        foreach (var response in new[] { fromQuote, direct, complete, cancel })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await JobCountAsync(Boreas)).ShouldBe(4);
        var after = await GetJobAsync(owner, BoreasJob(4));
        after.GetProperty("status").GetString().ShouldBe("Active");
        after.GetProperty("version").GetUInt32().ShouldBe(Version(job));
        var quote = await GetQuoteAsync(owner, AwaitingQuote);
        quote.GetProperty("version").GetUInt32().ShouldBe(quoteVersion);
        quote.GetProperty("canOpenJob").GetBoolean().ShouldBeTrue();
    }

    [Theory]
    [InlineData("sahip", true)]
    [InlineData("satis", false)]
    [InlineData("finans", false)]
    public async Task Actions_ShownToOwnerOnly(string role, bool canWrite)
    {
        var session = await AsAsync(role);

        (await ListAsync(session)).GetProperty("canOpen").GetBoolean().ShouldBe(canWrite);
        (await GetJobAsync(session, BoreasJob(4))).GetProperty("canEdit").GetBoolean().ShouldBe(canWrite);
        (await GetQuoteAsync(session, AwaitingQuote)).GetProperty("canOpenJob").GetBoolean().ShouldBe(canWrite);
    }

    [Theory]
    [InlineData("satis")]
    [InlineData("finans")]
    public async Task SalesAndFinance_ReadEveryJobOfTheOrganization(string role)
    {
        var session = await AsAsync(role);

        (await ListAsync(session, "All")).GetProperty("items").GetArrayLength().ShouldBe(4);
    }
}
