using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class TargetConfiguration : IEntityTypeConfiguration<Target>
{
    public const string UniqueIndexName = "ix_targets_target_year_id_month";
    public const string AmountCheckName = "ck_targets_amount_range";
    public const string MonthCheckName = "ck_targets_month_first_day";

    public void Configure(EntityTypeBuilder<Target> builder)
    {
        builder.ToTable("Targets", table =>
        {
            table.HasCheckConstraint(AmountCheckName, "amount >= 0 AND amount <= 999999999 AND amount = trunc(amount)");
            table.HasCheckConstraint(MonthCheckName, "extract(day from month) = 1");
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Month).HasColumnType("date");
        builder.Property(t => t.Amount).HasPrecision(18, 2);
        builder.HasIndex(t => new { t.TargetYearId, t.Month }).IsUnique().HasDatabaseName(UniqueIndexName);
        builder.HasIndex(t => t.OrganizationId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(t => t.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TargetYear>().WithMany().HasForeignKey(t => t.TargetYearId).OnDelete(DeleteBehavior.Restrict);
    }
}
