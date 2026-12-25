namespace EBikeRental.Application.Abstractions;

/// <summary>
/// Boundary for the T-Bank acquiring API (payment link, card binding and recurring charges).
/// </summary>
public interface ITBankClient
{
    Task<TBankPaymentSession> InitAsync(
        TBankInitRequest request,
        CancellationToken cancellationToken = default);

    Task<TBankPaymentState?> GetStateAsync(
        string paymentId,
        CancellationToken cancellationToken = default);

    Task<TBankPaymentState> ChargeAsync(
        TBankChargeRequest request,
        CancellationToken cancellationToken = default);
}

public sealed record TBankInitRequest(
    Guid OrderId,
    int AmountKop,
    string Description,
    bool Recurrent = false,
    string? CustomerKey = null,
    string? OperationInitiatorType = null);

public sealed record TBankChargeRequest(
    string PaymentId,
    string RebillId);

public sealed record TBankPaymentSession(
    string PaymentId,
    string PaymentUrl,
    string Status);

public sealed record TBankPaymentState(
    string PaymentId,
    string Status,
    bool Confirmed,
    bool Failed,
    string? RebillId = null,
    string? CardMask = null,
    string? CardBrand = null,
    string? CardId = null);

public sealed class TBankException(string message, Exception? innerException = null)
    : Exception(message, innerException);
