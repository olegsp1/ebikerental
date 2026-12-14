namespace EBikeRental.Domain.Entities;

public sealed class UserSensitive
{
    public Guid UserId { get; set; }
    public byte[]? PassportEnc { get; set; }
    public string? DocumentScanKey { get; set; }
    public DateOnly RetentionUntil { get; set; }

    public User User { get; set; } = null!;
}
