using System.Data.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ScoreCard.Infrastructure.Persistence;

namespace ScoreCard.Integration.Tests.Infrastructure;

/// <summary>
/// Makes races deterministic: every database command waits first, so parallel requests all read
/// before any of them writes — the interleaving a check-then-act bug needs (review 0001, M-1).
/// </summary>
public sealed class SlowDatabase : DbCommandInterceptor
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(150);

    public static WebApplicationFactory<Program> On(WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<AppDbContext>(o => o.AddInterceptors(new SlowDatabase()))));

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Delay, cancellationToken);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Delay, cancellationToken);
        return result;
    }
}
