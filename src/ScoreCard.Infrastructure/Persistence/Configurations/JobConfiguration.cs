using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Customers;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Quotes;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Infrastructure.Persistence.Configurations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever(); // ids come from the domain
        builder.Property(j => j.Number).HasMaxLength(32).IsRequired();
        builder.Property(j => j.Title).HasMaxLength(Job.TitleMaxLength).IsRequired();
        builder.Property(j => j.ContractAmount)
            .HasConversion(m => m.Amount, d => Money.FromStored(d))
            .HasPrecision(18, 2);
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(j => j.CancelNote).HasMaxLength(Job.CancelNoteMaxLength);
        builder.Property(j => j.RevenuePlanTemplate).HasConversion<string>().HasMaxLength(24);
        builder.Property(j => j.RevenuePlanFirstPeriod).HasConversion(PeriodConversion.Converter).HasColumnType("date");
        builder.Ignore(j => j.HasRevenuePlan);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(j => j.RevenuePlanUpdatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.Property(j => j.Version).IsRowVersion(); // PostgreSQL xmin (as quotes, plan 0002 R4)
        builder.Ignore(j => j.JobNumber);
        builder.HasIndex(j => new { j.TenantId, j.Sequence }).IsUnique();
        builder.HasIndex(j => new { j.TenantId, j.Number }).IsUnique();
        // One quote, at most one job (BR-3) — whatever the job's status, so a cancelled job's quote
        // never becomes a job again (spec 0003, K6). Closes the race of two concurrent openings (plan R1).
        builder.HasIndex(j => new { j.TenantId, j.SourceQuoteId })
            .IsUnique()
            .HasFilter("source_quote_id IS NOT NULL")
            .HasDatabaseName(JobIndexes.OneJobPerQuote);
        builder.HasIndex(j => new { j.TenantId, j.Status });
        builder.HasOne<Organization>().WithMany().HasForeignKey(j => j.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(j => j.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Quote>().WithMany().HasForeignKey(j => j.SourceQuoteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(j => j.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(j => j.ClosedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class JobCounterConfiguration : IEntityTypeConfiguration<JobCounter>
{
    public void Configure(EntityTypeBuilder<JobCounter> builder)
    {
        builder.ToTable("job_counters");
        builder.HasKey(c => c.TenantId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Index names the application recognizes in a unique violation.</summary>
internal static class JobIndexes
{
    public const string OneJobPerQuote = "ux_jobs_tenant_id_source_quote_id";
}
