using System.Security.Claims;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Rentals;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Api.Endpoints;

public static class RentalEndpoints
{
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
            if (!TryParsePaymentMethod(request.PaymentMethod, out var paymentMethod))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["paymentMethod"] = ["Способ оплаты должен быть 'sbp' или 'card'."]
                });
            }

            try
            {
                var deal = await service.CreateAsync(
                    new CreateRentalDealCommand(
                        request.UserId,
                        request.BikeId,
                        request.StartDate,
                        request.Days ?? 1,
                        request.BatteryIds,
                        paymentMethod,
                        request.ParentFullName,
                        request.ParentPhone),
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

        admin.MapPost("/{id:guid}/finish", async (
            Guid id,
            FinishRentalDealRequest request,
            HttpRequest http,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.FinishAsync(
                    new FinishRentalDealCommand(
                        id,
                        request.ActualReturnDate,
                        request.ActualReturnTime,
                        request.ReturnCondition ?? string.Empty,
                        request.DamageDescription ?? string.Empty),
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
        .WithName("FinishRentalDeal")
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

        admin.MapPatch("/{id:guid}/next-payment", async (
            Guid id,
            UpdateRentalNextPaymentRequest request,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            PaymentMethodType? paymentMethod = null;
            if (request.PaymentMethod is not null)
            {
                if (!TryParsePaymentMethod(request.PaymentMethod, out var parsed))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["paymentMethod"] = ["Способ оплаты должен быть 'sbp' или 'card'."]
                    });
                }

                paymentMethod = parsed;
            }

            try
            {
                var deal = await service.UpdateNextPaymentSettingsAsync(
                    id,
                    request.LinkMethodOnNextPayment,
                    paymentMethod,
                    cancellationToken);
                return deal is null ? Results.NotFound() : Results.Ok(RentalDealResponse.FromModel(deal));
            }
            catch (RentalDealException exception)
            {
                return Error(exception);
            }
        })
        .WithName("UpdateRentalNextPayment")
        .Produces<RentalDealResponse>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/{id:guid}/penalty-payment", async (
            Guid id,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.CreatePenaltyPaymentAsync(
                    id,
                    cancellationToken: cancellationToken);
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
        .WithName("CreateRentalPenaltyPayment")
        .Produces<RentalDealResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/{id:guid}/retry-payment", async (
            Guid id,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deal = await service.RetryPaymentAsync(id, cancellationToken: cancellationToken);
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
        .WithName("RetryRentalDealPayment")
        .Produces<RentalDealResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status502BadGateway)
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

        customer.MapPost("/{id:guid}/penalty-payment", async (
            Guid id,
            ClaimsPrincipal principal,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            try
            {
                var deal = await service.CreatePenaltyPaymentAsync(
                    id,
                    ownerUserId: userId,
                    cancellationToken: cancellationToken);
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
        .WithName("CreateMyRentalPenaltyPayment")
        .Produces<RentalDealResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status404NotFound);

        customer.MapPost("/{id:guid}/retry-payment", async (
            Guid id,
            ClaimsPrincipal principal,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            try
            {
                var deal = await service.RetryPaymentAsync(
                    id,
                    ownerUserId: userId,
                    cancellationToken: cancellationToken);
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
        .WithName("RetryMyRentalDealPayment")
        .Produces<RentalDealResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static bool TryParsePaymentMethod(
        string? value,
        out PaymentMethodType paymentMethod)
    {
        paymentMethod = PaymentMethodType.Sbp;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (string.Equals(value.Trim(), "sbp", StringComparison.OrdinalIgnoreCase))
        {
            paymentMethod = PaymentMethodType.Sbp;
            return true;
        }

        if (string.Equals(value.Trim(), "card", StringComparison.OrdinalIgnoreCase))
        {
            paymentMethod = PaymentMethodType.Card;
            return true;
        }

        return false;
    }

    private static IResult Error(RentalDealException exception)
        => Results.Problem(exception.Message, statusCode: exception.StatusCode);
}
