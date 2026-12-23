using EBikeRental.Api.Contracts;
using EBikeRental.Application.Bikes;

namespace EBikeRental.Api.Endpoints;

public static class BikeModelEndpoints
{
    public static IEndpointRouteBuilder MapBikeModelEndpoints(this IEndpointRouteBuilder app)
    {
        var adminGroup = app.MapGroup("/api/admin/bike-models")
            .RequireAuthorization("admin")
            .WithTags("Admin: bike models");

        adminGroup.MapGet("/", async (
            IBikeModelService service,
            CancellationToken cancellationToken) =>
        {
            var models = await service.GetAllAsync(cancellationToken);
            return Results.Ok(models.Select(BikeModelResponse.FromEntity));
        })
        .WithName("GetAllBikeModels")
        .Produces<IEnumerable<BikeModelResponse>>();

        adminGroup.MapPost("/", async (
            SaveBikeModelRequest request,
            IBikeModelService service,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var model = await service.CreateAsync(request.ToCommand(), cancellationToken);
            return Results.Created(
                $"/api/admin/bike-models/{model.Id}",
                BikeModelResponse.FromEntity(model));
        })
        .RequireAuthorization("super_admin")
        .WithName("CreateBikeModel")
        .Produces<BikeModelResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        adminGroup.MapPut("/{id:guid}", async (
            Guid id,
            SaveBikeModelRequest request,
            IBikeModelService service,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var model = await service.UpdateAsync(id, request.ToCommand(), cancellationToken);
            return model is null
                ? Results.NotFound()
                : Results.Ok(BikeModelResponse.FromEntity(model));
        })
        .RequireAuthorization("super_admin")
        .WithName("UpdateBikeModel")
        .Produces<BikeModelResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem();

        adminGroup.MapDelete("/{id:guid}", async (
            Guid id,
            IBikeModelService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteAsync(id, cancellationToken);
            return result switch
            {
                BikeModelDeleteResult.Deleted => Results.NoContent(),
                BikeModelDeleteResult.NotFound => Results.NotFound(),
                BikeModelDeleteResult.HasBikes => Results.Conflict(new
                {
                    message = "Нельзя удалить папку, в которой есть велосипеды. Сначала перенесите или удалите их."
                }),
                _ => Results.Problem()
            };
        })
        .RequireAuthorization("super_admin")
        .WithName("DeleteBikeModel")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return app;
    }

    private static Dictionary<string, string[]> Validate(SaveBikeModelRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Folder name is required."];
        }

        return errors;
    }
}
