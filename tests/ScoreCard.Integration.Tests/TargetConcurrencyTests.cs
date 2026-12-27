using System.Net;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>Spec 0006, Requirement 11 (AC-9): a save on an old version is refused; of two at once, one wins.</summary>
public class TargetConcurrencyTests(ApiFixture fixture) : TargetTest(fixture)
{
    [Fact]
    public async Task StaleVersion_409_NothingChanges()
    {
        var owner = await AsAsync("sahip");
        var opened = await GetTargetsAsync(owner); // the screen is open on this version
        (await SaveChangedAsync(owner, opened, (m, _) => m[11] = "90000")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var events = await TargetEventCountAsync(Boreas);

        var stale = await SaveChangedAsync(owner, opened, (m, _) => m[11] = "95000");

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await JsonAsync(stale);
        Code(problem).ShouldBe("target/conflict");
        problem.GetProperty("title").GetString()!.ShouldStartWith("Hedefler siz bakarken değişti");
        Values(await GetTargetsAsync(owner)).Months[11].ShouldBe("90000.00");
        (await TargetEventCountAsync(Boreas)).ShouldBe(events);
    }

    [Fact]
    public async Task ParallelSaves_OneWins()
    {
        var owner = await AsAsync("sahip");
        var opened = await GetTargetsAsync(owner);
        var events = await TargetEventCountAsync(Boreas);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            SaveChangedAsync(owner, opened, (m, _) => m[11] = $"{90_000 + i}"))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(responses.Length - 1);
        (await TargetEventCountAsync(Boreas)).ShouldBe(events + 1);
    }

    [Fact]
    public async Task ParallelFirstSaves_OneWins()
    {
        // R4: no row for 2027 yet — both saves are on version 0; the unique index refuses the second, nothing of it stays.
        var owner = await AsAsync("sahip");
        await using var slow = SlowDatabase.On(Fixture.Factory);
        var clients = Enumerable.Range(0, 2).Select(_ => slow.CreateClient(new() { BaseAddress = new Uri("https://localhost") })).ToList();
        var sessions = clients.Select(c => owner with { Client = c }).ToList();
        var events = await TargetEventCountAsync(Boreas);

        var responses = await Task.WhenAll(sessions.Select((s, i) => Task.Run(() => SaveTargetsAsync(s, 2027, 0, Twelve($"{i + 1}")))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        var refused = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        Code(await JsonAsync(refused)).ShouldBe("target/conflict");
        await using var db = ContextFor(Boreas);
        (await db.TargetYears.CountAsync(t => t.Year == 2027)).ShouldBe(1);
        (await TargetEventCountAsync(Boreas)).ShouldBe(events + 12); // the winner's 12 months only
        clients.ForEach(c => c.Dispose());
    }
}
