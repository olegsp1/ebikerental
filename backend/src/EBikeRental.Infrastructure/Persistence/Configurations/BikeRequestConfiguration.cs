using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class BikeRequestConfiguration : IEntityTypeConfiguration<BikeRequest>
{
    public void Configure(EntityTypeBuilder<BikeRequest> builder)
    {
        builder.ToTable("bike_requests");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(x => x.BikeId).HasColumnName("bike_id").IsRequired();
        builder.Property(x => x.Days).HasColumnName("days").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => new { x.UserId, x.BikeId })
            .IsUnique()
            .HasDatabaseName("uq_bike_requests_user_bike");
        builder.HasIndex(x => x.CreatedAt)
            .HasDatabaseName("idx_bike_requests_created")
            .IsDescending();

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.Bike)
            .WithMany()
            .HasForeignKey(x => x.BikeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
