using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    /// <summary>
    /// Unique customer title per organization ignoring Turkish letter case. Created by raw SQL in the
    /// QuotePipeline migration (an expression index on <c>lower(title COLLATE turkish_icu)</c>).
    /// </summary>
    public const string TitleIndexName = "ux_customers_organization_id_title_tr";

    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Title).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Contact).HasMaxLength(200);
        builder.Property(c => c.Tags).IsRequired().HasColumnType("text[]").HasDefaultValueSql("'{}'");
        builder.HasIndex(c => c.OrganizationId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
