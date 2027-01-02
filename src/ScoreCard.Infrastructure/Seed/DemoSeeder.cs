using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Expenses;
using ScoreCard.Application.Targets;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Periods;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Targets;
using ScoreCard.Domain.Users;
using ScoreCard.Infrastructure.Identity;
using ScoreCard.Infrastructure.Persistence;

namespace ScoreCard.Infrastructure.Seed;

/// <summary>
/// Development demo data: two organizations, one user per role in each (spec 0001, Requirement 10),
/// customers and quotes in every state (spec 0002, Requirement 15), jobs (spec 0003, Requirement 16), revenue plans
/// (spec 0004, Requirement 15), collections (spec 0005, Requirement 14), targets (spec 0006, Requirement 15), expenses (spec 0007, Requirement 15). Idempotent;
/// refused in Production;
/// the password comes from configuration (Seed:DemoPassword). Quote dates are relative to today.
/// </summary>
public sealed class DemoSeeder(
    AppDbContext db,
    DbContextOptions<AppDbContext> dbOptions,
    UserManager<AppUser> users,
    IHostEnvironment environment,
    IConfiguration configuration,
    TimeProvider clock)
{
    public static readonly (Guid Id, string Name, string Domain)[] Organizations =
    [
        (Guid.Parse("01940000-0000-7000-8000-000000000001"), "Boreas Mühendislik A.Ş.", "boreas.example"),
        (Guid.Parse("01940000-0000-7000-8000-000000000002"), "Ege Liman İşletmeleri A.Ş.", "egeliman.example"),
    ];

    private static readonly (Role Role, string Local, string Name)[] People =
    [
        (Role.Owner, "sahip", "Selim Boreas"),
        (Role.Sales, "satis", "Aslı Demir"),
        (Role.Finance, "finans", "Murat Kaya"),
        (Role.Viewer, "izleyici", "Deniz Yılmaz"),
    ];

    /// <summary>A seeded quote: index of the organization, its position, and what happened to it.</summary>
    private sealed record SeedQuote(
        int Position, string Title, string Customer, bool BySales, int OpenedDaysAgo, int ValidDays, decimal[] Amounts,
        QuoteStatus Status, int? ClosedDaysAgo = null, LossReason? Loss = null);

    private static readonly SeedQuote[][] Quotes =
    [
        [
            new(1, "Depo otomasyonu — Faz 1", "Vega Lojistik A.Ş.", false, 45, 60, [395_000m, 380_000m], QuoteStatus.Won, 20),
            new(2, "Soğuk hava deposu yenileme", "Kuzey Gıda San. Tic. A.Ş.", true, 38, 30, [612_500m], QuoteStatus.Lost, 9, LossReason.Price),
            new(3, "Güneş santrali EPC — 2,4 MWp", "Kuzey Enerji A.Ş.", false, 25, 45, [1_920_000m, 1_860_000m, 1_840_000m], QuoteStatus.InRevision),
            new(4, "Liman vinci bakım sözleşmesi", "Marmara Liman İşletmeleri", true, 12, 30, [248_000m], QuoteStatus.Sent),
            new(5, "Arıtma tesisi otomasyon yazılımı", "Vega Lojistik A.Ş.", true, 40, 37, [129_750.50m], QuoteStatus.Sent),
            new(6, "Fabrika HVAC dönüşümü", "Atlas Tekstil A.Ş.", true, 2, 30, [86_400m], QuoteStatus.Draft),
            new(7, "Fabrika enerji izleme sistemi", "Atlas Tekstil A.Ş.", false, 400, 30, [215_000m], QuoteStatus.Won, 380),
        ],
        [
            new(1, "Rıhtım aydınlatma yenileme", "Körfez Enerji A.Ş.", true, 16, 30, [174_000m], QuoteStatus.Sent),
            new(2, "Konteyner sahası kamera sistemi", "Ege Gümrük Müşavirliği", false, 30, 30, [92_300m, 88_900m], QuoteStatus.Won, 6),
            new(3, "Römorkör bakım paketi", "Körfez Enerji A.Ş.", false, 3, 30, [57_000m], QuoteStatus.Draft),
            new(4, "Gümrük sahası bariyer sistemi", "Ege Gümrük Müşavirliği", true, 20, 30, [64_500m], QuoteStatus.Lost, 4, LossReason.Competitor),
            new(5, "Liman ofisi yangın algılama", "Körfez Enerji A.Ş.", false, 390, 30, [146_500m], QuoteStatus.Won, 370),
        ],
    ];

    /// <summary>
    /// A seeded job (spec 0003, Requirement 16): from a seeded won quote (<see cref="FromQuote"/>) or direct.
    /// Each organization: one AKTİF job from a won quote, one direct AKTİF, one TAMAMLANDI, and one won quote
    /// still awaiting its job (Boreas 1, Ege 2); Boreas also has one İPTAL. Quotes of the previous year, so
    /// this year's quote numbers and this quarter's win rate are those of spec 0002.
    /// </summary>
    private sealed record SeedJob(
        int Position, int? FromQuote, string Title, string Customer, decimal Amount, int OpenedDaysAgo, int StartDaysAgo,
        JobStatus Status = JobStatus.Active, int? ClosedDaysAgo = null, string? Note = null, SeedPlan Plan = SeedPlan.None);

    /// <summary>
    /// Spec 0004, Requirement 15: the AKTİF job from a quote gets 3 equal installments from its start month (a year
    /// ago, so GECİKTİ shows), the TAMAMLANDI job a one-time plan; the direct AKTİF job and İPTAL stay without one.
    /// </summary>
    private enum SeedPlan
    {
        None,
        ThreeInstallments,
        OneTime,
    }

    private static readonly SeedJob[][] Jobs =
    [
        [
            new(1, 7, "Fabrika enerji izleme sistemi", "Atlas Tekstil A.Ş.", 0m, 375, 365, Plan: SeedPlan.ThreeInstallments),
            new(2, null, "Kazan dairesi revizyonu", "Kuzey Gıda San. Tic. A.Ş.", 74_500.50m, 130, 120, JobStatus.Completed, 40, Plan: SeedPlan.OneTime),
            new(3, null, "Depo raf sistemi montajı", "Marmara Liman İşletmeleri", 58_000m, 70, 60, JobStatus.Cancelled, 50, "Müşteri projeyi erteledi."),
            new(4, null, "Bakım ve işletme sözleşmesi 2027", "Vega Lojistik A.Ş.", 240_000m, 35, 30),
        ],
        [
            new(1, 5, "Liman ofisi yangın algılama", "Körfez Enerji A.Ş.", 0m, 365, 360, Plan: SeedPlan.ThreeInstallments),
            new(2, null, "Gümrük sahası aydınlatma", "Ege Gümrük Müşavirliği", 41_250m, 100, 90, JobStatus.Completed, 15, Plan: SeedPlan.OneTime),
            new(3, null, "Rıhtım vinç bakımı 2027", "Körfez Enerji A.Ş.", 132_000m, 25, 20),
        ],
    ];

    /// <summary>Fixed id of a seeded quote (organization index 0/1, position 1…): the isolation suite probes them.</summary>
    public static Guid QuoteId(int organization, int position) =>
        Guid.Parse($"01940000-0000-7000-8{organization + 1:D3}-{position:D12}");

    /// <summary>Fixed id of a seeded job (organization index 0/1, position 1…): the isolation suite probes them.</summary>
    public static Guid JobId(int organization, int position) =>
        Guid.Parse($"01940000-0000-7000-9{organization + 1:D3}-{position:D12}");

    public async Task SeedAsync(CancellationToken ct)
    {
        if (environment.IsProduction())
        {
            throw new InvalidOperationException("The demo seed never runs in Production.");
        }

        var password = configuration["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Seed:DemoPassword is not set (user-secrets or .env; see .env.example).");
        }

        foreach (var (tenantId, name, domain) in Organizations)
        {
            // Organizations are tenant-filtered and the seeder has no tenant context, so existence is checked
            // with parameterized SQL whose only parameter is the tenant id itself (AD-5; no IgnoreQueryFilters).
            var exists = await db.Database.SqlQuery<int>($"SELECT 1 AS \"Value\" FROM organizations WHERE id = {tenantId}")
                .AnyAsync(ct).ConfigureAwait(false);
            if (!exists)
            {
                db.Organizations.Add(Organization.Create(tenantId, name));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            foreach (var (role, local, person) in People)
            {
                var email = $"{local}@{domain}";
                if (await users.FindByEmailAsync(email).ConfigureAwait(false) is not null)
                {
                    continue;
                }

                var user = new AppUser
                {
                    Id = Guid.CreateVersion7(),
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    TenantId = tenantId,
                    Role = role,
                    DisplayName = person,
                };
                var result = await users.CreateAsync(user, password).ConfigureAwait(false);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
        }

        for (var index = 0; index < Organizations.Length; index++)
        {
            await SeedQuotesAsync(index, ct).ConfigureAwait(false);
            await SeedPlansAsync(index, ct).ConfigureAwait(false);
            await SeedCollectionsAsync(index, ct).ConfigureAwait(false);
            await SeedTargetsAsync(index, ct).ConfigureAwait(false);
            await SeedExpensesAsync(index, ct).ConfigureAwait(false);
        }
    }

    /// <summary>The categories every organization gets (spec 0007, Requirement 15), in this order (positions 1…6).</summary>
    public static readonly string[] ExpenseCategories = ["Kira", "Maaş", "Yazılım", "Pazarlama", "Ofis", "Diğer"];

    /// <summary>A seeded monthly expense: its category position, day of the month, description and amount.</summary>
    private sealed record SeedExpense(int Category, int Day, string Description, decimal Amount);

    /// <summary>Spec 0007, Requirement 15 (G8): each organization's expenses in the seed day's month and the two before it.</summary>
    private static readonly SeedExpense[][] MonthlyExpenses =
    [
        [new(1, 1, "Ofis kirası", 35_000m), new(2, 5, "Maaşlar", 120_000m), new(3, 20, "Yazılım abonelikleri", 4_250.50m)],
        [new(1, 1, "Liman ofisi kirası", 22_000m), new(2, 5, "Maaşlar", 65_000m)],
    ];

    /// <summary>Boreas' extra expenses on the seed day itself (Requirement 15).</summary>
    private static readonly SeedExpense[] SeedDayExpenses =
        [new(4, 0, "Reklam kampanyası", 8_000m), new(5, 0, "Ofis malzemeleri", 1_180m)];

    /// <summary>The ended month's expense changed once (G8): Boreas Yazılım ₺4.250,50 → ₺3.900, Ege Kira ₺22.000 → ₺23.500.</summary>
    public static readonly (int Category, decimal Amount)[] ExpenseCorrections = [(3, 3_900m), (1, 23_500m)];

    /// <summary>Fixed id of a seeded expense (organization index 0/1, position 1…): the isolation suite probes them.</summary>
    public static Guid ExpenseId(int organization, int position) =>
        Guid.Parse($"01940000-0000-7000-a{organization + 1:D3}-{position:D12}");

    /// <summary>Fixed id of a seeded expense category (organization index 0/1, position 1…6 as in <see cref="ExpenseCategories"/>).</summary>
    public static Guid ExpenseCategoryId(int organization, int position) =>
        Guid.Parse($"01940000-0000-7000-b{organization + 1:D3}-{position:D12}");

    /// <summary>
    /// Spec 0007, Requirement 15 (G8; plan R6): the six categories, then for the seed day's month and the two before it
    /// the organization's monthly expenses — never dated after the seed day (no Maaş before the 5th, no Yazılım before the
    /// 20th) — and Boreas' two seed-day expenses. One expense of the month before the seed day's month is changed once:
    /// a past-period correction of that month. Additions are logged at now − 1 day, the correction at now (0006 L-4), as
    /// the Owner, marked seed. An organization that has any category or expense is left alone, so a database seeded
    /// before 0007 gets them and a second run adds nothing.
    /// </summary>
    private async Task SeedExpensesAsync(int index, CancellationToken ct)
    {
        var (tenantId, _, domain) = Organizations[index];
        var owner = (await users.FindByEmailAsync($"sahip@{domain}").ConfigureAwait(false))!.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Organization.DefaultTimeZoneId);
        var now = clock.GetUtcNow();
        var earlier = now.AddDays(-1);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        await using var scoped = new AppDbContext(dbOptions, new SeedCaller(tenantId, owner));
        if (await scoped.ExpenseCategories.AnyAsync(ct).ConfigureAwait(false) || await scoped.Expenses.AnyAsync(ct).ConfigureAwait(false))
        {
            return; // has categories or expenses: never touched again
        }

        var names = new Dictionary<Guid, string>();
        for (var position = 1; position <= ExpenseCategories.Length; position++)
        {
            var category = ExpenseCategory.Create(ExpenseCategoryId(index, position), tenantId, ExpenseCategories[position - 1], earlier);
            names[category.Id] = category.Name;
            scoped.ExpenseCategories.Add(category);
            scoped.EventLog.Add(ExpenseEvents.OfCategory(category, ExpenseEvents.CategoryAdded, null, category.Name, owner, earlier, seed: true));
        }

        var current = Period.From(today);
        var expenses = new List<(SeedExpense Seed, Expense Expense)>();
        void Add(SeedExpense seed, DateOnly date)
        {
            var values = new ExpenseSnapshot(date, ExpenseCategoryId(index, seed.Category), seed.Description, seed.Amount);
            if (ExpenseRules.Check(new ExpenseInput(values.Date, values.CategoryId, values.Description, values.Amount), true, today) is not null)
            {
                throw new InvalidOperationException($"Seed expense '{seed.Description}' breaks a domain rule.");
            }

            var expense = Expense.Create(ExpenseId(index, expenses.Count + 1), tenantId, values, earlier, owner);
            expenses.Add((seed, expense));
            scoped.Expenses.Add(expense);
            scoped.EventLog.Add(ExpenseEvents.Of(expense, null, values, names, today, owner, earlier, seed: true));
        }

        foreach (var month in new[] { current.AddMonths(-2), current.AddMonths(-1), current })
        {
            foreach (var seed in MonthlyExpenses[index].Where(e => month < current || e.Day <= today.Day))
            {
                Add(seed, new DateOnly(month.Year, month.Month, seed.Day));
            }
        }

        if (index == 0)
        {
            foreach (var seed in SeedDayExpenses)
            {
                Add(seed, today);
            }
        }

        var (correctedCategory, correctedAmount) = ExpenseCorrections[index];
        var ended = expenses.Single(e => e.Seed.Category == correctedCategory && Period.From(e.Expense.Date) == current.AddMonths(-1)).Expense;
        var change = ended.Update(ended.Values with { Amount = correctedAmount }, now, owner)!;
        scoped.EventLog.Add(ExpenseEvents.Of(ended, change.Old, change.New, names, today, owner, now, seed: true));
        await scoped.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>The month target of each organization (spec 0006, G6): Boreas ₺80.000, Ege ₺60.000.</summary>
    public static readonly decimal[] MonthTargets = [80_000m, 60_000m];

    /// <summary>The corrected target of the ended month (G6): Boreas ₺70.000, Ege ₺55.000.</summary>
    public static readonly decimal[] CorrectedTargets = [70_000m, 55_000m];

    /// <summary>Boreas' manual target for the seed day's quarter is its months' total plus this (G6; plan L-3).</summary>
    public const decimal ManualQuarterExtra = 10_000m;

    /// <summary>
    /// Spec 0006, Requirement 15 (G6; plan R6): the 12 months of the seed day's calendar year get the organization's
    /// month target; Boreas' current quarter a manual target ₺10.000 above its months' total after the correction; the
    /// month before the seed day's month is changed once — a past-period correction. In January that month is the
    /// previous December: it gets a first entry, then the change. First entries are logged at now − 1 day, the
    /// correction at now, so the history order is fixed (L-4). An organization that has any target is left alone, so a
    /// database seeded before 0006 gets them and a second run adds nothing. Logged like the screen does, as the Owner.
    /// </summary>
    private async Task SeedTargetsAsync(int index, CancellationToken ct)
    {
        var (tenantId, _, domain) = Organizations[index];
        var owner = (await users.FindByEmailAsync($"sahip@{domain}").ConfigureAwait(false))!.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Organization.DefaultTimeZoneId);
        var now = clock.GetUtcNow();
        var earlier = now.AddDays(-1);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        await using var scoped = new AppDbContext(dbOptions, new SeedCaller(tenantId, owner));
        if (await scoped.TargetYears.AnyAsync(ct).ConfigureAwait(false))
        {
            return; // has targets: never touched again
        }

        var ended = Period.From(today).AddMonths(-1);
        var current = TargetYear.Create(tenantId, today.Year, earlier);
        var months = Enumerable.Repeat<decimal?>(MonthTargets[index], 12).ToArray();
        var corrected = months.ToArray();
        if (ended.Year == today.Year)
        {
            corrected[ended.Month - 1] = CorrectedTargets[index];
        }

        var quarters = new decimal?[4];
        if (index == 0)
        {
            var quarter = CalendarQuarter.From(today).Quarter;
            quarters[quarter - 1] = corrected.Skip((quarter - 1) * 3).Take(3).Sum() + ManualQuarterExtra;
        }

        scoped.TargetYears.Add(current);
        Log(scoped, current, current.Apply(months, quarters, earlier, owner), today, owner, earlier);
        var target = current;
        if (ended.Year != today.Year)
        {
            target = TargetYear.Create(tenantId, ended.Year, earlier);
            var december = new decimal?[12];
            december[11] = MonthTargets[index];
            scoped.TargetYears.Add(target);
            Log(scoped, target, target.Apply(december, new decimal?[4], earlier, owner), today, owner, earlier);
            corrected = december.ToArray();
            corrected[11] = CorrectedTargets[index];
        }

        Log(scoped, target, target.Apply(corrected, target.Quarters, now, owner), today, owner, now);
        await scoped.SaveChangesAsync(ct).ConfigureAwait(false);

        static void Log(AppDbContext context, TargetYear year, IReadOnlyList<TargetChange> changes, DateOnly today, Guid owner, DateTimeOffset at)
        {
            foreach (var change in changes)
            {
                context.EventLog.Add(TargetEvents.Of(year, change, today, owner, at, seed: true));
            }
        }
    }

    /// <summary>
    /// Spec 0005, Requirement 14 (G4): the AKTİF job's oldest line is collected in full, the TAMAMLANDI job's one line
    /// half (the line splits; an odd kuruş stays with the rest). Its own check, so a database seeded before 0005 gets
    /// them too: a planned job with no collected line, not cancelled (A-2). Each collection is dated within its period
    /// or today, never in the future, and logged like one made on the screen (plan check round 2, L-1).
    /// </summary>
    private async Task SeedCollectionsAsync(int index, CancellationToken ct)
    {
        var (tenantId, _, domain) = Organizations[index];
        var owner = (await users.FindByEmailAsync($"sahip@{domain}").ConfigureAwait(false))!.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Organization.DefaultTimeZoneId);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        await using var scoped = new AppDbContext(dbOptions, new SeedCaller(tenantId, owner));
        foreach (var seed in Jobs[index].Where(j => j.Plan != SeedPlan.None))
        {
            var job = await scoped.Jobs.SingleOrDefaultAsync(j => j.Id == JobId(index, seed.Position), ct).ConfigureAwait(false);
            if (job is null || !job.HasRevenuePlan || job.Status == JobStatus.Cancelled)
            {
                continue;
            }

            var lines = await scoped.RevenueLines.Where(l => l.JobId == job.Id).OrderBy(l => l.Position).ToListAsync(ct).ConfigureAwait(false);
            if (lines.Count == 0 || lines.Any(l => l.IsCollected))
            {
                continue;
            }

            var line = lines[0];
            var amount = seed.Plan == SeedPlan.ThreeInstallments ? line.Amount : decimal.Floor(line.Amount * 100m / 2m) / 100m;
            var date = line.Period.LastDay < today ? line.Period.LastDay : today;
            var collected = line.Collect(amount, date, null, line.Position + 1);
            if (!collected.IsSuccess || job.RecordCollection(now) is not null)
            {
                throw new InvalidOperationException($"Seed collection of '{job.Title}' breaks a domain rule.");
            }

            if (collected.Value is { } remainder)
            {
                foreach (var later in lines.Skip(1))
                {
                    later.MoveTo(later.Position + 1);
                }

                scoped.RevenueLines.Add(remainder);
            }

            var data = JsonSerializer.Serialize(new
            {
                seed = true,
                lineId = line.Id,
                period = line.Period.ToString(),
                amount,
                collectedOn = date,
                remainder = collected.Value?.Amount,
            });
            scoped.EventLog.Add(EventLogEntry.Create(job.TenantId, "job", job.Id, "job.revenue-line-collected", owner, now, data));
        }

        await scoped.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Plans for a database seeded before spec 0004 (round 2 M-1): its own check, outside the quotes' one. Only an
    /// AKTİF job without a plan gets one — no seed path writes a plan to a final job (spec Requirement 15, R-08).
    /// The jobs are tenant-filtered, so this reads them through a context bound to the organization.
    /// </summary>
    private async Task SeedPlansAsync(int index, CancellationToken ct)
    {
        var (tenantId, _, domain) = Organizations[index];
        var owner = (await users.FindByEmailAsync($"sahip@{domain}").ConfigureAwait(false))!.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Organization.DefaultTimeZoneId);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        await using var scoped = new AppDbContext(dbOptions, new SeedCaller(tenantId, owner));
        foreach (var seed in Jobs[index].Where(j => j.Plan != SeedPlan.None))
        {
            var job = await scoped.Jobs.SingleOrDefaultAsync(j => j.Id == JobId(index, seed.Position), ct).ConfigureAwait(false);
            if (job is null || job.HasRevenuePlan || job.Status.IsFinal())
            {
                continue;
            }

            SetPlan(scoped, job, seed.Plan, owner, today, now);
        }

        await scoped.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Sets a seeded job's plan through the domain (the same rules as the editor) and logs it at <paramref name="at"/>:
    /// a fresh seed sets it when the job opens, so a final job's plan never reads as written after it closed (review
    /// 0004, L-1); a database seeded before 0004 gets it now. The event carries what Requirement 9 asks.
    /// </summary>
    private static void SetPlan(AppDbContext context, Job job, SeedPlan plan, Guid owner, DateOnly today, DateTimeOffset at)
    {
        var template = plan == SeedPlan.ThreeInstallments ? AllocationTemplate.EqualInstallments : AllocationTemplate.OneTime;
        int? installments = plan == SeedPlan.ThreeInstallments ? 3 : null;
        var first = Period.From(job.StartDate);
        var lines = Allocation.FromTemplate(template, job.ContractAmount, installments, first, job.StartDate);
        var change = lines.IsSuccess
            ? job.SetRevenuePlan(template, installments, first, [.. lines.Value.Select(l => new PlanLineInput(l.Period, l.Amount))], [], today, at, owner)
            : Result<RevenuePlanChange>.Fail(lines.Error!);
        if (!change.IsSuccess)
        {
            throw new InvalidOperationException($"Seed plan of '{job.Title}' breaks a domain rule.");
        }

        context.RevenueLines.AddRange(RevenueLine.For(job, change.Value.Lines));
        var data = JsonSerializer.Serialize(new
        {
            seed = true,
            template = template.ToString(),
            installments,
            lineCount = change.Value.Lines.Count,
            pastPeriodCorrection = false,
        });
        context.EventLog.Add(EventLogEntry.Create(job.TenantId, "job", job.Id, "job.revenue-plan-set", owner, at, data));
    }

    /// <summary>The seeder acting inside one organization (tenant filter), as its Owner.</summary>
    private sealed class SeedCaller(Guid tenantId, Guid ownerId) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid UserId => ownerId;

        public Guid TenantId => tenantId;

        public Role Role => Role.Owner;

        public string DisplayName => "seed";
    }

    private async Task SeedQuotesAsync(int index, CancellationToken ct)
    {
        var (tenantId, _, domain) = Organizations[index];
        if (await db.Database.SqlQuery<int>($"SELECT 1 AS \"Value\" FROM quotes WHERE tenant_id = {tenantId}")
                .AnyAsync(ct).ConfigureAwait(false))
        {
            return; // seeded before: never duplicated
        }

        var owner = (await users.FindByEmailAsync($"sahip@{domain}").ConfigureAwait(false))!.Id;
        var sales = (await users.FindByEmailAsync($"satis@{domain}").ConfigureAwait(false))!.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Organization.DefaultTimeZoneId);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        var customers = new Dictionary<string, Customer>(StringComparer.Ordinal);
        var quotes = new Dictionary<int, Quote>();
        var sequences = new Dictionary<int, int>();
        foreach (var seed in Quotes[index].OrderBy(q => q.OpenedDaysAgo).Reverse())
        {
            var opened = today.AddDays(-seed.OpenedDaysAgo);
            var openedAt = now.AddDays(-seed.OpenedDaysAgo);
            if (!customers.TryGetValue(seed.Customer, out var customer))
            {
                customer = Customer.Create(Guid.CreateVersion7(), tenantId, seed.Customer, null, openedAt).Value;
                customers[seed.Customer] = customer;
                db.Customers.Add(customer);
            }

            var sequence = sequences[opened.Year] = sequences.GetValueOrDefault(opened.Year) + 1;
            var responsible = seed.BySales ? sales : owner;
            var quote = Quote.Open(
                QuoteId(index, seed.Position), tenantId, new QuoteNumber(opened.Year, sequence), seed.Title, customer.Id,
                responsible, opened.AddDays(seed.ValidDays), Money.Create(seed.Amounts[0]).Value, "İlk teklif.", opened, openedAt, responsible).Value;
            Replay(quote, seed, today, now, responsible);
            quotes[seed.Position] = quote;
            db.Quotes.Add(quote);
            db.EventLog.Add(EventLogEntry.Create(tenantId, "quote", quote.Id, "quote.opened", responsible, openedAt, "{\"seed\":true}"));
        }

        var lastJob = SeedJobs(index, quotes, customers, owner, today, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO job_counters (tenant_id, last_sequence) VALUES ({tenantId}, {lastJob})
            ON CONFLICT (tenant_id) DO UPDATE SET last_sequence = GREATEST(job_counters.last_sequence, {lastJob})
            """, ct).ConfigureAwait(false);
        foreach (var (year, last) in sequences)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO quote_counters (tenant_id, year, last_sequence) VALUES ({tenantId}, {year}, {last})
                ON CONFLICT (tenant_id, year) DO UPDATE SET last_sequence = GREATEST(quote_counters.last_sequence, {last})
                """, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opens and closes the seeded jobs through the domain, with the quotes seeded in the same unit of work; returns the last number.</summary>
    private int SeedJobs(
        int index, Dictionary<int, Quote> quotes, Dictionary<string, Customer> customers, Guid owner, DateOnly today, DateTimeOffset now)
    {
        var sequence = 0;
        foreach (var seed in Jobs[index].OrderByDescending(j => j.OpenedDaysAgo))
        {
            var openedOn = today.AddDays(-seed.OpenedDaysAgo);
            var openedAt = now.AddDays(-seed.OpenedDaysAgo);
            var start = today.AddDays(-seed.StartDaysAgo);
            var number = new JobNumber(++sequence);
            var job = seed.FromQuote is { } position
                ? Job.FromQuote(JobId(index, seed.Position), number, quotes[position], seed.Title, start, openedOn, openedAt, owner)
                : Job.Direct(JobId(index, seed.Position), Organizations[index].Id, number, seed.Title, customers[seed.Customer].Id,
                    Money.Create(seed.Amount).Value, start, openedOn, openedAt, owner);
            if (!job.IsSuccess)
            {
                throw new InvalidOperationException($"Seed job '{seed.Title}' breaks a domain rule.");
            }

            if (seed.Plan != SeedPlan.None)
            {
                // Before closing: a final job's plan never changes, in the seed too (L-3).
                SetPlan(db, job.Value, seed.Plan, owner, openedOn, openedAt);
            }

            if (seed.ClosedDaysAgo is { } closed)
            {
                var action = seed.Status == JobStatus.Completed ? JobAction.Complete : JobAction.Cancel;
                if (!job.Value.Apply(action, seed.Note, today.AddDays(-closed), now.AddDays(-closed), owner).IsSuccess)
                {
                    throw new InvalidOperationException($"Seed job '{seed.Title}' cannot be closed.");
                }
            }

            db.Jobs.Add(job.Value);
            db.EventLog.Add(EventLogEntry.Create(
                job.Value.TenantId, "job", job.Value.Id, "job.opened", owner, openedAt, "{\"seed\":true}"));
        }

        return sequence;
    }

    /// <summary>Walks a seeded quote to its state through the domain, so seed data obeys the same rules.</summary>
    private static void Replay(Quote quote, SeedQuote seed, DateOnly today, DateTimeOffset now, Guid actor)
    {
        var day = today.AddDays(-seed.OpenedDaysAgo + 1);
        var at = now.AddDays(-seed.OpenedDaysAgo + 1);
        var extra = seed.Amounts.Skip(1).ToList();
        void Must(bool ok)
        {
            if (!ok)
            {
                throw new InvalidOperationException($"Seed quote '{seed.Title}' breaks a domain rule.");
            }
        }

        if (seed.Status == QuoteStatus.InRevision)
        {
            Must(quote.Apply(QuoteAction.Send, null, day, at).IsSuccess);
            Must(quote.Apply(QuoteAction.StartRevision, null, day, at).IsSuccess);
        }

        foreach (var amount in extra)
        {
            Must(quote.AddRevision(Money.Create(amount).Value, "Müşteri talebiyle güncellendi.", day, at, actor).IsSuccess);
        }

        if (seed.Status is QuoteStatus.Sent or QuoteStatus.Won or QuoteStatus.Lost)
        {
            Must(quote.Apply(QuoteAction.Send, null, day, at).IsSuccess);
        }

        if (seed.ClosedDaysAgo is { } closed)
        {
            var action = seed.Status == QuoteStatus.Won ? QuoteAction.Win : QuoteAction.Lose;
            Must(quote.Apply(action, seed.Loss, today.AddDays(-closed), now.AddDays(-closed)).IsSuccess);
        }
    }
}
