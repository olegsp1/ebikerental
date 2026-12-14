using System.Security.Claims;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Auth;

namespace EBikeRental.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/phone/request-code", async (
            RequestPhoneCodeRequest request,
            PhoneAuthService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.RequestCodeAsync(request.Phone, cancellationToken);
                return Results.Ok(new RequestPhoneCodeResponse(result.ExpiresAt, result.TestCode));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("RequestPhoneCode")
        .Produces<RequestPhoneCodeResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status400BadRequest);

        group.MapPost("/phone/verify", async (
            VerifyPhoneCodeRequest request,
            PhoneAuthService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.VerifyCodeAsync(
                    request.Phone,
                    request.Code,
                    cancellationToken);

                return Results.Ok(VerifyPhoneCodeResponse.FromResult(result));
            }
            catch (AuthException exception)
            {
                return Error(exception);
            }
        })
        .WithName("VerifyPhoneCode")
        .Produces<VerifyPhoneCodeResponse>()
        .Produces<AuthErrorResponse>(StatusCodes.Status400BadRequest);

        group.MapPost("/phone/register", async (
            RegisterPhoneRequest request,
            PhoneAuthService service,
            CancellationToken cancellationToken) =>
        {
            if (request.BirthDate is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["birthDate"] = ["Укажите дату рождения."]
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
                        request.BirthDate.Value),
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

        group.MapGet("/me", (ClaimsPrincipal principal) =>
        {
            return Results.Ok(new MeResponse(
                principal.FindFirstValue("sub") ?? string.Empty,
                principal.FindFirstValue("role") ?? string.Empty,
                principal.FindFirstValue("display_name") ?? string.Empty,
                principal.FindFirstValue("phone"),
                principal.FindFirstValue("login"),
                principal.FindFirstValue("admin_role")));
        })
        .WithName("GetCurrentUser")
        .RequireAuthorization()
        .Produces<MeResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static IResult Error(AuthException exception)
        => Results.Json(
            new AuthErrorResponse(exception.Code, exception.Message),
            statusCode: exception.StatusCode);
}
