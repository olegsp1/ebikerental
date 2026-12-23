using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class BikeConfiguration : IEntityTypeConfiguration<Bike>
{
    public void Configure(EntityTypeBuilder<Bike> builder)
    {
        builder.ToTable("bikes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ModelId).HasColumnName("model_id").IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();

        builder.HasOne(x => x.Model)
            .WithMany(x => x.Bikes)
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ModelId);
        builder.Property(x => x.InventoryNo).HasColumnName("inventory_no").HasMaxLength(50).IsRequired();
        builder.Property(x => x.SerialNo).HasColumnName("serial_no").HasMaxLength(100);

        builder.Property(x => x.WheelSizeIn).HasColumnName("wheel_size_in").HasPrecision(4, 1);
        builder.Property(x => x.Brakes).HasColumnName("brakes").HasMaxLength(100);
        builder.Property(x => x.Drive).HasColumnName("drive").HasMaxLength(100);
        builder.Property(x => x.MaxSpeedKmh).HasColumnName("max_speed_kmh");
        builder.Property(x => x.Battery).HasColumnName("battery").HasMaxLength(100);
        builder.Property(x => x.BatteryCells).HasColumnName("battery_cells").HasMaxLength(100);
        builder.Property(x => x.FullChargeHours).HasColumnName("full_charge_hours").HasPrecision(4, 1);
        builder.Property(x => x.RangeTwoBatteriesKm).HasColumnName("range_two_batteries_km");
        builder.Property(x => x.WeightWithoutBatteryKg).HasColumnName("weight_without_battery_kg").HasPrecision(5, 1);
        builder.Property(x => x.WeightWithBatteryKg).HasColumnName("weight_with_battery_kg").HasPrecision(5, 1);
        builder.Property(x => x.MaxLoadKg).HasColumnName("max_load_kg");
        builder.Property(x => x.IngressProtection).HasColumnName("ingress_protection").HasMaxLength(20);
        builder.Property(x => x.StandType).HasColumnName("stand_type").HasMaxLength(50);
        builder.Property(x => x.Charger).HasColumnName("charger").HasMaxLength(200);
        builder.Property(x => x.ChargerValueKop).HasColumnName("charger_value_kop").IsRequired();
        builder.Property(x => x.ValueKop).HasColumnName("value_kop").IsRequired();
        builder.Property(x => x.LossPenaltyKop).HasColumnName("loss_penalty_kop").IsRequired();

        builder.Property(x => x.Description).HasColumnName("description");
        builder.Property(x => x.CountryOfOrigin).HasColumnName("country_of_origin").HasMaxLength(100);
        builder.Property(x => x.WarrantyInfo).HasColumnName("warranty_info").HasMaxLength(200);
        builder.Property(x => x.ServiceLife).HasColumnName("service_life").HasMaxLength(100);
        builder.Property(x => x.SafetyRules).HasColumnName("safety_rules");

        builder.Property(x => x.DailyPriceKop).HasColumnName("daily_price_kop").IsRequired();
        builder.Property(x => x.DailyPriceWithoutDiscountKop)
            .HasColumnName("daily_price_without_discount_kop");
        builder.Property(x => x.DepositKop).HasColumnName("deposit_kop").IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<BikeStatus>>()
            .IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => x.InventoryNo).IsUnique();
    }
}
