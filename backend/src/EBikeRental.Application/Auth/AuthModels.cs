namespace EBikeRental.Application.Auth;

public sealed record AuthSession(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string Role,
    string DisplayName,
    string? AdminRole = null);

public sealed record PhoneCodeRequestResult(
    DateTimeOffset ExpiresAt,
    string? TestCode);

public enum PhoneVerificationStatus
{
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
    DateOnly BirthDate);
