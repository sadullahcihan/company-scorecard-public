using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class QuoteRevisionConfiguration : IEntityTypeConfiguration<QuoteRevision>
{
    /// <summary>Backstop for AC-7: two revisions of one quote never share a number.</summary>
    public const string NumberIndexName = "ux_quote_revisions_quote_id_number";

    public void Configure(EntityTypeBuilder<QuoteRevision> builder)
    {
        builder.ToTable("QuoteRevisions");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Amount).HasPrecision(18, 2);
        builder.Property(r => r.ValidUntil).HasColumnType("date");
        builder.Property(r => r.ScopeNote).HasMaxLength(2000);
        builder.Property(r => r.ChangeNote).HasMaxLength(1000);
        builder.HasIndex(r => new { r.QuoteId, r.Number }).IsUnique().HasDatabaseName(NumberIndexName);
        builder.HasIndex(r => r.OrganizationId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Quote>().WithMany().HasForeignKey(r => r.QuoteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
