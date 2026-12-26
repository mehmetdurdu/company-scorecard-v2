using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ScoreCard.Infrastructure.Identity;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class DemoSeederTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private async Task<(int Users, int Organizations)> CountsAsync()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var organizations = await db.Database.SqlQuery<int>($"SELECT COUNT(*)::int AS \"Value\" FROM organizations").SingleAsync();
        return (await db.Users.CountAsync(), organizations);
    }

    /// <summary>Per organization: customers, quotes, revisions, distinct statuses.</summary>
    private async Task<(int Customers, int Quotes, int Revisions, int Statuses)> QuoteCountsAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        return (await db.Customers.CountAsync(), await db.Quotes.CountAsync(), await db.QuoteRevisions.CountAsync(),
            await db.Quotes.Select(q => q.Status).Distinct().CountAsync());
    }

    /// <summary>Per organization: jobs by status, jobs from a quote, won quotes still awaiting their job.</summary>
    private async Task<(int Active, int Completed, int Cancelled, int FromQuote, int AwaitingJob)> JobCountsAsync(Guid tenant)
    {
        await using var db = ContextFor(tenant);
        var won = await db.Quotes.Where(q => q.Status == Domain.Quotes.QuoteStatus.Won).Select(q => q.Id).ToListAsync();
        var converted = await db.Jobs.Where(j => j.SourceQuoteId != null).Select(j => j.SourceQuoteId!.Value).ToListAsync();
        return (await db.Jobs.CountAsync(j => j.Status == Domain.Jobs.JobStatus.Active),
            await db.Jobs.CountAsync(j => j.Status == Domain.Jobs.JobStatus.Completed),
            await db.Jobs.CountAsync(j => j.Status == Domain.Jobs.JobStatus.Cancelled),
            converted.Count,
            won.Except(converted).Count());
    }

    /// <summary>Per organization: jobs with a plan, revenue lines, and the positions of the jobs with a plan.</summary>
    private async Task<(int Plans, int Lines, string Positions)> PlanCountsAsync(int organization)
    {
        await using var db = ContextFor(DemoSeeder.Organizations[organization].Id);
        var withPlan = await db.Jobs.Where(j => j.RevenuePlanRevision > 0).Select(j => j.Id).ToListAsync();
        var positions = Enumerable.Range(1, 4).Where(p => withPlan.Contains(DemoSeeder.JobId(organization, p)));
        return (withPlan.Count, await db.RevenueLines.CountAsync(), string.Join(",", positions));
    }

    [Fact]
    public async Task Seed_RevenuePlansPerOrganization()
    {
        // Spec 0004, Requirement 15: AKTİF from a quote → 3 equal installments, TAMAMLANDI → one time; the direct
        // AKTİF job and İPTAL have none; no job is added; at least one line is overdue. Spec 0005, Requirement 14 (R-02,
        // MehmetDurdu25, 2026-12-26): the TAMAMLANDI job's line is half collected and splits, so 4 lines become 5.
        (await PlanCountsAsync(0)).ShouldBe((2, 5, "1,2"));
        (await PlanCountsAsync(1)).ShouldBe((2, 5, "1,2"));

        await using var db = ContextFor(DemoSeeder.Organizations[0].Id);
        var job = await db.Jobs.SingleAsync(j => j.Id == DemoSeeder.JobId(0, 1));
        job.RevenuePlanTemplate.ShouldBe(Domain.Jobs.AllocationTemplate.EqualInstallments);
        var lines = await db.RevenueLines.Where(l => l.JobId == job.Id).ToListAsync();
        lines.Sum(l => l.Amount).ShouldBe(job.ContractAmount.Amount);
        lines.ShouldContain(l => l.IsOverdue(new DateOnly(2026, 12, 20)));
        (await db.Jobs.CountAsync()).ShouldBe(4);
    }

    [Fact]
    public async Task Seed_PlanEvents_BeforeClosing_WithTemplateAndLines()
    {
        // Review 0004, L-1: a fresh seed sets a plan when its job opens — never after a final job closed — and the
        // event carries the template and line count (Requirement 9).
        await using var db = ContextFor(DemoSeeder.Organizations[0].Id);
        var completed = await db.Jobs.SingleAsync(j => j.Id == DemoSeeder.JobId(0, 2));
        var events = await db.EventLog.Where(e => e.EventType == "job.revenue-plan-set").ToListAsync();

        completed.RevenuePlanUpdatedAt.ShouldNotBeNull();
        DateOnly.FromDateTime(completed.RevenuePlanUpdatedAt.Value.UtcDateTime).ShouldBeLessThan(completed.ClosedOn!.Value);
        events.Count.ShouldBe(2);
        var completedEvent = events.Single(e => e.EntityId == completed.Id);
        completedEvent.OccurredAt.ShouldBe(completed.RevenuePlanUpdatedAt.Value);
        using var data = System.Text.Json.JsonDocument.Parse(completedEvent.Data);
        data.RootElement.GetProperty("template").GetString().ShouldBe("OneTime");
        data.RootElement.GetProperty("lineCount").GetInt32().ShouldBe(1);
        using var active = System.Text.Json.JsonDocument.Parse(events.Single(e => e.EntityId == DemoSeeder.JobId(0, 1)).Data);
        active.RootElement.GetProperty("template").GetString().ShouldBe("EqualInstallments");
        active.RootElement.GetProperty("lineCount").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task Seed_OnPre0004Database_AddsActivePlans()
    {
        // Round 2 M-1: a database seeded before spec 0004 gets the AKTİF job's plan on the next seed; the
        // TAMAMLANDI job is skipped (a final job's plan never changes, no seed exception) and no job is added.
        await using (var connection = new Npgsql.NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var undo = new Npgsql.NpgsqlCommand(
                """
                DELETE FROM revenue_lines;
                UPDATE jobs SET revenue_plan_template = NULL, revenue_plan_installments = NULL, revenue_plan_first_period = NULL,
                    revenue_plan_revision = 0, revenue_plan_updated_at = NULL, revenue_plan_updated_by = NULL;
                """,
                connection);
            await undo.ExecuteNonQueryAsync();
        }

        var jobsBefore = (await JobCountsAsync(DemoSeeder.Organizations[0].Id), await JobCountsAsync(DemoSeeder.Organizations[1].Id));
        (await PlanCountsAsync(0)).ShouldBe((0, 0, string.Empty));

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
        }

        (await PlanCountsAsync(0)).ShouldBe((1, 3, "1"));
        (await PlanCountsAsync(1)).ShouldBe((1, 3, "1"));
        (await JobCountsAsync(DemoSeeder.Organizations[0].Id), await JobCountsAsync(DemoSeeder.Organizations[1].Id)).ShouldBe(jobsBefore);
    }

    /// <summary>Per organization: each planned job's lines as "status amount" in plan order, and the seed's collection events.</summary>
    private async Task<(string Active, string Completed, int Events)> CollectionsAsync(int organization)
    {
        await using var db = ContextFor(DemoSeeder.Organizations[organization].Id);
        async Task<string> LinesOf(int position) => string.Join(" | ", (await db.RevenueLines
                .Where(l => l.JobId == DemoSeeder.JobId(organization, position)).OrderBy(l => l.Position).ToListAsync())
            .Select(l => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{l.Status} {l.Amount}")));
        return (await LinesOf(1), await LinesOf(2), await db.EventLog.CountAsync(e => e.EventType == "job.revenue-line-collected"));
    }

    [Fact]
    public async Task Seed_CollectionsPerOrganization()
    {
        // Spec 0005, Requirement 14 (G4): the AKTİF job's oldest line in full; half of the TAMAMLANDI job's line, which
        // splits — collected part first, the rest below; each logged as a seed collection (round 2, L-1).
        (await CollectionsAsync(0)).ShouldBe((
            "Collected 71666.66 | Pending 71666.66 | Pending 71666.68", "Collected 37250.25 | Pending 37250.25", 2));
        (await CollectionsAsync(1)).ShouldBe((
            "Collected 48833.33 | Pending 48833.33 | Pending 48833.34", "Collected 20625.00 | Pending 20625.00", 2));

        await using var db = ContextFor(DemoSeeder.Organizations[0].Id);
        var collected = await db.RevenueLines.Where(l => l.Status == Domain.Jobs.RevenueLineStatus.Collected).ToListAsync();
        collected.ShouldAllBe(l => l.CollectedOn <= l.Period.LastDay && l.CollectedOn <= new DateOnly(2026, 12, 20));
        var events = await db.EventLog.Where(e => e.EventType == "job.revenue-line-collected").ToListAsync();
        events.ShouldAllBe(e => System.Text.Json.JsonDocument.Parse(e.Data, default).RootElement.GetProperty("seed").GetBoolean());
        foreach (var position in new[] { 1, 2 })
        {
            var job = await db.Jobs.SingleAsync(j => j.Id == DemoSeeder.JobId(0, position));
            (await db.RevenueLines.Where(l => l.JobId == job.Id).SumAsync(l => l.Amount)).ShouldBe(job.ContractAmount.Amount);
        }
    }

    [Fact]
    public async Task Seed_OnPre0005Database_AddsCollections()
    {
        // A database seeded with 0004 (plans, no collection) gets the collections on the next seed; a planned job that
        // was cancelled meanwhile is skipped without a seed exception (A-2); a second run adds nothing.
        var boreasActive = DemoSeeder.JobId(0, 1);
        var boreasCompleted = DemoSeeder.JobId(0, 2);
        var egeCompleted = DemoSeeder.JobId(1, 2);
        await using (var connection = new Npgsql.NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var undo = new Npgsql.NpgsqlCommand(
                $"""
                DELETE FROM revenue_lines WHERE job_id IN ('{boreasCompleted}', '{egeCompleted}') AND position = 1;
                UPDATE revenue_lines l SET amount = j.contract_amount FROM jobs j
                    WHERE l.job_id = j.id AND j.id IN ('{boreasCompleted}', '{egeCompleted}');
                UPDATE revenue_lines SET status = 'Pending', collected_on = NULL, collection_note = NULL;
                UPDATE jobs SET status = 'Cancelled', closed_on = DATE '2026-12-01' WHERE id = '{boreasActive}';
                """,
                connection);
            await undo.ExecuteNonQueryAsync();
        }

        var eventsBefore = ((await CollectionsAsync(0)).Events, (await CollectionsAsync(1)).Events);
        (await CollectionsAsync(0)).Completed.ShouldBe("Pending 74500.50");

        for (var run = 0; run < 2; run++)
        {
            await using var scope = Fixture.Factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
        }

        var boreas = await CollectionsAsync(0);
        boreas.Active.ShouldBe("Pending 71666.66 | Pending 71666.66 | Pending 71666.68"); // cancelled: skipped (A-2)
        boreas.Completed.ShouldBe("Collected 37250.25 | Pending 37250.25");
        boreas.Events.ShouldBe(eventsBefore.Item1 + 1);
        var ege = await CollectionsAsync(1);
        ege.Active.ShouldStartWith("Collected ");
        ege.Completed.ShouldBe("Collected 20625.00 | Pending 20625.00");
        ege.Events.ShouldBe(eventsBefore.Item2 + 2);
    }

    [Fact]
    public async Task Seed_JobsPerOrganization()
    {
        // Spec 0003, Requirement 16: one AKTİF from a won quote, one direct AKTİF, one TAMAMLANDI and a won
        // quote awaiting its job in each organization; Boreas also has one İPTAL.
        (await JobCountsAsync(DemoSeeder.Organizations[0].Id)).ShouldBe((2, 1, 1, 1, 1));
        (await JobCountsAsync(DemoSeeder.Organizations[1].Id)).ShouldBe((2, 1, 0, 1, 1));

        await using var db = ContextFor(DemoSeeder.Organizations[0].Id);
        (await new JobNumberAllocator(db).NextAsync(CancellationToken.None)).Sequence.ShouldBe(5); // after İŞ-001…004
    }

    [Fact]
    public async Task Seed_Twice_SameCounts()
    {
        var boreas = DemoSeeder.Organizations[0].Id;
        var ege = DemoSeeder.Organizations[1].Id;
        var before = await CountsAsync();
        var quotesBefore = (await QuoteCountsAsync(boreas), await QuoteCountsAsync(ege));
        var jobsBefore = (await JobCountsAsync(boreas), await JobCountsAsync(ege));
        var plansBefore = (await PlanCountsAsync(0), await PlanCountsAsync(1));

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
        }

        before.ShouldBe((8, 2));
        (await CountsAsync()).ShouldBe(before);

        // Spec 0002, Requirement 15: customers and quotes in every state, never duplicated.
        quotesBefore.Item1.ShouldBe((5, 7, 10, 5)); // TASLAK, GÖNDERİLDİ, REVİZYONDA, KAZANILDI, KAYBEDİLDİ (+ spec 0003's 2025 won quote)
        quotesBefore.Item2.ShouldBe((2, 5, 6, 4)); // TASLAK, GÖNDERİLDİ, KAZANILDI, KAYBEDİLDİ (Req. 15; + spec 0003's 2025 won quote)
        (await QuoteCountsAsync(boreas), await QuoteCountsAsync(ege)).ShouldBe(quotesBefore);
        (await JobCountsAsync(boreas), await JobCountsAsync(ege)).ShouldBe(jobsBefore); // spec 0003, AC-14
        plansBefore.ShouldBe(((2, 5, "1,2"), (2, 5, "1,2"))); // spec 0005, Req. 14: the split line (R-02, MehmetDurdu25, 2026-12-26)
        (await PlanCountsAsync(0), await PlanCountsAsync(1)).ShouldBe(plansBefore); // spec 0004, AC-15

        // The counter continues after the seeded numbers: the next quote never collides.
        await using var db = ContextFor(boreas);
        (await new QuoteNumberAllocator(db).NextAsync(2026, CancellationToken.None)).Sequence.ShouldBe(7);
    }

    [Fact]
    public async Task Seed_InProduction_Refused()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        var seeder = new DemoSeeder(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>(),
            scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
            new ProductionEnvironment(),
            scope.ServiceProvider.GetRequiredService<IConfiguration>(),
            TimeProvider.System);

        await Should.ThrowAsync<InvalidOperationException>(() => seeder.SeedAsync(CancellationToken.None));
    }

    private sealed class ProductionEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "ScoreCard.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
