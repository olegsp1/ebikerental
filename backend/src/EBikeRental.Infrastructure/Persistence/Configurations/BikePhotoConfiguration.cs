using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class BikePhotoConfiguration : IEntityTypeConfiguration<BikePhoto>
{
    public void Configure(EntityTypeBuilder<BikePhoto> builder)
    {
        builder.ToTable("bike_photos");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.BikeId).HasColumnName("bike_id");
        builder.Property(x => x.FileKey).HasColumnName("file_key").HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => new { x.BikeId, x.SortOrder })
            .HasDatabaseName("ix_bike_photos_bike_sort");

        builder.HasOne(x => x.Bike)
            .WithMany(x => x.Photos)
            .HasForeignKey(x => x.BikeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
