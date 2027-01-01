using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class DocumentSignatureConfiguration : IEntityTypeConfiguration<DocumentSignature>
{
    public void Configure(EntityTypeBuilder<DocumentSignature> builder)
    {
        builder.ToTable("document_signatures");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DocumentId).HasColumnName("document_id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.SignatureType).HasColumnName("signature_type").HasMaxLength(10).IsRequired();
        builder.Property(x => x.PepAgreementAcceptanceId).HasColumnName("pep_agreement_acceptance_id");
        builder.Property(x => x.SignerFullName).HasColumnName("signer_full_name").HasMaxLength(255);
        builder.Property(x => x.PhoneAtSigning).HasColumnName("phone_at_signing").HasMaxLength(20).IsRequired();
        builder.Property(x => x.SignedAt).HasColumnName("signed_at").IsRequired();
        builder.Property(x => x.OriginalHash).HasColumnName("original_hash").HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.SignedHash).HasColumnName("signed_hash").HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.SignedFileKey).HasColumnName("signed_file_key").HasMaxLength(255).IsRequired();
        builder.Property(x => x.ProtocolFileKey).HasColumnName("protocol_file_key").HasMaxLength(255);
        builder.Property(x => x.ProviderProof).HasColumnName("provider_proof").HasColumnType("jsonb");
        builder.Property(x => x.IpAddress).HasColumnName("ip_address").HasColumnType("inet");
        builder.Property(x => x.UserAgent).HasColumnName("user_agent");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => x.DocumentId).IsUnique();
        builder.HasOne(x => x.Document)
            .WithOne()
            .HasForeignKey<DocumentSignature>(x => x.DocumentId);
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.PepAgreementAcceptance)
            .WithMany()
            .HasForeignKey(x => x.PepAgreementAcceptanceId)
            .IsRequired(false);
    }
}
