using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class PaymentMethod
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public PaymentMethodType MethodType { get; set; } = PaymentMethodType.Card;
    public string Token { get; set; } = string.Empty;
    public string? CardMask { get; set; }
    public string? CardBrand { get; set; }
    public bool IsDefault { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
