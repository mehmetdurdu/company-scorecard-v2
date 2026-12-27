using System.Net;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0006, Requirement 12 (AC-10; S1; docs/security.md RBAC "Hedef"): the Owner reads and writes targets; every role reads the cards.</summary>
public class TargetRbacTests(ApiFixture fixture) : TargetTest(fixture)
{
    [Theory]
    [InlineData("sahip", HttpStatusCode.OK)]
    [InlineData("satis", HttpStatusCode.Forbidden)]
    [InlineData("finans", HttpStatusCode.Forbidden)]
    [InlineData("izleyici", HttpStatusCode.Forbidden)]
    public async Task ReadAndWrite_ByRole(string role, HttpStatusCode expected)
    {
        var session = await AsAsync(role);
        var owner = await AsAsync("sahip");
        var version = Version(await GetTargetsAsync(owner));
        var events = await TargetEventCountAsync(Boreas);

        var read = await SendAsync(session, HttpMethod.Get, "/api/targets");
        var write = await SaveTargetsAsync(session, 2026, version, Twelve("1"));

        read.StatusCode.ShouldBe(expected);
        write.StatusCode.ShouldBe(expected);
        if (expected == HttpStatusCode.Forbidden)
        {
            (await JsonAsync(write)).GetProperty("title").GetString().ShouldBe("Bu işlem için yetkiniz yok.");
            (await TargetEventCountAsync(Boreas)).ShouldBe(events);
            Values(await GetTargetsAsync(owner)).Months[0].ShouldBe("80000.00");
        }
    }

    [Fact]
    public async Task Anonymous_Unauthorized()
    {
        var client = NewClient();
        (await client.GetAsync(new Uri("/api/targets", UriKind.Relative))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ScorecardCards_AllRoles()
    {
        var cards = new List<string>();
        foreach (var role in new[] { "sahip", "satis", "finans", "izleyici" })
        {
            var session = await AsAsync(role);
            var target = await CardAsync(session, "target-vs-actual");
            var overdue = await CardAsync(session, "overdue-collections");
            target.GetProperty("target").GetString().ShouldBe("240000.00");
            overdue.GetProperty("value").GetString().ShouldNotBeNull();
            cards.Add(target.GetRawText() + overdue.GetRawText());
        }

        cards.Distinct().Count().ShouldBe(1); // the same figures for every role
    }
}
