using EBikeRental.Application.Payments;

namespace EBikeRental.Api.Contracts;

public sealed record PaymentBatteryResponse(
    Guid BatteryId,
    string Brand,
    string Model,
    string Number,
    string Type,
    string CompatibleModels);

public sealed record PaymentResponse(
    Guid Id,
    Guid RentalId,
    Guid UserId,
    string UserFullName,
    string UserPhone,
    string? UserEmail,
    Guid BikeId,
    string BikeName,
    string BikeInventoryNo,
    string? BikeSerialNo,
    IReadOnlyList<PaymentBatteryResponse> Batteries,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    string PaymentType,
    int AmountKop,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt,
    string? ProviderTxId,
    bool HasReceipt,
    string? ReceiptContentType)
{
    public static PaymentResponse FromModel(PaymentView view) => new(
        view.Id,
        view.RentalId,
        view.UserId,
        view.UserFullName,
        view.UserPhone,
        view.UserEmail,
        view.BikeId,
        view.BikeName,
        view.BikeInventoryNo,
        view.BikeSerialNo,
        view.Batteries
            .Select(battery => new PaymentBatteryResponse(
                battery.BatteryId,
                battery.Brand,
                battery.Model,
                battery.Number,
                battery.Type,
                battery.CompatibleModels))
            .ToList(),
        view.PeriodStart,
        view.PeriodEnd,
        view.PaymentType,
        view.AmountKop,
        view.Status,
        view.CreatedAt,
        view.PaidAt,
        view.ProviderTxId,
        view.HasReceipt,
        view.ReceiptContentType);
}
