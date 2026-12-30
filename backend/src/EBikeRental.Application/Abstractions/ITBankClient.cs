namespace EBikeRental.Application.Abstractions;

/// <summary>
/// Boundary for the T-Bank acquiring API (payment link, card binding, SBP QR
/// payments/account binding and recurring charges).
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
    /// Returns a dynamic SBP QR payload (or link) for a payment created by
    /// <c>Init</c> with <see cref="TBankPaymentMethod.Sbp"/>.
    /// </summary>
    Task<TBankQrSession> GetQrAsync(
        string paymentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks the status of an SBP account binding created after a successful
    /// SBP payment. Returns <c>null</c> when the provider has no status yet.
    /// </summary>
    Task<TBankAccountLinkState?> GetAddAccountQrStateAsync(
        string requestKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Charges a saved SBP account (autopayment) without customer interaction.
    /// </summary>
    Task<TBankPaymentState> ChargeQrAsync(
        TBankChargeQrRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns cards saved for the customer key. Used as a fallback when polling
    /// <c>GetState</c> confirms a card payment without returning the saved-card token.
    /// </summary>
    Task<IReadOnlyList<TBankCard>> GetCardsAsync(
        string customerKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the token of an incoming T-Bank HTTP notification.
    /// </summary>
    bool VerifyNotificationToken(IReadOnlyDictionary<string, object?> parameters);
}

public enum TBankPaymentMethod
{
    Card,
    Sbp
}

public sealed record TBankInitRequest(
    Guid OrderId,
    int AmountKop,
    string Description,
    bool Recurrent = false,
    string? CustomerKey = null,
    string? OperationInitiatorType = null,
    TBankPaymentMethod Method = TBankPaymentMethod.Card);

public sealed record TBankChargeRequest(
    string PaymentId,
    string RebillId);

public sealed record TBankChargeQrRequest(
    string PaymentId,
    string AccountToken);

public sealed record TBankPaymentSession(
    string PaymentId,
    string PaymentUrl,
    string Status);

public sealed record TBankQrSession(
    string Payload,
    string? RequestKey = null);

public sealed record TBankAccountLinkState(
    string Status,
    string? AccountToken,
    string? BankMemberId = null,
    string? BankMemberName = null)
{
    public bool Active =>
        string.Equals(Status?.Trim(), "ACTIVE", StringComparison.OrdinalIgnoreCase);
}

public sealed record TBankPaymentState(
    string PaymentId,
    string Status,
    bool Confirmed,
    bool Failed,
    string? RebillId = null,
    string? CardMask = null,
    string? CardBrand = null,
    string? CardId = null,
    string? AccountToken = null,
    string? RequestKey = null);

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
    string? CardType = null,
    string? RequestKey = null,
    string? AccountToken = null,
    string? NotificationType = null,
    string? BankMemberName = null);

public sealed class TBankException(
    string message,
    Exception? innerException = null,
    string? providerErrorCode = null,
    string? providerDetails = null)
    : Exception(message, innerException)
{
    public string? ProviderErrorCode { get; } = providerErrorCode;

    public string? ProviderDetails { get; } = providerDetails;
}
