using EBikeRental.Api.Contracts;
using EBikeRental.Application.Auth;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Api.Endpoints;

public static class AdminManagementEndpoints
{
    public static IEndpointRouteBuilder MapAdminManagementEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins")
            .RequireAuthorization("super_admin")
            .WithTags("Admin: administrators");

        group.MapGet("/", async (
            AdminAuthService service,
            CancellationToken cancellationToken) =>
        {
            var admins = await service.ListAdminsAsync(cancellationToken);
            return Results.Ok(admins.Select(AdminAccountResponse.FromEntity));
        })
        .WithName("ListAdmins")
        .Produces<IEnumerable<AdminAccountResponse>>();

        group.MapPost("/", async (
            AdminCreateRequest request,
            AdminAuthService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var admin = await service.CreateAdminAsync(
                    request.Login,
                    request.Password,
                    AdminRole.Manager,
                    cancellationToken);

                return Results.Created(
                    $"/api/admin/admins/{admin.Id}",
                    AdminAccountResponse.FromEntity(admin));
            }
            catch (AuthException exception)
            {
                return Results.Json(
                    new AuthErrorResponse(exception.Code, exception.Message),
                    statusCode: exception.StatusCode);
            }
        })
        .WithName("CreateAdmin")
        .Produces<AdminAccountResponse>(StatusCodes.Status201Created)
        .Produces<AuthErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces<AuthErrorResponse>(StatusCodes.Status409Conflict);

        return app;
    }
}
