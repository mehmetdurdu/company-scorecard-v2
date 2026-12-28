using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScoreCard.Domain.Expenses;
using ScoreCard.Domain.Organizations;

namespace ScoreCard.Infrastructure.Persistence.Configurations;

/// <summary>
/// <c>expense_categories</c> (spec 0007, Requirement 7): one name per organization under the Turkish case rule — the
/// unique (tenant_id, name_key) index closes the race of two equal names (plan R4). (tenant_id, id) is an alternate key
/// so an expense's category is one of its own organization's in the database too (plan R3). The 50-category limit is a
/// trigger of the migration (plan R4, A-5).
/// </summary>
internal sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.ToTable("expense_categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever(); // ids come from the domain (Known traps)
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.Property(c => c.Name).HasMaxLength(CategoryRules.NameMaxLength);
        builder.Property(c => c.NameKey).HasMaxLength(CategoryRules.NameMaxLength);
        builder.Property(c => c.Version).IsRowVersion(); // PostgreSQL xmin
        builder.HasIndex(c => new { c.TenantId, c.NameKey }).IsUnique().HasDatabaseName(ExpenseIndexes.CategoryName);
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Database names the application recognizes in a violation.</summary>
internal static class ExpenseIndexes
{
    public const string CategoryName = "ux_expense_categories_tenant_id_name_key";
    public const string ExpenseCategory = "fk_expenses_expense_categories_tenant_id_category_id";
}
