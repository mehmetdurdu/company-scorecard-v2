using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScoreCard.Domain.Organizations;
using ScoreCard.Domain.Targets;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Infrastructure.Persistence.Configurations;

/// <summary>
/// <c>target_years</c> (spec 0006): one row per organization and calendar year — the unique index closes the race of
/// two first saves (plan R4). 16 nullable <c>numeric(14,2)</c> targets: null is "no target", ₺0 a target (S4).
/// </summary>
internal sealed class TargetYearConfiguration : IEntityTypeConfiguration<TargetYear>
{
    public void Configure(EntityTypeBuilder<TargetYear> builder)
    {
        builder.ToTable("target_years");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever(); // ids come from the domain (Known traps)
        foreach (var name in TargetColumns)
        {
            builder.Property<decimal?>(name).HasPrecision(14, 2);
        }

        builder.Ignore(t => t.Months);
        builder.Ignore(t => t.Quarters);
        builder.Property(t => t.Version).IsRowVersion(); // PostgreSQL xmin
        builder.HasIndex(t => new { t.TenantId, t.Year }).IsUnique().HasDatabaseName(TargetIndexes.OneRowPerYear);
        builder.HasOne<Organization>().WithMany().HasForeignKey(t => t.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
    }

    private static readonly string[] TargetColumns =
    [
        nameof(TargetYear.Month01), nameof(TargetYear.Month02), nameof(TargetYear.Month03), nameof(TargetYear.Month04),
        nameof(TargetYear.Month05), nameof(TargetYear.Month06), nameof(TargetYear.Month07), nameof(TargetYear.Month08),
        nameof(TargetYear.Month09), nameof(TargetYear.Month10), nameof(TargetYear.Month11), nameof(TargetYear.Month12),
        nameof(TargetYear.Quarter1), nameof(TargetYear.Quarter2), nameof(TargetYear.Quarter3), nameof(TargetYear.Quarter4),
    ];
}

/// <summary>Index names the application recognizes in a unique violation.</summary>
internal static class TargetIndexes
{
    public const string OneRowPerYear = "ux_target_years_tenant_id_year";
}
