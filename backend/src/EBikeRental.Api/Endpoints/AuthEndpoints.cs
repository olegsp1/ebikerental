using System.Globalization;
using System.Security.Claims;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Auth;

namespace EBikeRental.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/phone/call", async (
            StartPhoneCallRequest request,
            PhoneAuthService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.StartCallVerificationAsync(
                    request.Phone,
                    httpContext.Connection.RemoteIpAddress?.ToString(),
                    cancellationToken);

                return Results.Ok(StartPhoneCallResponse.FromResult(result));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("StartPhoneCallVerification")
        .Produces<StartPhoneCallResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces<AuthErrorResponse>(StatusCodes.Status503ServiceUnavailable);

        group.MapGet("/phone/call/{verificationId:guid}", async (
            Guid verificationId,
            PhoneAuthService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.GetCallVerificationAsync(
                    verificationId,
                    cancellationToken);

                return Results.Ok(PhoneCallStatusResponse.FromResult(result));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("GetPhoneCallVerification")
        .Produces<PhoneCallStatusResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status404NotFound)
        .Produces<AuthErrorResponse>(StatusCodes.Status503ServiceUnavailable);

        group.MapPost("/phone/register", async (
            RegisterPhoneRequest request,
            PhoneAuthService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryParseBirthDate(request.BirthDate, out var birthDate))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["birthDate"] = ["Укажите корректную дату рождения."]
                });
            }

            try
            {
                var session = await service.RegisterAsync(
                    request.RegistrationToken,
                    new CustomerProfile(
                        request.LastName ?? string.Empty,
                        request.FirstName ?? string.Empty,
                        request.MiddleName,
                        birthDate,
                        request.Email,
                        request.PrivacyPolicyAccepted,
                        request.PersonalDataConsentAccepted),
                    cancellationToken);

                return Results.Ok(AuthSessionResponse.FromSession(session));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("RegisterPhoneCustomer")
        .Produces<AuthSessionResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status400BadRequest);

        group.MapPost("/admin/login", async (
            AdminLoginRequest request,
            AdminAuthService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var session = await service.LoginAsync(
                    request.Login,
                    request.Password,
                    cancellationToken);

                return Results.Ok(AuthSessionResponse.FromSession(session));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("LoginAdmin")
        .Produces<AuthSessionResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status401Unauthorized);

        group.MapGet("/me", async (
            ClaimsPrincipal principal,
            IAuthRepository repository,
            CancellationToken cancellationToken) =>
        {
            var email = await FindCurrentUserEmailAsync(
                principal,
                repository,
                cancellationToken);

            return Results.Ok(CreateMeResponse(principal, email));
        })
        .WithName("GetCurrentUser")
        .RequireAuthorization()
        .Produces<MeResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/me/email", async (
            UpdateEmailRequest request,
            ClaimsPrincipal principal,
            PhoneAuthService service,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            try
            {
                var email = await service.UpdateEmailAsync(
                    userId,
                    request.Email,
                    cancellationToken);

                return Results.Ok(CreateMeResponse(principal, email));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("UpdateCurrentUserEmail")
        .RequireAuthorization("customer")
        .Produces<MeResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces<AuthErrorResponse>(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<string?> FindCurrentUserEmailAsync(
        ClaimsPrincipal principal,
        IAuthRepository repository,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(
                principal.FindFirstValue("role"),
                "customer",
                StringComparison.Ordinal)
            || !Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
        {
            return null;
        }

        var user = await repository.FindUserByIdAsync(userId, cancellationToken);
        return user?.Email;
    }

    private static MeResponse CreateMeResponse(ClaimsPrincipal principal, string? email)
        => new(
            principal.FindFirstValue("sub") ?? string.Empty,
            principal.FindFirstValue("role") ?? string.Empty,
            principal.FindFirstValue("display_name") ?? string.Empty,
            principal.FindFirstValue("phone"),
            email,
            principal.FindFirstValue("login"),
            principal.FindFirstValue("admin_role"));

    private static IResult Error(AuthException exception)
        => Results.Json(
            new AuthErrorResponse(exception.Code, exception.Message),
            statusCode: exception.StatusCode);

    /// <summary>
    /// The UI always sends <c>yyyy-MM-dd</c>. Parsing the string here keeps an empty
    /// value a validation error instead of a JSON binding failure (HTTP 500).
    /// </summary>
    private static bool TryParseBirthDate(string? value, out DateOnly birthDate)
    {
        birthDate = default;
        return !string.IsNullOrWhiteSpace(value)
            && DateOnly.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out birthDate);
    }
}
