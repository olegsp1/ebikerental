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
    int Weeks);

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
    bool DocumentSigned);

public sealed record RentalRefreshResult(int Checked, int Succeeded, int Failed);
