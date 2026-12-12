using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    /// <summary>Unique index on <c>email_key</c>: one account per address across all organizations, ignoring letter case (spec 0012, requirement 4).</summary>
    public const string EmailKeyIndexName = "ix_users_email_key";

    /// <summary>The exact-e-mail unique index of spec 0005 (its name is EF's default snake-case name).</summary>
    public const string EmailIndexName = "ix_users_email";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Email).IsRequired().HasMaxLength(320);

        // Sign-in matches the e-mail exactly; the unique index is case-sensitive too (owner's decision, spec 0005).
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.EmailKey).IsRequired().HasMaxLength(320);
        builder.HasIndex(u => u.EmailKey).IsUnique().HasDatabaseName(EmailKeyIndexName);
        builder.Property(u => u.Status).IsRequired().HasConversion<string>().HasMaxLength(20).HasDefaultValue(UserStatus.Active);
        builder.Property(u => u.AccessVersion).IsRequired().HasDefaultValue(1).IsConcurrencyToken();

        // Spec 0017, Q8: every user that exists when the column arrives is not required to change.
        builder.Property(u => u.PasswordChangeRequired).IsRequired().HasDefaultValue(false);
        builder.Property(u => u.FullName).IsRequired().HasMaxLength(200);
        builder.Property(u => u.PasswordHash).IsRequired();
        builder.Property(u => u.PasswordSalt).IsRequired();
        builder.Property(u => u.Role).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Organization>().WithMany().HasForeignKey(u => u.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
