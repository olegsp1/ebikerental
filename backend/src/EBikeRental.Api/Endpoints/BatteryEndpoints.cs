using EBikeRental.Api.Contracts;
using EBikeRental.Application.Batteries;

namespace EBikeRental.Api.Endpoints;

public static class BatteryEndpoints
{
    public static IEndpointRouteBuilder MapBatteryEndpoints(this IEndpointRouteBuilder app)
    {
        // Managers need the battery list to attach batteries to a rental deal;
        // editing the battery stock stays with the main administrator.
        var adminGroup = app.MapGroup("/api/admin/batteries")
            .RequireAuthorization("admin")
            .WithTags("Admin: batteries");

        adminGroup.MapGet("/", async (
            bool? activeOnly,
            IBatteryService service,
            CancellationToken cancellationToken) =>
        {
            var batteries = activeOnly == true
                ? await service.GetActiveAsync(cancellationToken)
                : await service.GetAllAsync(cancellationToken);

            return Results.Ok(batteries.Select(BatteryResponse.FromEntity));
        })
        .WithName("GetAllBatteries")
        .Produces<IEnumerable<BatteryResponse>>();

        adminGroup.MapPost("/", async (
            SaveBatteryRequest request,
            IBatteryService service,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var battery = await service.CreateAsync(request.ToCommand(), cancellationToken);
            return Results.Created(
                $"/api/admin/batteries/{battery.Id}",
                BatteryResponse.FromEntity(battery));
        })
        .RequireAuthorization("super_admin")
        .WithName("CreateBattery")
        .Produces<BatteryResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        adminGroup.MapPut("/{id:guid}", async (
            Guid id,
            SaveBatteryRequest request,
            IBatteryService service,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var battery = await service.UpdateAsync(id, request.ToCommand(), cancellationToken);
            return battery is null
                ? Results.NotFound()
                : Results.Ok(BatteryResponse.FromEntity(battery));
        })
        .RequireAuthorization("super_admin")
        .WithName("UpdateBattery")
        .Produces<BatteryResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem();

        adminGroup.MapDelete("/{id:guid}", async (
            Guid id,
            IBatteryService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteAsync(id, cancellationToken);
            return result switch
            {
                BatteryDeleteResult.Deleted => Results.NoContent(),
                BatteryDeleteResult.NotFound => Results.NotFound(),
                BatteryDeleteResult.HasRentals => Results.Conflict(new
                {
                    message = "Нельзя удалить аккумулятор, который использовался в сделках аренды."
                }),
                _ => Results.Problem()
            };
        })
        .RequireAuthorization("super_admin")
        .WithName("DeleteBattery")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return app;
    }

    private static Dictionary<string, string[]> Validate(SaveBatteryRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Brand))
        {
            errors["brand"] = ["Brand is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Model name is required."];
        }

        if (string.IsNullOrWhiteSpace(request.CompatibleModels))
        {
            errors["compatibleModels"] = ["Compatible bike models are required."];
        }

        if (request.DailyPriceKop < 0)
        {
            errors["dailyPriceKop"] = ["Daily price cannot be negative."];
        }

        if (request.ValueKop < 0)
        {
            errors["valueKop"] = ["Value cannot be negative."];
        }

        if (request.LossPenaltyKop < 0)
        {
            errors["lossPenaltyKop"] = ["Loss penalty cannot be negative."];
        }

        return errors;
    }
}
