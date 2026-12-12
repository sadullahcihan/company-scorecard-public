using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    /// <summary>
    /// Unique per organization over every row (a cancelled number is not reused), ignoring Turkish letter case.
    /// EF cannot model an expression index: it is created in the migration with raw SQL.
    /// </summary>
    public const string NumberIndexName = "ux_invoices_organization_id_number_tr";

    /// <summary>At most one active invoice per plan item.</summary>
    public const string ActivePlanItemIndexName = "ux_invoices_plan_item_id_active";

    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices", table =>
        {
            table.HasCheckConstraint("ck_invoices_amount_range", "amount > 0 AND amount <= 999999999.99");
            table.HasCheckConstraint("ck_invoices_payment_term_days_range", "payment_term_days >= 0 AND payment_term_days <= 365");
            table.HasCheckConstraint("ck_invoices_due_date", "due_date = invoice_date + payment_term_days");
        });
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Number).IsRequired().HasMaxLength(40);
        builder.Property(i => i.InvoiceDate).HasColumnType("date");
        builder.Property(i => i.DueDate).HasColumnType("date");
        builder.Property(i => i.Amount).HasPrecision(18, 2);
        builder.Property(i => i.CancelReason).HasMaxLength(200);

        builder.HasIndex(i => i.PlanItemId).IsUnique().HasFilter("cancelled_at IS NULL").HasDatabaseName(ActivePlanItemIndexName);
        builder.HasIndex(i => i.JobId);
        builder.HasIndex(i => i.OrganizationId);

        builder.HasOne<Organization>().WithMany().HasForeignKey(i => i.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Job>().WithMany().HasForeignKey(i => i.JobId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PlanItem>().WithMany().HasForeignKey(i => i.PlanItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.CancelledByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
