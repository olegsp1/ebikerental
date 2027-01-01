using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class SignableDocumentConfiguration : IEntityTypeConfiguration<SignableDocument>
{
    public void Configure(EntityTypeBuilder<SignableDocument> builder)
    {
        builder.ToTable("signable_documents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.TemplateId).HasColumnName("template_id");
        builder.Property(x => x.Kind)
            .HasColumnName("kind")
            .HasMaxLength(30)
            .HasConversion<SnakeCaseEnumConverter<DocumentKind>>()
            .IsRequired();
        builder.Property(x => x.FileKey).HasColumnName("file_key").HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentHash).HasColumnName("content_hash").HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.Provider).HasColumnName("provider").HasMaxLength(30).IsRequired();
        builder.Property(x => x.SignerFullName).HasColumnName("signer_full_name").HasMaxLength(255);
        builder.Property(x => x.SignerPhone).HasColumnName("signer_phone").HasMaxLength(20);
        builder.Property(x => x.ExternalDocId).HasColumnName("external_doc_id").HasMaxLength(100);
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .HasConversion<SnakeCaseEnumConverter<DocumentStatus>>()
            .IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.SignedAt).HasColumnName("signed_at");

        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .HasDatabaseName("idx_signdocs_user")
            .IsDescending(false, true);
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.Template)
            .WithMany()
            .HasForeignKey(x => x.TemplateId);
    }
}
