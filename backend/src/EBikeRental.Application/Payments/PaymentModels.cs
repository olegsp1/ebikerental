namespace EBikeRental.Application.Payments;

public sealed class PaymentException(string code, string message, int statusCode = 400)
    : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed record PaymentBatteryView(
    Guid BatteryId,
    string Brand,
    string Model,
    string Number,
    string Type,
    string CompatibleModels);

public sealed record PaymentView(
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
    IReadOnlyList<PaymentBatteryView> Batteries,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    string PaymentType,
    int AmountKop,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt,
    string? ProviderTxId,
    bool HasReceipt,
    string? ReceiptContentType);

public sealed record UploadPaymentReceiptCommand(
    Guid PaymentId,
    string FileName,
    string ContentType,
    Stream Content);

public sealed record PaymentReceiptFile(
    Stream Content,
    string ContentType,
    string FileName);
