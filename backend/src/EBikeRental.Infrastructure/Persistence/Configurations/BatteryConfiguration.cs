using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class BatteryConfiguration : IEntityTypeConfiguration<Battery>
{
    public void Configure(EntityTypeBuilder<Battery> builder)
    {
        builder.ToTable("batteries");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Brand).HasColumnName("brand").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Number).HasColumnName("number").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(100).IsRequired();
        builder.Property(x => x.CompatibleModels)
            .HasColumnName("compatible_models")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(x => x.DailyPriceKop).HasColumnName("daily_price_kop").IsRequired();
        builder.Property(x => x.ValueKop).HasColumnName("value_kop").IsRequired();
        builder.Property(x => x.LossPenaltyKop).HasColumnName("loss_penalty_kop").IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => x.Brand);
    }
}

public sealed class RentalBatteryConfiguration : IEntityTypeConfiguration<RentalBattery>
{
    public void Configure(EntityTypeBuilder<RentalBattery> builder)
    {
        builder.ToTable("rental_batteries");
        builder.HasKey(x => new { x.RentalId, x.BatteryId });

        builder.Property(x => x.RentalId).HasColumnName("rental_id");
        builder.Property(x => x.BatteryId).HasColumnName("battery_id");
        builder.Property(x => x.Brand).HasColumnName("brand").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Number).HasColumnName("number").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(100).IsRequired();
        builder.Property(x => x.CompatibleModels)
            .HasColumnName("compatible_models")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(x => x.DailyPriceKop).HasColumnName("daily_price_kop").IsRequired();
        builder.Property(x => x.ValueKop).HasColumnName("value_kop").IsRequired();
        builder.Property(x => x.LossPenaltyKop).HasColumnName("loss_penalty_kop").IsRequired();

        builder.HasOne(x => x.Rental)
            .WithMany(rental => rental.Batteries)
            .HasForeignKey(x => x.RentalId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Battery)
            .WithMany()
            .HasForeignKey(x => x.BatteryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
