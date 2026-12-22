using EBikeRental.Application.Rentals;

namespace EBikeRental.Api.Contracts;

public sealed record CreateRentalDealRequest(
    Guid UserId,
    Guid BikeId,
    DateOnly? StartDate,
    int? Days,
    IReadOnlyList<Guid>? BatteryIds = null);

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
    int Days,
    int DailyPriceKop,
    int AmountKop,
    int DepositKop,
    DateTimeOffset CreatedAt,
    string Status,
    Guid PaymentId,
    string PaymentStatus,
    string? PaymentUrl,
    string? QrCodeDataUrl,
    Guid DocumentId,
    string DocumentStatus,
    bool DocumentSigned,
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
        view.Days,
        view.DailyPriceKop,
        view.AmountKop,
        view.DepositKop,
        view.CreatedAt,
        view.Status,
        view.PaymentId,
        view.PaymentStatus,
        view.PaymentUrl,
        view.QrCodeDataUrl,
        view.DocumentId,
        view.DocumentStatus,
        view.DocumentSigned,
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
