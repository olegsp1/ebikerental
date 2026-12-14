using System.Net;

namespace EBikeRental.Domain.Entities;

public sealed class SigningEvent
{
    public long Id { get; set; }
    public Guid DocumentId { get; set; }
    public string Event { get; set; } = string.Empty;
    public IPAddress? IpAddress { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset At { get; set; }

    public SignableDocument Document { get; set; } = null!;
}
