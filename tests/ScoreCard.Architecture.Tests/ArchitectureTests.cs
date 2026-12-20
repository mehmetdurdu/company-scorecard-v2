using System.Reflection;
using System.Text.RegularExpressions;
using NetArchTest.Rules;

namespace ScoreCard.Architecture.Tests;

/// <summary>docs/architecture.md, Forbidden dependencies AD-1…AD-6 (AD-4: TenantFilterArchitectureTests).</summary>
public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Domain.AssemblyMarker).Assembly;
    private static readonly Assembly Application = typeof(Application.AssemblyMarker).Assembly;
    private static readonly Assembly Infrastructure = typeof(Infrastructure.AssemblyMarker).Assembly;
    private static readonly Assembly PublicQuotes = typeof(PublicQuotes.AssemblyMarker).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    private static void ShouldHaveNoDependencyOn(Assembly assembly, params string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        var offenders = result.FailingTypeNames ?? [];
        offenders.ShouldBeEmpty($"{assembly.GetName().Name}: {string.Join(", ", offenders)} depend on one of: {string.Join(", ", forbidden)}");
    }

    private static string[] ReferencedAssemblyNames(Assembly assembly) =>
        [.. assembly.GetReferencedAssemblies().Select(a => a.Name!)];

    [Fact]
    public void Messages_AreAuthorizedRequests()
    {
        // Review 0001, M-3 (docs/security.md, default deny): the RBAC and tenant behaviors apply only to
        // IAuthorizedRequest messages, so a message without it would skip both silently.
        var offenders = new[] { Application, PublicQuotes, Api }
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(Mediator.IMessage).IsAssignableFrom(t)) // classes and structs
            .Where(t => !typeof(Application.Abstractions.IAuthorizedRequest).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        offenders.ShouldBeEmpty("every Mediator message declares its roles (IAuthorizedRequest)");
    }

    [Fact]
    public void Domain_HasNoDependencies()
    {
        // AD-1: only the base class library.
        ReferencedAssemblyNames(Domain)
            .Where(n => !n.StartsWith("System", StringComparison.Ordinal) && n is not "netstandard" and not "mscorlib")
            .ShouldBeEmpty();
        ShouldHaveNoDependencyOn(Domain, "Microsoft", "Mediator", "FluentValidation", "Npgsql",
            "ScoreCard.Application", "ScoreCard.Infrastructure", "ScoreCard.Api", "ScoreCard.PublicQuotes");
    }

    [Fact]
    public void Application_DoesNotDependOnOuterLayers()
    {
        // AD-2: EF Core abstractions allowed (IAppDbContext), nothing outward.
        ShouldHaveNoDependencyOn(Application, "ScoreCard.Infrastructure", "ScoreCard.Api", "ScoreCard.PublicQuotes",
            "Npgsql", "Microsoft.AspNetCore");
        ReferencedAssemblyNames(Application).ShouldNotContain(n => n.StartsWith("ScoreCard.Infrastructure", StringComparison.Ordinal));
    }

    [Fact]
    public void PublicQuotes_HasNoIdentityOrInternalApiAccess()
    {
        // AD-3
        ShouldHaveNoDependencyOn(PublicQuotes, "Microsoft.AspNetCore.Identity", "Microsoft.AspNetCore.Authentication",
            "Microsoft.IdentityModel", "System.IdentityModel", "ScoreCard.Api", "ScoreCard.Infrastructure");
        ReferencedAssemblyNames(PublicQuotes)
            .ShouldNotContain(n => n.Contains("Identity", StringComparison.Ordinal) || n == "ScoreCard.Api" || n == "ScoreCard.Infrastructure");
    }

    [Fact]
    public void RawSql_OnlyInInfrastructure()
    {
        // AD-5: the relational raw-SQL entry points live in these extension classes.
        string[] rawSql =
        [
            "Microsoft.EntityFrameworkCore.RelationalQueryableExtensions",
            "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions",
            "Npgsql.NpgsqlCommand",
            "Dapper",
        ];
        foreach (var assembly in new[] { Domain, Application, PublicQuotes, Api })
        {
            ShouldHaveNoDependencyOn(assembly, rawSql);
        }

        Infrastructure.ShouldNotBeNull();
    }

    [Fact]
    public void RawSql_CarriesTenantParameter()
    {
        // AD-5, second half (review 0001, L-6; heuristic source scan like AD-6): every raw-SQL call in
        // Infrastructure names the tenant — a tenant_id column or a {tenant…} interpolated parameter.
        var root = Path.Combine(RepoRoot(), "src", "ScoreCard.Infrastructure");
        var call = new Regex(
            @"\b(SqlQuery|SqlQueryRaw|FromSql|FromSqlRaw|FromSqlInterpolated|ExecuteSql|ExecuteSqlRaw|ExecuteSqlInterpolated)(Async)?\s*(<[^>]*>)?\s*\(",
            RegexOptions.CultureInvariant);
        var tenant = new Regex(@"tenant_id|\{\s*[A-Za-z_.]*tenant[A-Za-z_.]*\s*\}", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                 && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in call.Matches(text))
            {
                var end = text.IndexOf(';', m.Index);
                var statement = text[m.Index..(end < 0 ? text.Length : end)];
                if (!tenant.IsMatch(statement))
                {
                    offenders.Add($"{Path.GetFileName(file)}: {statement.Split('\n')[0].Trim()}");
                }
            }
        }

        offenders.ShouldBeEmpty("raw SQL must carry the tenant parameter (docs/architecture.md, AD-5)");
    }

    [Fact]
    public void Frontend_DoesNoPersistedMoneyArithmetic()
    {
        // AD-6 (heuristic guard): money arrives as decimal strings; the web never parses it into floats.
        var webSrc = Path.Combine(RepoRoot(), "web", "src");
        if (!Directory.Exists(webSrc))
        {
            return; // before the web app exists there is nothing to guard
        }

        var forbidden = new Regex(@"\bparseFloat\s*\(|\.toFixed\s*\(", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        var offenders = Directory.EnumerateFiles(webSrc, "*.ts*", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".test.ts", StringComparison.Ordinal) && !f.EndsWith(".test.tsx", StringComparison.Ordinal))
            .Where(f => forbidden.IsMatch(File.ReadAllText(f)))
            .ToList();
        offenders.ShouldBeEmpty("parseFloat/toFixed in web/src (AD-6): money stays a decimal string");
    }

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ScoreCard.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("ScoreCard.slnx not found above the test output.");
    }
}
