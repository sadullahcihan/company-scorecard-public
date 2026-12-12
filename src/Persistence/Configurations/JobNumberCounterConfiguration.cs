using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class JobNumberCounterConfiguration : IEntityTypeConfiguration<JobNumberCounter>
{
    public void Configure(EntityTypeBuilder<JobNumberCounter> builder)
    {
        builder.ToTable("JobNumberCounters");
        builder.HasKey(c => c.OrganizationId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
