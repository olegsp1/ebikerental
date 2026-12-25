using EBikeRental.Application.Auth;

namespace EBikeRental.Api.Contracts;

public sealed record StartPhoneCallRequest(string? Phone);

public sealed record StartPhoneCallResponse(
    Guid VerificationId,
    string CallPhone,
    string CallPhonePretty,
    string? CallPhone2,
    string? CallPhone2Pretty,
    DateTimeOffset ExpiresAt)
{
    public static StartPhoneCallResponse FromResult(PhoneCallStartResult result)
        => new(
            result.VerificationId,
            result.CallPhone,
            result.CallPhonePretty,
            result.CallPhone2,
            result.CallPhone2Pretty,
            result.ExpiresAt);
}

public sealed record PhoneCallStatusResponse(
    string Status,
    AuthSessionResponse? Session,
    string? RegistrationToken)
{
    public static PhoneCallStatusResponse FromResult(PhoneVerificationResult result)
        => new(
            result.Status switch
            {
                PhoneVerificationStatus.Authenticated => "authenticated",
                PhoneVerificationStatus.RegistrationRequired => "registration_required",
                PhoneVerificationStatus.Expired => "expired",
                _ => "pending"
            },
            result.Session is null ? null : AuthSessionResponse.FromSession(result.Session),
            result.RegistrationToken);
}

public sealed record RegisterPhoneRequest(
    string? RegistrationToken,
    string? LastName,
    string? FirstName,
    string? MiddleName,
    string? BirthDate,
    string? Email,
    bool PrivacyPolicyAccepted,
    bool PersonalDataConsentAccepted);

public sealed record AdminCreateRequest(string? Login, string? Password);

public sealed record AdminLoginRequest(string? Login, string? Password);

public sealed record AuthSessionResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string Role,
    string DisplayName,
    string? AdminRole)
{
    public static AuthSessionResponse FromSession(AuthSession session)
        => new(
            session.AccessToken,
            session.ExpiresAt,
            session.Role,
            session.DisplayName,
            session.AdminRole);
}

public sealed record AuthErrorResponse(string Error, string Message);

public sealed record UpdateEmailRequest(string? Email);

public sealed record MeResponse(
    string Id,
    string Role,
    string DisplayName,
    string? Phone,
    string? Email,
    string? Login,
    string? AdminRole);
