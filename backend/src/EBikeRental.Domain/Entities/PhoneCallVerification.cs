namespace EBikeRental.Domain.Entities;

/// <summary>
/// Phone ownership check performed by an outgoing call from the customer's number.
/// The provider issues a number to call for every check, so the numbers are stored
/// together with the row and never reused for other customers.
/// </summary>
public sealed class PhoneCallVerification
{
    public Guid Id { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string ProviderCheckId { get; set; } = string.Empty;
    public string CallPhone { get; set; } = string.Empty;
    public string CallPhonePretty { get; set; } = string.Empty;
    public string? CallPhone2 { get; set; }
    public string? CallPhone2Pretty { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
