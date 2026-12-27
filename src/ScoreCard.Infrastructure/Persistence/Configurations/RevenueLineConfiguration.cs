using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Periods;

namespace ScoreCard.Infrastructure.Persistence.Configurations;

internal sealed class RevenueLineConfiguration : IEntityTypeConfiguration<RevenueLine>
{
    public void Configure(EntityTypeBuilder<RevenueLine> builder)
    {
        builder.ToTable("revenue_lines");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever(); // ids come from the domain (Known traps)
        builder.Property(l => l.Period).HasConversion(PeriodConversion.Converter).HasColumnType("date"); // the month's 1st (plan R4)
        builder.Property(l => l.Amount).HasPrecision(18, 2);
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(l => l.CollectionNote).HasMaxLength(500); // spec 0005, G2
        builder.HasIndex(l => new { l.TenantId, l.JobId });
        builder.HasOne<Organization>().WithMany().HasForeignKey(l => l.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Job>().WithMany().HasForeignKey(l => l.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>A period is stored as the first day of its month (<c>date</c>): ordering and ranges stay native (plan R4).</summary>
internal static class PeriodConversion
{
    public static readonly ValueConverter<Period, DateOnly> Converter = new(p => p.FirstDay, d => Period.FromFirstDay(d));
}
