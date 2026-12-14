using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class LegalDocumentConfiguration : IEntityTypeConfiguration<LegalDocument>
{
    public void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        builder.ToTable("legal_documents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DocType)
            .HasColumnName("doc_type")
            .HasMaxLength(30)
            .HasConversion<SnakeCaseEnumConverter<LegalDocumentType>>()
            .IsRequired();
        builder.Property(x => x.Version).HasColumnName("version").HasMaxLength(20).IsRequired();
        builder.Property(x => x.ContentHash).HasColumnName("content_hash").HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.PublishedAt).HasColumnName("published_at").IsRequired();

        builder.HasIndex(x => new { x.DocType, x.Version }).IsUnique();
    }
}
