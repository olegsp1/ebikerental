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

    /// <summary>
    /// Returns cards saved for the customer key. Used as a fallback when polling
    /// <c>GetState</c> confirms a payment without returning the saved-card token.
    /// </summary>
    Task<IReadOnlyList<TBankCard>> GetCardsAsync(
        string customerKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the token of an incoming T-Bank HTTP notification.
    /// </summary>
    bool VerifyNotificationToken(IReadOnlyDictionary<string, object?> parameters);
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

public sealed record TBankCard(
    string CardId,
    string? RebillId,
    string? Pan,
    string? Status,
    string? CardType = null);

public sealed record TBankPaymentNotification(
    string? PaymentId,
    string? OrderId,
    string? Status,
    bool Success,
    string? RebillId = null,
    string? Pan = null,
    string? CardId = null,
    string? CardType = null);

public sealed class TBankException(string message, Exception? innerException = null)
    : Exception(message, innerException);
