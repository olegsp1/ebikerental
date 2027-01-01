using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Rentals;

public sealed class RentalDealException(string code, string message, int statusCode = 400)
    : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed record CreateRentalDealCommand(
    Guid UserId,
    Guid BikeId,
    DateOnly? StartDate,
    int Days,
    IReadOnlyList<Guid>? BatteryIds = null,
    PaymentMethodType PaymentMethodType = PaymentMethodType.Sbp,
    string? ParentFullName = null,
    string? ParentPhone = null);

public sealed record FinishRentalDealCommand(
    Guid RentalId,
    DateOnly ActualReturnDate,
    TimeOnly ActualReturnTime,
    string ReturnCondition,
    string DamageDescription);

public sealed record RentalBatteryView(
    Guid BatteryId,
    string Brand,
    string Model,
    string Number,
    string Type,
    string CompatibleModels,
    int DailyPriceKop,
    int ValueKop,
    int LossPenaltyKop);

public sealed record RentalPenaltyView(
    int AccruedDays,
    int PaidDays,
    int OutstandingDays,
    int AccruedAmountKop,
    int PaidAmountKop,
    int OutstandingAmountKop,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? PaymentId,
    string PaymentStatus,
    string PaymentMethod,
    string? PaymentUrl,
    string? QrCodeDataUrl,
    DateTimeOffset? PaidAt,
    bool IsFixed);

public sealed record RentalDealView(
    Guid Id,
    Guid UserId,
    string UserFullName,
    string UserPhone,
    Guid BikeId,
    string BikeName,
    string BikeInventoryNo,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly RentalPeriodStart,
    DateOnly RentalPeriodEnd,
    int Days,
    int DailyPriceKop,
    int AmountKop,
    int DepositKop,
    DateTimeOffset CreatedAt,
    string Status,
    Guid PaymentId,
    string PaymentStatus,
    string PaymentMethod,
    string? PaymentUrl,
    string? QrCodeDataUrl,
    string? CardMask,
    bool CardLinked,
    bool LinkMethodOnNextPayment,
    DateOnly? NextPaymentDue,
    Guid DocumentId,
    string DocumentStatus,
    bool DocumentSigned,
    Guid? HandoverDocumentId,
    string? HandoverDocumentStatus,
    bool HandoverDocumentSigned,
    Guid? ParentalConsentDocumentId,
    string? ParentalConsentStatus,
    bool ParentalConsentSigned,
    bool ParentalConsentRequired,
    DateOnly? ParentalConsentValidUntil,
    string? ParentFullName,
    Guid? ReturnDocumentId,
    string? ReturnDocumentStatus,
    bool ReturnDocumentSigned,
    DateOnly? ActualReturnDate,
    TimeOnly? ActualReturnTime,
    string? ReturnCondition,
    string? DamageDescription,
    IReadOnlyList<RentalBatteryView> Batteries,
    int BatteriesDailyPriceKop,
    RentalPenaltyView? Penalty);

public sealed record RentalRefreshResult(int Checked, int Succeeded, int Failed);
