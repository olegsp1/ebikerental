using System.Security.Claims;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Rentals;

namespace EBikeRental.Api.Endpoints;

public static class RentalEndpoints
{
    private const long MaxDocumentBytes = 20 * 1024 * 1024;

    public static IEndpointRouteBuilder MapRentalEndpoints(
        this IEndpointRouteBuilder app,
        bool includeDevelopmentTools)
    {
        // Rental deals are part of daily manager work: both the main administrator
        // and document managers may create and process them.
        var admin = app.MapGroup("/api/admin/rental-deals")
            .RequireAuthorization("admin")
            .WithTags("Admin: rental deals");

        admin.MapGet("", async (
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            var deals = await service.GetAllAsync(cancellationToken);
            return Results.Ok(deals.Select(RentalDealResponse.FromModel));
        })
        .WithName("GetRentalDeals")
        .Produces<IEnumerable<RentalDealResponse>>();

        admin.MapPost("", async (
            CreateRentalDealRequest request,
            HttpRequest http,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.CreateAsync(
                    new CreateRentalDealCommand(
                        request.UserId,
                        request.BikeId,
                        request.StartDate,
                        request.Days ?? 1,
                        request.BatteryIds),
                    http.HttpContext.Connection.RemoteIpAddress?.ToString(),
                    http.Headers.UserAgent.ToString(),
                    cancellationToken);

                return deal is null
                    ? Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["userId"] = ["Клиент или велосипед не найден."]
                    })
                    : Results.Created(
                        $"/api/admin/rental-deals/{deal.Id}",
                        RentalDealResponse.FromModel(deal));
            }
            catch (RentalDealException exception)
            {
                return Error(exception);
            }
            catch (TBankException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
            catch (PodpislonException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("CreateRentalDeal")
        .Produces<RentalDealResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status502BadGateway);

        admin.MapPost("/{id:guid}/refresh", async (
            Guid id,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.RefreshAsync(id, cancellationToken);
                return deal is null ? Results.NotFound() : Results.Ok(RentalDealResponse.FromModel(deal));
            }
            catch (TBankException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
            catch (PodpislonException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("RefreshRentalDeal")
        .Produces<RentalDealResponse>()
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPut("/{id:guid}/contract", async (
            Guid id,
            HttpRequest request,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            if (!request.HasFormContentType)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["A multipart/form-data request is required."]
                });
            }

            var form = await request.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("file");
            var errors = new Dictionary<string, string[]>();

            if (file is null || file.Length == 0)
            {
                errors["file"] = ["PDF file is required."];
            }
            else if (file.Length > MaxDocumentBytes)
            {
                errors["file"] = ["Document must be 20 MB or smaller."];
            }
            else if (!string.Equals(
                file.ContentType,
                "application/pdf",
                StringComparison.OrdinalIgnoreCase))
            {
                errors["file"] = ["Only PDF documents are supported."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            await using var stream = file!.OpenReadStream();
            await using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);

            try
            {
                var deal = await service.ReplaceContractAsync(
                    id,
                    buffer.ToArray(),
                    cancellationToken);

                return deal is null ? Results.NotFound() : Results.Ok(RentalDealResponse.FromModel(deal));
            }
            catch (RentalDealException exception)
            {
                return Error(exception);
            }
            catch (ArgumentException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = [exception.Message]
                });
            }
        })
        .WithName("ReplaceRentalDealContract")
        .DisableAntiforgery()
        .Accepts<IFormFile>("multipart/form-data")
        .Produces<RentalDealResponse>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/{id:guid}/submit", async (
            Guid id,
            HttpRequest http,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.SubmitContractAsync(
                    id,
                    http.HttpContext.Connection.RemoteIpAddress?.ToString(),
                    http.Headers.UserAgent.ToString(),
                    cancellationToken);

                return deal is null ? Results.NotFound() : Results.Ok(RentalDealResponse.FromModel(deal));
            }
            catch (RentalDealException exception)
            {
                return Error(exception);
            }
            catch (PodpislonException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("SubmitRentalDealContract")
        .Produces<RentalDealResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/{id:guid}/cancel", async (
            Guid id,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.CancelAsync(id, cancellationToken);
                return deal is null ? Results.NotFound() : Results.Ok(RentalDealResponse.FromModel(deal));
            }
            catch (RentalDealException exception)
            {
                return Error(exception);
            }
            catch (TBankException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("CancelRentalDeal")
        .Produces<RentalDealResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status404NotFound);

        if (includeDevelopmentTools)
        {
            // Development-only: emulates a successful T-Bank payment when the
            // acquiring sandbox/credentials are not available locally.
            admin.MapPost("/{id:guid}/confirm", async (
                Guid id,
                IRentalDealService service,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    var deal = await service.ConfirmPaymentAsync(id, cancellationToken);
                    return deal is null ? Results.NotFound() : Results.Ok(RentalDealResponse.FromModel(deal));
                }
                catch (RentalDealException exception)
                {
                    return Error(exception);
                }
                catch (PodpislonException exception)
                {
                    return Results.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
                }
            })
            .WithName("ConfirmRentalDealPayment")
            .Produces<RentalDealResponse>()
            .Produces(StatusCodes.Status404NotFound);
        }

        var customer = app.MapGroup("/api/account/rental-deals")
            .RequireAuthorization("customer")
            .WithTags("Account: rental deals");

        customer.MapGet("", async (
            ClaimsPrincipal principal,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            var deals = await service.GetForUserAsync(userId, cancellationToken);
            return Results.Ok(deals.Select(RentalDealResponse.FromModel));
        })
        .WithName("GetMyRentalDeals")
        .Produces<IEnumerable<RentalDealResponse>>();

        return app;
    }

    private static IResult Error(RentalDealException exception)
        => Results.Problem(exception.Message, statusCode: exception.StatusCode);
}
