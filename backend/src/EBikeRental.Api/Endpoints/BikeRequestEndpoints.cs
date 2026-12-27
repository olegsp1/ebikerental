using System.Security.Claims;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.BikeRequests;

namespace EBikeRental.Api.Endpoints;

public static class BikeRequestEndpoints
{
    public static IEndpointRouteBuilder MapBikeRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/bike-requests")
            .RequireAuthorization("admin")
            .WithTags("Admin: bike requests");

        admin.MapGet("", async (
            IBikeRequestService service,
            CancellationToken cancellationToken) =>
        {
            var requests = await service.GetAllAsync(cancellationToken);
            return Results.Ok(requests.Select(BikeRequestResponse.FromModel));
        })
        .WithName("GetBikeRequests")
        .Produces<IEnumerable<BikeRequestResponse>>();

        admin.MapDelete("/{id:guid}", async (
            Guid id,
            IBikeRequestService service,
            CancellationToken cancellationToken) =>
        {
            var deleted = await service.DeleteAsync(id, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithName("DeleteBikeRequest")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        var customer = app.MapGroup("/api/account/bike-requests")
            .RequireAuthorization("customer")
            .WithTags("Account: bike requests");

        customer.MapPost("", async (
            CreateBikeRequestRequest request,
            ClaimsPrincipal principal,
            IBikeRequestService service,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            try
            {
                var created = await service.CreateAsync(
                    new CreateBikeRequestCommand(userId, request.BikeId, request.Days),
                    cancellationToken);

                return created is null
                    ? Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["bikeId"] = ["Клиент или велосипед не найден."]
                    })
                    : Results.Created(
                        $"/api/account/bike-requests/{created.Id}",
                        BikeRequestResponse.FromModel(created));
            }
            catch (BikeRequestException exception)
            {
                return Results.Problem(exception.Message, statusCode: exception.StatusCode);
            }
        })
        .WithName("CreateBikeRequest")
        .Produces<BikeRequestResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
