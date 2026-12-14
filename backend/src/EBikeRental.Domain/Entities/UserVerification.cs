namespace EBikeRental.Domain.Entities;

public sealed class UserVerification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? ExternalId { get; set; }
    public DateTimeOffset VerifiedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }

    public User User { get; set; } = null!;
}
