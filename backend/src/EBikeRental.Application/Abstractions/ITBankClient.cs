namespace EBikeRental.Application.Abstractions;

/// <summary>
/// Boundary for the T-Bank acquiring API (payment link / SBP QR).
/// </summary>
public interface ITBankClient
{
    Task<TBankPaymentSession> InitAsync(
        TBankInitRequest request,
        CancellationToken cancellationToken = default);

    Task<TBankPaymentState?> GetStateAsync(
        string paymentId,
        CancellationToken cancellationToken = default);
}

public sealed record TBankInitRequest(
    Guid OrderId,
    int AmountKop,
    string Description);

public sealed record TBankPaymentSession(
    string PaymentId,
    string PaymentUrl,
    string Status);

public sealed record TBankPaymentState(
    string PaymentId,
    string Status,
    bool Confirmed,
    bool Failed);

public sealed class TBankException(string message, Exception? innerException = null)
    : Exception(message, innerException);
