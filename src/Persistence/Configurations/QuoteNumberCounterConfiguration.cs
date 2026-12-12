using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class QuoteNumberCounterConfiguration : IEntityTypeConfiguration<QuoteNumberCounter>
{
    public void Configure(EntityTypeBuilder<QuoteNumberCounter> builder)
    {
        builder.ToTable("QuoteNumberCounters");
        builder.HasKey(c => new { c.OrganizationId, c.Year });
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
