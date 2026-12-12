using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    /// <summary>
    /// Unique category name per organization ignoring Turkish letter case; created by raw SQL in the Expenses migration
    /// (an expression index on <c>lower(name COLLATE turkish_icu)</c>, as the customer title).
    /// </summary>
    public const string NameIndexName = "ux_expense_categories_organization_id_name_tr";

    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.ToTable("ExpenseCategories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(40);
        builder.Property(c => c.Version).IsRowVersion();
        builder.HasIndex(c => c.OrganizationId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
