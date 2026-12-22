using Microsoft.EntityFrameworkCore;
using Npgsql;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Quotes;
using ScoreCard.Domain.Users;
using ScoreCard.Infrastructure.Persistence;
using ScoreCard.Infrastructure.Seed;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

/// <summary>AC-4 / AC-6: revisions and event-log lines are never changed or deleted — through EF or plain SQL (plan R3).</summary>
public class AppendOnlyTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private static readonly Guid Boreas = DemoSeeder.Organizations[0].Id;

    private async Task<(Guid QuoteId, Guid RevisionId, Guid EventId)> SeedQuoteAsync()
    {
        await using var db = ContextFor(Boreas);
        var owner = await db.TenantUsers.Where(u => u.Role == Role.Owner).Select(u => u.Id).SingleAsync();
        var now = ApiFixture.Start;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var customer = Customer.Create(Guid.NewGuid(), Boreas, "Deneme Müşterisi Ltd.", null, now).Value;
        var quote = Quote.Open(Guid.NewGuid(), Boreas, new QuoteNumber(2026, 900), "Depo otomasyonu", customer.Id, owner,
            today.AddDays(30), Money.Create(395_000m).Value, "R0", today, now, owner).Value;
        var entry = EventLogEntry.Create(Boreas, "quote", quote.Id, "quote.opened", owner, now, "{}");
        db.Customers.Add(customer);
        db.Quotes.Add(quote);
        db.EventLog.Add(entry);
        await db.SaveChangesAsync();
        return (quote.Id, quote.Revisions[0].Id, entry.Id);
    }

    [Fact]
    public async Task Revision_UpdateThroughEf_Rejected()
    {
        var (_, revisionId, _) = await SeedQuoteAsync();
        await using var db = ContextFor(Boreas);
        var revision = await db.QuoteRevisions.SingleAsync(r => r.Id == revisionId);
        db.Entry(revision).Property(r => r.ScopeNote).CurrentValue = "rewritten";

        await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Revision_DeleteThroughEf_Rejected()
    {
        var (_, revisionId, _) = await SeedQuoteAsync();
        await using var db = ContextFor(Boreas);
        db.QuoteRevisions.Remove(await db.QuoteRevisions.SingleAsync(r => r.Id == revisionId));

        await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Revision_UpdateAndDeleteInSql_Rejected()
    {
        var (_, revisionId, _) = await SeedQuoteAsync();
        await using var db = ContextFor(Boreas);

        (await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE quote_revisions SET amount = 1 WHERE tenant_id = {Boreas} AND id = {revisionId}"))).SqlState.ShouldBe("23514");
        (await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"DELETE FROM quote_revisions WHERE tenant_id = {Boreas} AND id = {revisionId}"))).SqlState.ShouldBe("23514");
        (await db.QuoteRevisions.SingleAsync(r => r.Id == revisionId)).Amount.Amount.ShouldBe(395_000m);
    }

    [Fact]
    public async Task EventLog_UpdateAndDelete_Rejected()
    {
        var (_, _, eventId) = await SeedQuoteAsync();
        await using (var db = ContextFor(Boreas))
        {
            var entry = await db.EventLog.SingleAsync(e => e.Id == eventId);
            db.Entry(entry).Property(e => e.EventType).CurrentValue = "quote.forged";
            await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }

        await using var sql = ContextFor(Boreas);
        (await Should.ThrowAsync<PostgresException>(() => sql.Database.ExecuteSqlAsync(
            $"UPDATE event_log SET event_type = 'x' WHERE tenant_id = {Boreas} AND id = {eventId}"))).SqlState.ShouldBe("23514");
        (await Should.ThrowAsync<PostgresException>(() => sql.Database.ExecuteSqlAsync(
            $"DELETE FROM event_log WHERE tenant_id = {Boreas} AND id = {eventId}"))).SqlState.ShouldBe("23514");
        (await sql.EventLog.SingleAsync(e => e.Id == eventId)).EventType.ShouldBe("quote.opened");
    }

    [Fact]
    public async Task Revision_Append_Allowed()
    {
        var (quoteId, _, _) = await SeedQuoteAsync();
        await using var db = ContextFor(Boreas);
        var quote = await db.Quotes.Include(q => q.Revisions).SingleAsync(q => q.Id == quoteId);

        quote.AddRevision(Money.Create(380_000m).Value, "R1", new DateOnly(2026, 12, 20), ApiFixture.Start, Guid.NewGuid()).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync();

        (await db.QuoteRevisions.CountAsync(r => r.QuoteId == quoteId)).ShouldBe(2);
    }
}
