using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class Rental
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid BikeId { get; set; }
    public Guid ContractDocumentId { get; set; }
    public string? ParentFullName { get; set; }
    public string? ParentPhone { get; set; }
    public Guid? ParentalConsentDocumentId { get; set; }
    public DateOnly? ParentalConsentValidUntil { get; set; }
    public int DailyPriceKop { get; set; }
    public int DepositKop { get; set; }
    public PaymentMethodType PaymentMethodType { get; set; } = PaymentMethodType.Sbp;
    public bool LinkMethodOnNextPayment { get; set; }
    public DateOnly StartDate { get; set; }
    public int TermDays { get; set; } = 1;
    public DateTimeOffset StartedAt { get; set; }
    public DateOnly? NextPaymentDue { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public RentalStatus Status { get; set; } = RentalStatus.Active;

    public User User { get; set; } = null!;
    public Bike Bike { get; set; } = null!;
    public SignableDocument ContractDocument { get; set; } = null!;
    public SignableDocument? ParentalConsentDocument { get; set; }
    public ICollection<RentalBattery> Batteries { get; } = [];
    public ICollection<RentalAct> Acts { get; } = [];
}
