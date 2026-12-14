using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class UserVerificationConfiguration : IEntityTypeConfiguration<UserVerification>
{
    public void Configure(EntityTypeBuilder<UserVerification> builder)
    {
        builder.ToTable("user_verifications");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Provider).HasColumnName("provider").HasMaxLength(30).IsRequired();
        builder.Property(x => x.ExternalId).HasColumnName("external_id").HasMaxLength(100);
        builder.Property(x => x.VerifiedAt).HasColumnName("verified_at").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");

        builder.HasIndex(x => new { x.UserId, x.Provider }).IsUnique();
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
    }
}
