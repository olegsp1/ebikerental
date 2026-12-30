using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid RentalId { get; set; }
    public Guid? MethodId { get; set; }
    public PaymentMethodType MethodType { get; set; } = PaymentMethodType.Card;
    public PaymentKind Kind { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public int AmountKop { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? ProviderTxId { get; set; }
    public string? SbpRequestKey { get; set; }
    public string? PaymentUrl { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public string? ReceiptUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
    public Rental Rental { get; set; } = null!;
    public PaymentMethod? Method { get; set; }
}
