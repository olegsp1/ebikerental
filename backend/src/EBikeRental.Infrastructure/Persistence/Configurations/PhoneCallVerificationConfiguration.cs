using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class PhoneCallVerificationConfiguration
    : IEntityTypeConfiguration<PhoneCallVerification>
{
    public void Configure(EntityTypeBuilder<PhoneCallVerification> builder)
    {
        builder.ToTable("phone_call_verifications");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(20).IsRequired();
        builder.Property(x => x.ProviderCheckId)
            .HasColumnName("provider_check_id")
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(x => x.CallPhone)
            .HasColumnName("call_phone")
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.CallPhonePretty)
            .HasColumnName("call_phone_pretty")
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.CallPhone2).HasColumnName("call_phone2").HasMaxLength(20);
        builder.Property(x => x.CallPhone2Pretty)
            .HasColumnName("call_phone2_pretty")
            .HasMaxLength(40);
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").IsRequired();
        builder.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        builder.Property(x => x.ConsumedAt).HasColumnName("consumed_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => new { x.Phone, x.CreatedAt });
    }
}
