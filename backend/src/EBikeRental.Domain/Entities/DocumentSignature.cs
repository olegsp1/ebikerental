using System.Net;

namespace EBikeRental.Domain.Entities;

public sealed class DocumentSignature
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public Guid UserId { get; set; }
    public string SignatureType { get; set; } = "pep";
    public Guid? PepAgreementAcceptanceId { get; set; }
    public string? SignerFullName { get; set; }
    public string PhoneAtSigning { get; set; } = string.Empty;
    public DateTimeOffset SignedAt { get; set; }
    public string OriginalHash { get; set; } = string.Empty;
    public string SignedHash { get; set; } = string.Empty;
    public string SignedFileKey { get; set; } = string.Empty;
    public string? ProtocolFileKey { get; set; }
    public string? ProviderProof { get; set; }
    public IPAddress? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public SignableDocument Document { get; set; } = null!;
    public User User { get; set; } = null!;
    public UserAcceptance? PepAgreementAcceptance { get; set; }
}
