using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Organizations;
using ScoreCard.Infrastructure.Identity;

namespace ScoreCard.Infrastructure.Persistence.Configurations;

/// <summary>
/// <c>expenses</c> (spec 0007): <c>numeric(14,2)</c> holds ₺999.999.999.999,99 to the kuruş; the date is a <c>date</c>.
/// The category key is (tenant_id, category_id) → expense_categories (tenant_id, id), ON DELETE RESTRICT: another
/// organization's category cannot be used even outside the application, and a category in use is never deleted, not
/// even in a race (plan R3). (tenant_id, date) serves the month list and the scorecard (plan R8).
/// </summary>
internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever(); // ids come from the domain (Known traps)
        builder.Property(e => e.Amount).HasPrecision(14, 2);
        builder.Property(e => e.Description).HasMaxLength(ExpenseRules.DescriptionMaxLength);
        builder.Ignore(e => e.Values);
        builder.Property(e => e.Version).IsRowVersion(); // PostgreSQL xmin
        builder.HasIndex(e => new { e.TenantId, e.Date });
        builder.HasOne<Organization>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExpenseCategory>().WithMany()
            .HasForeignKey(e => new { e.TenantId, e.CategoryId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .HasConstraintName(ExpenseIndexes.ExpenseCategory)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(e => e.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
