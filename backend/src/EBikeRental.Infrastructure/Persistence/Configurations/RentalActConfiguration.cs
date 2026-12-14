using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class RentalActConfiguration : IEntityTypeConfiguration<RentalAct>
{
    public void Configure(EntityTypeBuilder<RentalAct> builder)
    {
        builder.ToTable("rental_acts");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RentalId).HasColumnName("rental_id");
        builder.Property(x => x.ActType)
            .HasColumnName("act_type")
            .HasMaxLength(10)
            .HasConversion<SnakeCaseEnumConverter<ActType>>()
            .IsRequired();
        builder.Property(x => x.DocumentId).HasColumnName("document_id");
        builder.Property(x => x.Checklist).HasColumnName("checklist").HasColumnType("jsonb");
        builder.Property(x => x.PhotoKeys).HasColumnName("photo_keys").HasColumnType("text[]");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasOne(x => x.Rental)
            .WithMany()
            .HasForeignKey(x => x.RentalId);
        builder.HasOne(x => x.Document)
            .WithMany()
            .HasForeignKey(x => x.DocumentId);
    }
}
