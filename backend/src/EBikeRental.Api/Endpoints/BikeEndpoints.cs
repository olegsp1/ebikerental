using EBikeRental.Api.Contracts;
using EBikeRental.Application.Bikes;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Api.Endpoints;

public static class BikeEndpoints
{
    private const long MaxPhotoBytes = 10 * 1024 * 1024;

    private static readonly string[] AllowedPhotoContentTypes =
    [
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif",
        "image/avif"
    ];

    public static IEndpointRouteBuilder MapBikeEndpoints(this IEndpointRouteBuilder app)
    {
        var publicGroup = app.MapGroup("/api/bikes").WithTags("Bikes");

        publicGroup.MapGet("/", async (
            bool? includeUnavailable,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            if (includeUnavailable == true)
            {
                var all = await service.GetAllAsync(cancellationToken);
                var ordered = all
                    .OrderBy(bike => StatusRank(bike.Status))
                    .ThenBy(bike => bike.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(BikeResponse.FromEntity);

                return Results.Ok(ordered);
            }

            var bikes = await service.GetAvailableAsync(cancellationToken);
            return Results.Ok(bikes.Select(BikeResponse.FromEntity));
        })
        .WithName("GetAvailableBikes")
        .Produces<IEnumerable<BikeResponse>>();

        publicGroup.MapGet("/{id:guid}", async (
            Guid id,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            var bike = await service.GetByIdAsync(id, cancellationToken);
            return bike is null
                ? Results.NotFound()
                : Results.Ok(BikeResponse.FromEntity(bike));
        })
        .WithName("GetBikeById")
        .Produces<BikeResponse>()
        .Produces(StatusCodes.Status404NotFound);

        publicGroup.MapGet("/{bikeId:guid}/photos/{photoId:guid}", async (
            Guid bikeId,
            Guid photoId,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            var content = await service.OpenPhotoAsync(bikeId, photoId, cancellationToken);
            return content is null
                ? Results.NotFound()
                : Results.File(content.Content, content.ContentType);
        })
        .WithName("GetBikePhoto")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Every administrator may read the full bike list (managers need it to
        // create rental deals); changing the fleet stays with the main admin.
        var adminGroup = app.MapGroup("/api/admin/bikes")
            .RequireAuthorization("admin")
            .WithTags("Admin: bikes");

        adminGroup.MapGet("/", async (IBikeCatalogService service, CancellationToken cancellationToken) =>
        {
            var bikes = await service.GetAllAsync(cancellationToken);
            return Results.Ok(bikes.Select(BikeResponse.FromEntity));
        })
        .WithName("GetAllBikes");

        adminGroup.MapPost("/", async (
            CreateBikeRequest request,
            IBikeCatalogService service,
            IBikeModelService modelService,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count == 0 &&
                await modelService.GetByIdAsync(request.ModelId, cancellationToken) is null)
            {
                errors["modelId"] = ["Unknown bike model folder."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var bike = await service.CreateAsync(request.ToCommand(), cancellationToken);
            return Results.Created($"/api/bikes/{bike.Id}", BikeResponse.FromEntity(bike));
        })
        .RequireAuthorization("super_admin")
        .WithName("CreateBike")
        .Produces<BikeResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        adminGroup.MapPut("/{id:guid}", async (
            Guid id,
            CreateBikeRequest request,
            IBikeCatalogService service,
            IBikeModelService modelService,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count == 0 &&
                await modelService.GetByIdAsync(request.ModelId, cancellationToken) is null)
            {
                errors["modelId"] = ["Unknown bike model folder."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var bike = await service.UpdateAsync(id, request.ToCommand(), cancellationToken);
            return bike is null
                ? Results.NotFound()
                : Results.Ok(BikeResponse.FromEntity(bike));
        })
        .RequireAuthorization("super_admin")
        .WithName("UpdateBike")
        .Produces<BikeResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem();

        adminGroup.MapPatch("/{id:guid}/status", async (
            Guid id,
            UpdateBikeStatusRequest request,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Status) ||
                !Enum.TryParse<BikeStatus>(request.Status, ignoreCase: true, out var status) ||
                !Enum.IsDefined(status))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["status"] = ["Unknown bike status."]
                });
            }

            var bike = await service.UpdateStatusAsync(id, status, cancellationToken);
            return bike is null
                ? Results.NotFound()
                : Results.Ok(BikeResponse.FromEntity(bike));
        })
        .RequireAuthorization("super_admin")
        .WithName("UpdateBikeStatus")
        .Produces<BikeResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem();

