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
        var targetsBefore = (await TargetsAsync(0), await TargetsAsync(1));
        var expensesBefore = (await ExpensesAsync(0), await ExpensesAsync(1));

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
        // Spec 0006, AC-13: targets and their history are not duplicated.
        targetsBefore.Item1.Events.Count.ShouldBe(14);
        targetsBefore.Item2.Events.Count.ShouldBe(13);
        (await TargetsAsync(0)).Years.ShouldBe(targetsBefore.Item1.Years);
        (await TargetsAsync(0)).Events.ShouldBe(targetsBefore.Item1.Events);
        (await TargetsAsync(1)).Years.ShouldBe(targetsBefore.Item2.Years);
        (await TargetsAsync(1)).Events.ShouldBe(targetsBefore.Item2.Events);
        // Spec 0007, AC-13: categories, expenses and their events are not duplicated.
        expensesBefore.Item1.Categories.Count.ShouldBe(6);
        expensesBefore.Item1.Rows.Count.ShouldBe(11);
        expensesBefore.Item1.Events.Count.ShouldBe(18);
        (await ExpensesAsync(0)).ShouldBe(expensesBefore.Item1);
        (await ExpensesAsync(1)).ShouldBe(expensesBefore.Item2);

        // The counter continues after the seeded numbers: the next quote never collides.
        await using var db = ContextFor(boreas);
        (await new QuoteNumberAllocator(db).NextAsync(2026, CancellationToken.None)).Sequence.ShouldBe(7);
    }

    /// <summary>Per organization: target rows as "year: m1..m12 | q1..q4" and the target events as "period old→new [past]", oldest first.</summary>
    private async Task<(IReadOnlyList<string> Years, IReadOnlyList<string> Events)> TargetsAsync(int organization)
    {
        await using var db = ContextFor(DemoSeeder.Organizations[organization].Id);
        var rows = await db.TargetYears.OrderBy(t => t.Year).ToListAsync();
        static string Show(decimal? v) => v?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "-";
        var years = rows.Select(r => $"{r.Year}: {string.Join(",", r.Months.Select(Show))} | {string.Join(",", r.Quarters.Select(Show))}").ToList();
        var events = (await db.EventLog.Where(e => e.EntityType == "target").OrderBy(e => e.OccurredAt).ThenBy(e => e.Id).ToListAsync())
            .Select(e => (e, Data: Application.Targets.TargetEvents.Read(e.Data)))
            .Select(x => $"{x.Data.Period} {Show(x.Data.Old)}→{Show(x.Data.New)}{(x.Data.PastPeriodCorrection ? " past" : string.Empty)}{(x.Data.Seed ? string.Empty : " NOT-SEED")}")
            .ToList();
        return (years, events);
    }

    /// <summary>Takes the targets and their events away, as in a database seeded with 0005 (the event-log trigger is lifted for it).</summary>
    private async Task RemoveTargetsAsync()
    {
        await using var connection = new Npgsql.NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            """
            ALTER TABLE event_log DISABLE TRIGGER event_log_append_only;
            DELETE FROM event_log WHERE entity_type = 'target';
            ALTER TABLE event_log ENABLE TRIGGER event_log_append_only;
            DELETE FROM target_years;
            """,
            connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task SeedAgainAsync()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Seed_TargetsPerOrganization()
    {
        // Spec 0006, Requirement 15 (G6): seed day 20.12.2026 — the 12 months of 2026; November (the month before) is
        // corrected once; Boreas' Q4 gets a manual target ₺10.000 above its months' total after the correction (L-3).
        var boreas = await TargetsAsync(0);
        boreas.Years.ShouldBe(["2026: 80000,80000,80000,80000,80000,80000,80000,80000,80000,80000,70000,80000 | -,-,-,240000"]);
        boreas.Events.Count.ShouldBe(14);
        boreas.Events.Take(13).ShouldAllBe(e => e.Contains("-→", StringComparison.Ordinal) && !e.Contains("past", StringComparison.Ordinal));
        boreas.Events.ShouldContain("2026-Q4 -→240000");
        boreas.Events[^1].ShouldBe("2026-11 80000→70000 past"); // the correction comes last (L-4)

        var ege = await TargetsAsync(1);
        ege.Years.ShouldBe(["2026: 60000,60000,60000,60000,60000,60000,60000,60000,60000,60000,55000,60000 | -,-,-,-"]);
        ege.Events.Count.ShouldBe(13);
        ege.Events[^1].ShouldBe("2026-11 60000→55000 past");

        // First entries at now − 1 day, the correction at now: the history order is fixed (L-4).
        await using var db = ContextFor(DemoSeeder.Organizations[0].Id);
        var times = await db.EventLog.Where(e => e.EntityType == "target").Select(e => e.OccurredAt).Distinct().OrderBy(t => t).ToListAsync();
        times.ShouldBe([ApiFixture.Start.AddDays(-1), ApiFixture.Start]);
    }

    [Fact]
    public async Task Seed_Targets_InJanuary_CorrectsPreviousDecember()
    {
        // R6: seed day in January → the previous year's December gets a first entry, then the change.
        await RemoveTargetsAsync();
        Fixture.Clock.Set(new DateTimeOffset(2027, 1, 10, 9, 0, 0, TimeSpan.Zero));
        await SeedAgainAsync();

        var boreas = await TargetsAsync(0);
        boreas.Years.ShouldBe([
            "2026: -,-,-,-,-,-,-,-,-,-,-,70000 | -,-,-,-",
            "2027: 80000,80000,80000,80000,80000,80000,80000,80000,80000,80000,80000,80000 | 250000,-,-,-",
        ]);
        boreas.Events.Count.ShouldBe(15);
        boreas.Events.ShouldContain("2026-12 -→80000");
        boreas.Events.ShouldContain("2027-Q1 -→250000");
        boreas.Events[^1].ShouldBe("2026-12 80000→70000 past");

        var ege = await TargetsAsync(1);
        ege.Years.ShouldBe([
            "2026: -,-,-,-,-,-,-,-,-,-,-,55000 | -,-,-,-",
            "2027: 60000,60000,60000,60000,60000,60000,60000,60000,60000,60000,60000,60000 | -,-,-,-",
        ]);
        ege.Events[^1].ShouldBe("2026-12 60000→55000 past");
    }

    [Fact]
    public async Task Seed_OnPre0006Database_AddsTargets()
    {
        // A database seeded with 0005 (no target) gets them on the next seed; a second run adds nothing.
        await RemoveTargetsAsync();
        (await TargetsAsync(0)).Years.ShouldBeEmpty();

        await SeedAgainAsync();
        await SeedAgainAsync();

        (await TargetsAsync(0)).Events.Count.ShouldBe(14);
        (await TargetsAsync(1)).Events.Count.ShouldBe(13);
        (await TargetsAsync(0)).Years.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Seed_OrganizationWithTargets_LeftAlone()
    {
        // "Hedefi zaten olan kuruma dokunulmaz": an organization that has any target keeps exactly what it has.
        await using (var db = ContextFor(DemoSeeder.Organizations[1].Id))
        {
            var owner = await db.TenantUsers.Where(u => u.Role == Domain.Users.Role.Owner).Select(u => u.Id).SingleAsync();
            (await db.TargetYears.SingleAsync()).Apply(new decimal?[12], new decimal?[4], ApiFixture.Start, owner);
            await db.SaveChangesAsync();
        }

        await SeedAgainAsync();

        (await TargetsAsync(1)).Years.ShouldBe(["2026: -,-,-,-,-,-,-,-,-,-,-,- | -,-,-,-"]);
        (await TargetsAsync(1)).Events.Count.ShouldBe(13);
    }

    /// <summary>A seeded organization's expense data: category names, expenses as "date category amount" (date order), events as "type …".</summary>
    private sealed record ExpenseSeed(IReadOnlyList<string> Categories, IReadOnlyList<string> Rows, IReadOnlyList<string> Events)
    {
        public bool Equals(ExpenseSeed? other) =>
            other is not null && Categories.SequenceEqual(other.Categories) && Rows.SequenceEqual(other.Rows) && Events.SequenceEqual(other.Events);

        public override int GetHashCode() => Rows.Count;
    }

    private async Task<ExpenseSeed> ExpensesAsync(int organization)
    {
        await using var db = ContextFor(DemoSeeder.Organizations[organization].Id);
        var categories = await db.ExpenseCategories.OrderBy(c => c.Id).ToListAsync();
        var names = categories.ToDictionary(c => c.Id, c => c.Name);
        static string Show(decimal v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        var rows = (await db.Expenses.OrderBy(e => e.Date).ThenBy(e => e.Id).ToListAsync())
            .Select(e => $"{e.Date:yyyy-MM-dd} {names[e.CategoryId]} {Show(e.Amount)}")
            .ToList();
        var events = (await db.EventLog.Where(e => e.EntityType == "expense" || e.EntityType == "expense-category")
                .ToListAsync())
            .Select(e => (e.OccurredAt, Text: Describe(e)))
            .OrderBy(e => e.OccurredAt).ThenBy(e => e.Text, StringComparer.Ordinal) // a tie on the time: Guid v7 orders nothing (Known traps)
            .Select(e => e.Text)
            .ToList();
        return new ExpenseSeed(categories.Select(c => c.Name).ToList(), rows, events);

        static string Describe(Domain.Events.EventLogEntry e)
        {
            if (e.EntityType == "expense-category")
            {
                var category = Application.Expenses.ExpenseEvents.ReadCategory(e.Data);
                return $"{e.EventType} {category.NewName}{(category.Seed ? string.Empty : " NOT-SEED")}";
            }

            var data = Application.Expenses.ExpenseEvents.Read(e.Data);
            var old = data.Old is null ? "-" : Show(data.Old.Amount);
            var @new = data.New is null ? "-" : Show(data.New.Amount);
            var past = data.PastPeriodCorrection ? $" past {string.Join(",", data.CorrectedPeriods)}" : string.Empty;
            return $"{e.EventType} {old}→{@new}{past}{(data.Seed ? string.Empty : " NOT-SEED")}";
        }
    }

    /// <summary>Takes the expenses, categories and their events away, as in a database seeded with 0006.</summary>
    private async Task RemoveExpensesAsync()
    {
        await using var connection = new Npgsql.NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            """
            ALTER TABLE event_log DISABLE TRIGGER event_log_append_only;
            DELETE FROM event_log WHERE entity_type IN ('expense', 'expense-category');
            ALTER TABLE event_log ENABLE TRIGGER event_log_append_only;
            DELETE FROM expenses;
            DELETE FROM expense_categories;
            """,
            connection);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Seed_ExpensesPerOrganization()
    {
        // Spec 0007, Requirement 15 (G8): seed day 20.12.2026 — October, November and December; November's Yazılım is
        // corrected once (a past-period correction of 2026-11); Boreas' December adds up to ₺168.430,50 (Requirement 9).
        var boreas = await ExpensesAsync(0);
        boreas.Categories.ShouldBe(["Kira", "Maaş", "Yazılım", "Pazarlama", "Ofis", "Diğer"]);
        boreas.Rows.ShouldBe([
            "2026-10-01 Kira 35000.00", "2026-10-05 Maaş 120000.00", "2026-10-20 Yazılım 4250.50",
            "2026-11-01 Kira 35000.00", "2026-11-05 Maaş 120000.00", "2026-11-20 Yazılım 3900.00",
            "2026-12-01 Kira 35000.00", "2026-12-05 Maaş 120000.00", "2026-12-20 Yazılım 4250.50", "2026-12-20 Pazarlama 8000.00",
            "2026-12-20 Ofis 1180.00",
        ]);
        boreas.Events.Count.ShouldBe(18);
        boreas.Events.Take(6).ShouldBe([.. DemoSeeder.ExpenseCategories.Select(c => $"expense-category.added {c}")], ignoreOrder: true);
        boreas.Events.Skip(6).Take(11).ShouldAllBe(e => e.StartsWith("expense.added -→", StringComparison.Ordinal) && !e.Contains("past", StringComparison.Ordinal));
        boreas.Events[^1].ShouldBe("expense.changed 4250.50→3900.00 past 2026-11"); // the correction comes last (0006 L-4)

        var ege = await ExpensesAsync(1);
        ege.Categories.ShouldBe(boreas.Categories);
        ege.Rows.ShouldBe([
            "2026-10-01 Kira 22000.00", "2026-10-05 Maaş 65000.00",
            "2026-11-01 Kira 23500.00", "2026-11-05 Maaş 65000.00",
            "2026-12-01 Kira 22000.00", "2026-12-05 Maaş 65000.00",
        ]);
        ege.Events.Count.ShouldBe(13);
        ege.Events[^1].ShouldBe("expense.changed 22000.00→23500.00 past 2026-11");

        // Additions at now − 1 day, the correction at now; the actor is the Owner.
        await using var db = ContextFor(DemoSeeder.Organizations[0].Id);
        var owner = await db.TenantUsers.Where(u => u.Role == Domain.Users.Role.Owner).Select(u => u.Id).SingleAsync();
        var logged = await db.EventLog.Where(e => e.EntityType == "expense" || e.EntityType == "expense-category")
            .Select(e => new { e.OccurredAt, e.ActorUserId }).ToListAsync();
        logged.Select(e => e.OccurredAt).Distinct().Order().ShouldBe([ApiFixture.Start.AddDays(-1), ApiFixture.Start]);
        logged.ShouldAllBe(e => e.ActorUserId == owner);
    }

    [Fact]
    public async Task Seed_Expenses_EarlyInMonth_NoFutureDates()
    {
        // R6: on the 3rd there is no Maaş (the 5th) and no Yazılım (the 20th) in the seed day's month yet.
        await RemoveExpensesAsync();
        Fixture.Clock.Set(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
        await SeedAgainAsync();

        var boreas = await ExpensesAsync(0);
        boreas.Rows.Where(r => r.StartsWith("2026-12", StringComparison.Ordinal))
            .ShouldBe(["2026-12-01 Kira 35000.00", "2026-12-03 Pazarlama 8000.00", "2026-12-03 Ofis 1180.00"]);
        boreas.Rows.Count(r => r.StartsWith("2026-10", StringComparison.Ordinal)).ShouldBe(3);
        boreas.Rows.ShouldContain("2026-11-20 Yazılım 3900.00");
        (await ExpensesAsync(1)).Rows.Where(r => r.StartsWith("2026-12", StringComparison.Ordinal)).ShouldBe(["2026-12-01 Kira 22000.00"]);
    }

    [Fact]
    public async Task Seed_Expenses_InJanuary_PreviousYear()
    {
        // R6: in January the two months before are the previous year's November and December; December is corrected.
        await RemoveExpensesAsync();
        Fixture.Clock.Set(new DateTimeOffset(2027, 1, 10, 9, 0, 0, TimeSpan.Zero));
        await SeedAgainAsync();

        var boreas = await ExpensesAsync(0);
        boreas.Rows.ShouldBe([
            "2026-11-01 Kira 35000.00", "2026-11-05 Maaş 120000.00", "2026-11-20 Yazılım 4250.50",
            "2026-12-01 Kira 35000.00", "2026-12-05 Maaş 120000.00", "2026-12-20 Yazılım 3900.00",
            "2027-01-01 Kira 35000.00", "2027-01-05 Maaş 120000.00", "2027-01-10 Pazarlama 8000.00", "2027-01-10 Ofis 1180.00",
        ]);
        boreas.Events[^1].ShouldBe("expense.changed 4250.50→3900.00 past 2026-12");
        (await ExpensesAsync(1)).Events[^1].ShouldBe("expense.changed 22000.00→23500.00 past 2026-12");
    }

    [Fact]
    public async Task Seed_OnPre0007Database_AddsExpenses()
    {
        // A database seeded with 0006 (no category, no expense) gets them on the next seed; a second run adds nothing;
        // an organization that has a category is left alone.
        var expected = (await ExpensesAsync(0), await ExpensesAsync(1));
        await RemoveExpensesAsync();
        (await ExpensesAsync(0)).Rows.ShouldBeEmpty();
        await using (var db = ContextFor(DemoSeeder.Organizations[1].Id))
        {
            db.ExpenseCategories.Add(Domain.Expenses.ExpenseCategory.Create(Guid.CreateVersion7(), DemoSeeder.Organizations[1].Id, "Liman", ApiFixture.Start));
            await db.SaveChangesAsync();
        }

        await SeedAgainAsync();
        await SeedAgainAsync();

        (await ExpensesAsync(0)).ShouldBe(expected.Item1);
        var ege = await ExpensesAsync(1);
        ege.Categories.ShouldBe(["Liman"]);
        ege.Rows.ShouldBeEmpty();
        ege.Events.ShouldBeEmpty();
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
