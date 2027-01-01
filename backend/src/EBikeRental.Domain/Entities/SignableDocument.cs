using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class SignableDocument
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid TemplateId { get; set; }
    public DocumentKind Kind { get; set; }
    public string FileKey { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string Provider { get; set; } = "podpislon";
    public string? SignerFullName { get; set; }
    public string? SignerPhone { get; set; }
    public string? ExternalDocId { get; set; }
    public DocumentStatus Status { get; set; } = DocumentStatus.Draft;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? SignedAt { get; set; }

    public User User { get; set; } = null!;
    public LegalDocument Template { get; set; } = null!;
}
