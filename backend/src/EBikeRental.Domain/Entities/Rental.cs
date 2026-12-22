using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class Rental
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid BikeId { get; set; }
    public Guid ContractDocumentId { get; set; }
    public int DailyPriceKop { get; set; }
    public int DepositKop { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateOnly? NextPaymentDue { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public RentalStatus Status { get; set; } = RentalStatus.Active;

    public User User { get; set; } = null!;
    public Bike Bike { get; set; } = null!;
    public SignableDocument ContractDocument { get; set; } = null!;
    public ICollection<RentalBattery> Batteries { get; } = [];
}
