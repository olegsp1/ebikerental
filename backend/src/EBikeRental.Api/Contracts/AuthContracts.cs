using EBikeRental.Application.Auth;

namespace EBikeRental.Api.Contracts;

public sealed record RequestPhoneCodeRequest(string? Phone);

public sealed record RequestPhoneCodeResponse(DateTimeOffset ExpiresAt, string? TestCode);

public sealed record VerifyPhoneCodeRequest(string? Phone, string? Code);

public sealed record VerifyPhoneCodeResponse(
    string Status,
    AuthSessionResponse? Session,
    string? RegistrationToken)
{
    public static VerifyPhoneCodeResponse FromResult(PhoneVerificationResult result)
        => new(
            result.Status == PhoneVerificationStatus.Authenticated
                ? "authenticated"
                : "registration_required",
            result.Session is null ? null : AuthSessionResponse.FromSession(result.Session),
            result.RegistrationToken);
}

public sealed record RegisterPhoneRequest(
    string? RegistrationToken,
    string? LastName,
    string? FirstName,
    string? MiddleName,
    DateOnly? BirthDate);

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

public sealed record MeResponse(
    string Id,
    string Role,
    string DisplayName,
    string? Phone,
    string? Login,
    string? AdminRole);
