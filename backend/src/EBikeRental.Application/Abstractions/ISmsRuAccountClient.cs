namespace EBikeRental.Application.Abstractions;

/// <summary>
/// Boundary for the sms.ru account API (balance). The API key is never returned
/// to callers or logged.
/// </summary>
public interface ISmsRuAccountClient
{
    Task<SmsRuAccountInfo> GetAccountInfoAsync(
        CancellationToken cancellationToken = default);
}

public sealed record SmsRuAccountInfo(decimal BalanceRubles);

public sealed class SmsRuException(string message, Exception? innerException = null)
    : Exception(message, innerException);