        adminGroup.MapDelete("/{id:guid}", async (
            Guid id,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteAsync(id, cancellationToken);
            return result switch
            {
                BikeDeleteResult.Deleted => Results.NoContent(),
                BikeDeleteResult.NotFound => Results.NotFound(),
                BikeDeleteResult.HasRentals => Results.Conflict(new
                {
                    message = "Нельзя удалить велосипед, по которому есть аренды."
                }),
                _ => Results.Problem()
            };
        })
        .RequireAuthorization("super_admin")
        .WithName("DeleteBike")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        adminGroup.MapPost("/{id:guid}/photos", async (
            Guid id,
            IFormFile file,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (file.Length == 0)
            {
                errors["file"] = ["Photo file is required."];
            }
            else if (file.Length > MaxPhotoBytes)
            {
                errors["file"] = ["Photo must be 10 MB or smaller."];
            }

            if (!AllowedPhotoContentTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            {
                errors["file"] = ["Supported photo types: JPEG, PNG, WebP, GIF, AVIF."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            await using var stream = file.OpenReadStream();
            var photo = await service.AddPhotoAsync(id, stream, file.ContentType, cancellationToken);

            return photo is null
                ? Results.NotFound()
                : Results.Created(
                    $"/api/bikes/{id}/photos/{photo.Id}",
                    BikePhotoResponse.FromEntity(photo, id));
        })
        .RequireAuthorization("super_admin")
        .WithName("AddBikePhoto")
        .DisableAntiforgery()
        .Accepts<IFormFile>("multipart/form-data")
        .Produces<BikePhotoResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem();

        adminGroup.MapDelete("/{id:guid}/photos/{photoId:guid}", async (
            Guid id,
            Guid photoId,
            IBikeCatalogService service,
            CancellationToken cancellationToken) =>
        {
            var deleted = await service.DeletePhotoAsync(id, photoId, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .RequireAuthorization("super_admin")
        .WithName("DeleteBikePhoto")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static int StatusRank(BikeStatus status) => status switch
    {
        BikeStatus.Available => 0,
        BikeStatus.Rented => 1,
        BikeStatus.Service => 2,
        _ => 3
    };

    private static Dictionary<string, string[]> Validate(CreateBikeRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.ModelId == Guid.Empty)
        {
            errors["modelId"] = ["Model folder is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Name is required."];
        }

        if (string.IsNullOrWhiteSpace(request.InventoryNo))
        {
            errors["inventoryNo"] = ["Inventory number is required."];
        }

        if (request.DailyPriceKop <= 0)
        {
            errors["dailyPriceKop"] = ["Daily price must be greater than zero."];
        }

        if (request.DailyPriceWithoutDiscountKop is { } priceWithoutDiscount &&
            priceWithoutDiscount <= request.DailyPriceKop)
        {
            errors["dailyPriceWithoutDiscountKop"] =
                ["Price without discount must be greater than the daily price."];
        }

        if (request.DepositKop < 0)
        {
            errors["depositKop"] = ["Deposit cannot be negative."];
        }

        if (request.ChargerValueKop < 0)
        {
            errors["chargerValueKop"] = ["Charger value cannot be negative."];
        }

        if (request.ValueKop < 0)
        {
            errors["valueKop"] = ["Estimated value cannot be negative."];
        }

        if (request.LossPenaltyKop < 0)
        {
            errors["lossPenaltyKop"] = ["Loss penalty cannot be negative."];
        }

        if (!string.IsNullOrWhiteSpace(request.Status) &&
            (!Enum.TryParse<BikeStatus>(request.Status, ignoreCase: true, out var status) ||
             !Enum.IsDefined(status)))
        {
            errors["status"] = ["Unknown bike status."];
        }

        return errors;
    }
}
