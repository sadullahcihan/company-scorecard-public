using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CompanyScorecard.Persistence.Configurations;

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    /// <summary>The foreign key to the category: a category in use cannot be deleted, however the request arrives (AC-11).</summary>
    public const string CategoryForeignKeyName = "fk_expenses_expense_categories_category_id";

    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("Expenses", table =>
        {
            table.HasCheckConstraint("ck_expenses_amount_range", "amount > 0 AND amount <= 999999999.99");
            table.HasCheckConstraint(
                "ck_expenses_payment_dates",
                "(payment_status = 'PAID' AND paid_on IS NOT NULL AND due_on IS NULL) OR (payment_status = 'TO_PAY' AND due_on IS NOT NULL AND paid_on IS NULL)");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.ExpenseDate).HasColumnType("date");
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Supplier).HasMaxLength(120);
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.Property(e => e.PaymentStatus)
            .IsRequired()
            .HasMaxLength(10)
            .HasConversion(new ValueConverter<PaymentStatus, string>(
                status => ExpenseWireNames.ToWire(status),
                text => text == ExpenseWireNames.Paid ? PaymentStatus.Paid : PaymentStatus.ToPay));
        builder.Property(e => e.PaidOn).HasColumnType("date");
        builder.Property(e => e.DueOn).HasColumnType("date");

        // Optimistic concurrency on PostgreSQL's xmin (T-15: the naming convention skips this column).
        builder.Property(e => e.Version).IsRowVersion();

        builder.HasIndex(e => new { e.OrganizationId, e.ExpenseDate, e.CreatedAt })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_expenses_organization_id_expense_date_created_at");
        builder.HasIndex(e => new { e.OrganizationId, e.JobId });
        builder.HasIndex(e => new { e.OrganizationId, e.CategoryId });

        builder.HasOne<Organization>().WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExpenseCategory>().WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(CategoryForeignKeyName);
        builder.HasOne<Job>().WithMany().HasForeignKey(e => e.JobId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
