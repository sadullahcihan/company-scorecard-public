using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class PlanItemConfiguration : IEntityTypeConfiguration<PlanItem>
{
    public void Configure(EntityTypeBuilder<PlanItem> builder)
    {
        builder.ToTable("PlanItems", table => table.HasCheckConstraint("ck_plan_items_amount_range", "amount > 0 AND amount <= 999999999.99"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.ExpectedDate).HasColumnType("date");
        builder.Property(p => p.Amount).HasPrecision(18, 2);

        builder.HasIndex(p => p.JobId);
        builder.HasIndex(p => p.OrganizationId);

        builder.HasOne<Organization>().WithMany().HasForeignKey(p => p.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Job>().WithMany().HasForeignKey(p => p.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}
