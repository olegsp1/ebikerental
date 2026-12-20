namespace EBikeRental.Application.Auth;

public sealed record AuthSession(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string Role,
    string DisplayName,
    string? AdminRole = null);

public sealed record PhoneCallStartResult(
    Guid VerificationId,
    string CallPhone,
    string CallPhonePretty,
    string? CallPhone2,
    string? CallPhone2Pretty,
    DateTimeOffset ExpiresAt);

public enum PhoneVerificationStatus
{
    Pending,
    Expired,
    Authenticated,
    RegistrationRequired
}

public sealed record PhoneVerificationResult(
    PhoneVerificationStatus Status,
    AuthSession? Session,
    string? RegistrationToken);

public sealed record CustomerProfile(
    string LastName,
    string FirstName,
    string? MiddleName,
    DateOnly BirthDate,
    string? Email = null,
    bool PrivacyPolicyAccepted = false,
    bool PersonalDataConsentAccepted = false);
