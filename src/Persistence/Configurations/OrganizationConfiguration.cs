using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public const string FiscalYearStartMonthCheckName = "ck_organizations_fiscal_year_start_month";

    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("Organizations", table => table.HasCheckConstraint(FiscalYearStartMonthCheckName, "fiscal_year_start_month BETWEEN 1 AND 12"));
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Name).IsRequired().HasMaxLength(200);
        builder.Property(o => o.Currency).IsRequired().HasMaxLength(3);
        builder.Property(o => o.TimeZone).IsRequired().HasMaxLength(64);
        builder.Property(o => o.FiscalYearStartMonth).HasDefaultValue(1);

        // Optimistic concurrency on PostgreSQL's xmin (T-15: the naming convention skips this column).
        builder.Property(o => o.Version).IsRowVersion();
    }
}
