namespace EBikeRental.Application.Auth;

/// <summary>
/// Boundary for the phone-ownership provider (sms.ru callcheck API): the customer
/// calls a number issued by the provider from their own phone.
/// Implementations must never log the customer's phone number.
/// </summary>
public interface IPhoneCallVerifier
{
    Task<PhoneCallChallenge> StartAsync(
        string phone,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PhoneCallState> GetStateAsync(
        string providerCheckId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Numbers to call for one check. The provider may change them, so they are only
/// shown for the check they were issued for.
/// </summary>
public sealed record PhoneCallChallenge(
    string CheckId,
    string CallPhone,
    string CallPhonePretty,
    string? CallPhone2,
    string? CallPhone2Pretty);

public enum PhoneCallState
{
    Pending,
    Confirmed,
    Expired
}
