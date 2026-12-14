using System.Net;

namespace EBikeRental.Domain.Entities;

public sealed class UserAcceptance
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid DocumentId { get; set; }
    public DateTimeOffset AcceptedAt { get; set; }
    public IPAddress? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    public User User { get; set; } = null!;
    public LegalDocument Document { get; set; } = null!;
}
