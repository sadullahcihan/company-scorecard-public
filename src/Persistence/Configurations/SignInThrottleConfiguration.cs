using CompanyScorecard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyScorecard.Persistence.Configurations;

public class SignInThrottleConfiguration : IEntityTypeConfiguration<SignInThrottle>
{
    public void Configure(EntityTypeBuilder<SignInThrottle> builder)
    {
        builder.ToTable("SignInThrottles", table => table.HasCheckConstraint("ck_sign_in_throttles_key_hash_length", "octet_length(key_hash) = 32"));
        builder.HasKey(t => t.KeyHash);
        builder.Property(t => t.KeyHash).HasMaxLength(32);
        builder.Property(t => t.Failures).IsRequired();
        builder.Property(t => t.Version).IsRowVersion();
        builder.HasIndex(t => t.UpdatedAt);
    }
}
