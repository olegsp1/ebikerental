using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class UserSensitiveConfiguration : IEntityTypeConfiguration<UserSensitive>
{
    public void Configure(EntityTypeBuilder<UserSensitive> builder)
    {
        builder.ToTable("user_sensitive");
        builder.HasKey(x => x.UserId);

        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.PassportEnc).HasColumnName("passport_enc").HasColumnType("bytea");
        builder.Property(x => x.DocumentScanKey).HasColumnName("document_scan_key").HasMaxLength(255);
        builder.Property(x => x.RetentionUntil).HasColumnName("retention_until").IsRequired();

        builder.HasOne(x => x.User)
            .WithOne()
            .HasForeignKey<UserSensitive>(x => x.UserId);
    }
}
