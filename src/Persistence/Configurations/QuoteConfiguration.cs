using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public const string NumberIndexName = "ux_quotes_organization_id_number";

    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.ToTable("Quotes", table => table.HasCheckConstraint("ck_quotes_amount_range", "amount > 0 AND amount <= 999999999.99"));
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Number).IsRequired().HasMaxLength(20);
        builder.Property(q => q.Title).IsRequired().HasMaxLength(200);
        builder.Property(q => q.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.Amount).HasPrecision(18, 2);
        builder.Property(q => q.ValidUntil).HasColumnType("date");
        builder.Property(q => q.ScopeNote).HasMaxLength(2000);
        builder.Property(q => q.LostReason).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.LostNote).HasMaxLength(500);
        builder.Property(q => q.ContractAmount).HasPrecision(18, 2);

        // Optimistic concurrency on PostgreSQL's xmin system column (AC-7); Npgsql maps a uint row version to it.
        builder.Property(q => q.Version).IsRowVersion();

        builder.HasIndex(q => new { q.OrganizationId, q.Number }).IsUnique().HasDatabaseName(NumberIndexName);
        builder.HasIndex(q => new { q.OrganizationId, q.Status, q.LastChangedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_quotes_organization_id_status_last_changed_at");
        builder.HasIndex(q => q.CustomerId);

        builder.HasOne<Organization>().WithMany().HasForeignKey(q => q.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(q => q.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(q => q.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(q => q.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
