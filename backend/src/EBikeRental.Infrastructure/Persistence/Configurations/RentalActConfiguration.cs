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
        builder.Property(x => x.ActualReturnDate).HasColumnName("actual_return_date");
        builder.Property(x => x.ActualReturnTime).HasColumnName("actual_return_time");
        builder.Property(x => x.ReturnCondition).HasColumnName("return_condition");
        builder.Property(x => x.DamageDescription).HasColumnName("damage_description");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => new { x.RentalId, x.ActType })
            .IsUnique()
            .HasDatabaseName("uq_rental_acts_rental_type");

        builder.HasOne(x => x.Rental)
            .WithMany(x => x.Acts)
            .HasForeignKey(x => x.RentalId);
        builder.HasOne(x => x.Document)
            .WithMany()
            .HasForeignKey(x => x.DocumentId);
    }
}
