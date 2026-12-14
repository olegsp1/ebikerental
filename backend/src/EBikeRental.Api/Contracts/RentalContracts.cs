using EBikeRental.Application.Rentals;

namespace EBikeRental.Api.Contracts;

public sealed record CreateRentalDealRequest(
    Guid UserId,
    Guid BikeId,
    DateOnly? StartDate,
    int? Weeks);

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
    int WeeklyPriceKop,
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
    bool DocumentSigned)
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
        view.WeeklyPriceKop,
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
        view.DocumentSigned);
}
