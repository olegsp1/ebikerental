namespace EBikeRental.Domain.Entities;

/// <summary>
/// One-time login code for a customer phone number. Only a hash is stored; the SMS
/// provider boundary generates and delivers the plain code.
/// </summary>
public sealed class PhoneLoginCode
{
    public Guid Id { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public short Attempts { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
