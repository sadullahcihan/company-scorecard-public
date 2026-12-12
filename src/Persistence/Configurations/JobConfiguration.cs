using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public const string NumberIndexName = "ux_jobs_organization_id_number";
    public const string QuoteIndexName = "ux_jobs_quote_id";

    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.ToTable("Jobs", table =>
        {
            table.HasCheckConstraint("ck_jobs_contract_amount_range", "contract_amount > 0 AND contract_amount <= 999999999.99");
            table.HasCheckConstraint("ck_jobs_payment_term_days_range", "payment_term_days >= 0 AND payment_term_days <= 365");
        });
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Number).IsRequired().HasMaxLength(20);
        builder.Property(j => j.Title).IsRequired().HasMaxLength(200);
        builder.Property(j => j.ContractAmount).HasPrecision(18, 2);

        // Optimistic concurrency on PostgreSQL's xmin (T-15: the naming convention skips this column).
        builder.Property(j => j.Version).IsRowVersion();

        builder.HasIndex(j => new { j.OrganizationId, j.Number }).IsUnique().HasDatabaseName(NumberIndexName);
        builder.HasIndex(j => j.QuoteId).IsUnique().HasDatabaseName(QuoteIndexName);
        builder.HasIndex(j => new { j.OrganizationId, j.LastChangedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_jobs_organization_id_last_changed_at");
        builder.HasIndex(j => j.ResponsibleUserId);
        builder.HasIndex(j => j.CustomerId);

        builder.HasOne<Organization>().WithMany().HasForeignKey(j => j.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Quote>().WithMany().HasForeignKey(j => j.QuoteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(j => j.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(j => j.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
