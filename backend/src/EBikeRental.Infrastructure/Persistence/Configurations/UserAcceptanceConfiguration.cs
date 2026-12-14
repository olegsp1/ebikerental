using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EBikeRental.Infrastructure.Persistence.Configurations;

public sealed class UserAcceptanceConfiguration : IEntityTypeConfiguration<UserAcceptance>
{
    public void Configure(EntityTypeBuilder<UserAcceptance> builder)
    {
        builder.ToTable("user_acceptances");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.DocumentId).HasColumnName("document_id");
        builder.Property(x => x.AcceptedAt).HasColumnName("accepted_at").IsRequired();
        builder.Property(x => x.IpAddress).HasColumnName("ip_address").HasColumnType("inet");
        builder.Property(x => x.UserAgent).HasColumnName("user_agent");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at");

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne(x => x.Document)
            .WithMany()
            .HasForeignKey(x => x.DocumentId);
    }
}
