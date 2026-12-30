using EBikeRental.Application.Rentals;

namespace EBikeRental.Api.Contracts;

public sealed record CreateRentalDealRequest(
    Guid UserId,
    Guid BikeId,
    DateOnly? StartDate,
    int? Days,
    IReadOnlyList<Guid>? BatteryIds = null,
    string? PaymentMethod = null);

public sealed record FinishRentalDealRequest(
    DateOnly ActualReturnDate,
    TimeOnly ActualReturnTime,
    string ReturnCondition,
    string? DamageDescription);

public sealed record UpdateRentalNextPaymentRequest(
    bool LinkMethodOnNextPayment,
    string? PaymentMethod = null);

public sealed record RentalBatteryResponse(
    Guid BatteryId,
    string Brand,
    string Model,
    string CompatibleModels,
    int DailyPriceKop,
    int ValueKop,
    int LossPenaltyKop);

public sealed record RentalDealResponse(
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
    Guid? ReturnDocumentId,
    string? ReturnDocumentStatus,
    bool ReturnDocumentSigned,
    DateOnly? ActualReturnDate,
    TimeOnly? ActualReturnTime,
    string? ReturnCondition,
    string? DamageDescription,
    IReadOnlyList<RentalBatteryResponse> Batteries,
    int BatteriesDailyPriceKop)
{
    public static RentalDealResponse FromModel(RentalDealView view) => new(
        view.Id,
        view.UserId,
        view.UserFullName,
        view.UserPhone,
        view.BikeId,
        view.BikeName,
        view.BikeInventoryNo,
        view.PeriodStart,
        view.PeriodEnd,
        view.RentalPeriodStart,
        view.RentalPeriodEnd,
        view.Days,
        view.DailyPriceKop,
        view.AmountKop,
        view.DepositKop,
        view.CreatedAt,
        view.Status,
        view.PaymentId,
        view.PaymentStatus,
        view.PaymentMethod,
        view.PaymentUrl,
        view.QrCodeDataUrl,
        view.CardMask,
        view.CardLinked,
        view.LinkMethodOnNextPayment,
        view.NextPaymentDue,
        view.DocumentId,
        view.DocumentStatus,
        view.DocumentSigned,
        view.HandoverDocumentId,
        view.HandoverDocumentStatus,
        view.HandoverDocumentSigned,
        view.ReturnDocumentId,
        view.ReturnDocumentStatus,
        view.ReturnDocumentSigned,
        view.ActualReturnDate,
        view.ActualReturnTime,
        view.ReturnCondition,
        view.DamageDescription,
        view.Batteries
            .Select(battery => new RentalBatteryResponse(
                battery.BatteryId,
                battery.Brand,
                battery.Model,
                battery.CompatibleModels,
                battery.DailyPriceKop,
                battery.ValueKop,
                battery.LossPenaltyKop))
            .ToList(),
        view.BatteriesDailyPriceKop);
}
