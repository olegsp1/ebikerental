using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.RentalId).HasColumnName("rental_id");
        builder.Property(x => x.MethodId).HasColumnName("method_id");
        builder.Property(x => x.MethodType)
            .HasColumnName("method_type")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<PaymentMethodType>>()
            .IsRequired();
        builder.Property(x => x.Kind)
            .HasColumnName("kind")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<PaymentKind>>()
            .IsRequired();
        builder.Property(x => x.PeriodStart).HasColumnName("period_start");
        builder.Property(x => x.PeriodEnd).HasColumnName("period_end");
        builder.Property(x => x.AmountKop).HasColumnName("amount_kop").IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<PaymentStatus>>()
            .IsRequired();
        builder.Property(x => x.ProviderTxId).HasColumnName("provider_tx_id").HasMaxLength(100);
        builder.Property(x => x.SbpRequestKey).HasColumnName("sbp_request_key").HasMaxLength(255);
        builder.Property(x => x.PaymentUrl).HasColumnName("payment_url");
        builder.Property(x => x.PaidAt).HasColumnName("paid_at");
        builder.Property(x => x.ReceiptUrl).HasColumnName("receipt_url");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => new { x.RentalId, x.PeriodStart })
            .HasDatabaseName("idx_payments_rental");
        builder.HasIndex(x => new { x.RentalId, x.Kind, x.PeriodStart })
            .HasDatabaseName("uq_payments_active_period")
            .HasFilter("status IN ('pending', 'succeeded') AND period_start IS NOT NULL")
            .IsUnique();
        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .HasDatabaseName("idx_payments_user")
            .IsDescending(false, true);
        builder.HasIndex(x => x.CreatedAt)
            .HasDatabaseName("idx_payments_pending")
            .HasFilter("status = 'pending'");
        builder.HasIndex(x => x.SbpRequestKey)
            .HasDatabaseName("idx_payments_sbp_request_key")
            .HasFilter("sbp_request_key IS NOT NULL");

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.Rental)
            .WithMany()
            .HasForeignKey(x => x.RentalId);
        builder.HasOne(x => x.Method)
            .WithMany()
            .HasForeignKey(x => x.MethodId);
    }
}
