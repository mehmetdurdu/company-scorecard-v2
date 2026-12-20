using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Events;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Quotes;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever(); // ids come from the domain; new children found via navigation are inserts
        builder.Property(c => c.Title).HasMaxLength(Customer.TitleMaxLength).IsRequired();
        builder.Property(c => c.NormalizedTitle).HasMaxLength(Customer.TitleMaxLength).IsRequired();
        builder.Property(c => c.Contact).HasMaxLength(Customer.ContactMaxLength);
        builder.HasIndex(c => new { c.TenantId, c.NormalizedTitle }).IsUnique();
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedNever(); // ids come from the domain; new children found via navigation are inserts
        builder.Property(q => q.Number).HasMaxLength(32).IsRequired();
        builder.Property(q => q.Title).HasMaxLength(Quote.TitleMaxLength).IsRequired();
        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(q => q.LossReason).HasConversion<string>().HasMaxLength(16);
        builder.Property(q => q.Version).IsRowVersion(); // PostgreSQL xmin (plan R4)
        builder.HasIndex(q => new { q.TenantId, q.Year, q.Sequence }).IsUnique();
        builder.HasIndex(q => new { q.TenantId, q.Number }).IsUnique();
        builder.HasIndex(q => new { q.TenantId, q.Status });
        builder.HasOne<Organization>().WithMany().HasForeignKey(q => q.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(q => q.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(q => q.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(q => q.Revisions).WithOne().HasForeignKey(r => r.QuoteId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(q => q.Revisions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(q => q.CurrentAmount);
    }
}

internal sealed class QuoteRevisionConfiguration : IEntityTypeConfiguration<QuoteRevision>
{
    public void Configure(EntityTypeBuilder<QuoteRevision> builder)
    {
        builder.ToTable("quote_revisions");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever(); // ids come from the domain; new children found via navigation are inserts
        builder.Property(r => r.Amount)
            .HasConversion(m => m.Amount, d => Money.FromStored(d))
            .HasPrecision(18, 2);
        builder.Property(r => r.ScopeNote).HasMaxLength(QuoteRevision.ScopeNoteMaxLength);
        builder.Ignore(r => r.Label);
        builder.HasIndex(r => new { r.QuoteId, r.Number }).IsUnique();
        builder.HasIndex(r => r.TenantId);
    }
}

internal sealed class EventLogConfiguration : IEntityTypeConfiguration<EventLogEntry>
{
    public void Configure(EntityTypeBuilder<EventLogEntry> builder)
    {
        builder.ToTable("event_log");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever(); // ids come from the domain; new children found via navigation are inserts
        builder.Property(e => e.EntityType).HasMaxLength(32).IsRequired();
        builder.Property(e => e.EventType).HasMaxLength(64).IsRequired();
        builder.Property(e => e.Data).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(e => new { e.TenantId, e.EntityType, e.EntityId });
    }
}

internal sealed class QuoteCounterConfiguration : IEntityTypeConfiguration<QuoteCounter>
{
    public void Configure(EntityTypeBuilder<QuoteCounter> builder)
    {
        builder.ToTable("quote_counters");
        builder.HasKey(c => new { c.TenantId, c.Year });
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
