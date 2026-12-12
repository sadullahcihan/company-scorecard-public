using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CompanyScorecard.Persistence.Configurations;

public class TargetYearConfiguration : IEntityTypeConfiguration<TargetYear>
{
    /// <summary>One header per organization, metric and year: two first saves of an empty year cannot both insert (plan R2).</summary>
    public const string UniqueIndexName = "ix_target_years_organization_id_metric_year";

    public const string CollectedRevenueWireName = "COLLECTED_REVENUE";

    public void Configure(EntityTypeBuilder<TargetYear> builder)
    {
        builder.ToTable("TargetYears", table => table.HasCheckConstraint("ck_target_years_year_range", "year BETWEEN 2000 AND 2100"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Metric)
            .IsRequired()
            .HasMaxLength(30)
            .HasConversion(new ValueConverter<TargetMetric, string>(
                metric => CollectedRevenueWireName,
                text => TargetMetric.CollectedRevenue));
        builder.Property(t => t.Version).IsRowVersion();
        builder.HasIndex(t => new { t.OrganizationId, t.Metric, t.Year }).IsUnique().HasDatabaseName(UniqueIndexName);
        builder.HasOne<Organization>().WithMany().HasForeignKey(t => t.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
