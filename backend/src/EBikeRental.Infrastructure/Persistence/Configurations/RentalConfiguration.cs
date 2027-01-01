using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class RentalConfiguration : IEntityTypeConfiguration<Rental>
{
    public void Configure(EntityTypeBuilder<Rental> builder)
    {
        builder.ToTable("rentals");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.BikeId).HasColumnName("bike_id");
        builder.Property(x => x.ContractDocumentId).HasColumnName("contract_document_id");
        builder.Property(x => x.ParentFullName).HasColumnName("parent_full_name").HasMaxLength(255);
        builder.Property(x => x.ParentPhone).HasColumnName("parent_phone").HasMaxLength(20);
        builder.Property(x => x.ParentalConsentDocumentId).HasColumnName("parental_consent_document_id");
        builder.Property(x => x.ParentalConsentValidUntil).HasColumnName("parental_consent_valid_until");
        builder.Property(x => x.DailyPriceKop).HasColumnName("daily_price_kop").IsRequired();
        builder.Property(x => x.DepositKop).HasColumnName("deposit_kop").IsRequired();
        builder.Property(x => x.PaymentMethodType)
            .HasColumnName("payment_method_type")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<PaymentMethodType>>()
            .IsRequired();
        builder.Property(x => x.LinkMethodOnNextPayment)
            .HasColumnName("link_method_on_next_payment")
            .IsRequired();
        builder.Property(x => x.StartDate).HasColumnName("start_date").IsRequired();
        builder.Property(x => x.TermDays).HasColumnName("term_days").IsRequired();
        builder.Property(x => x.StartedAt).HasColumnName("started_at").IsRequired();
        builder.Property(x => x.NextPaymentDue).HasColumnName("next_payment_due");
        builder.Property(x => x.EndedAt).HasColumnName("ended_at");
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<RentalStatus>>()
            .IsRequired();

        builder.HasIndex(x => new { x.UserId, x.StartedAt })
            .HasDatabaseName("idx_rentals_user")
            .IsDescending(false, true);
        builder.HasIndex(x => x.NextPaymentDue)
            .HasDatabaseName("idx_rentals_due")
            .HasFilter("status = 'active'");
        builder.HasIndex(x => x.BikeId)
            .IsUnique()
            .HasDatabaseName("uq_active_rental_bike")
            .HasFilter("status = 'active'");

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.Bike)
            .WithMany()
            .HasForeignKey(x => x.BikeId);
        builder.HasOne(x => x.ContractDocument)
            .WithMany()
            .HasForeignKey(x => x.ContractDocumentId);
        builder.HasOne(x => x.ParentalConsentDocument)
            .WithMany()
            .HasForeignKey(x => x.ParentalConsentDocumentId)
            .IsRequired(false);
        builder.HasMany(x => x.Acts)
            .WithOne(x => x.Rental)
            .HasForeignKey(x => x.RentalId);
    }
}
