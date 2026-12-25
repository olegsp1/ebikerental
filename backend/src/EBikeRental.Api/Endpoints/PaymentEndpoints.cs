using EBikeRental.Api.Contracts;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Payments;

namespace EBikeRental.Api.Endpoints;

public static class PaymentEndpoints
{
    private const long MaxReceiptBytes = 20 * 1024 * 1024;

    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        // Payment list and receipts are part of daily manager work: both the main
        // administrator and document managers may process payments.
        var admin = app.MapGroup("/api/admin/payments")
            .RequireAuthorization("admin")
            .WithTags("Admin: payments");

        admin.MapGet("", async (
            IPaymentService service,
            CancellationToken cancellationToken) =>
        {
            var payments = await service.GetAllAsync(cancellationToken);
            return Results.Ok(payments.Select(PaymentResponse.FromModel));
        })
        .WithName("GetPayments")
        .Produces<IEnumerable<PaymentResponse>>();

        admin.MapGet("/{id:guid}/receipt", async (
            Guid id,
            IPaymentService service,
            CancellationToken cancellationToken) =>
        {
            var file = await service.OpenReceiptAsync(id, cancellationToken);
            return file is null
                ? Results.NotFound()
                : Results.File(file.Content, file.ContentType, file.FileName);
        })
        .WithName("GetPaymentReceipt")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/{id:guid}/receipt", async (
            Guid id,
            HttpRequest request,
            IPaymentService service,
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
            if (file is null || file.Length == 0)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["Receipt file is required."]
                });
            }

            if (file.Length > MaxReceiptBytes)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["Receipt must be 20 MB or smaller."]
                });
            }

            try
            {
                await using var stream = file.OpenReadStream();
                var payment = await service.UploadReceiptAsync(
                    new UploadPaymentReceiptCommand(
                        id,
                        file.FileName,
                        file.ContentType,
                        stream),
                    cancellationToken);

                return payment is null
                    ? Results.NotFound()
                    : Results.Ok(PaymentResponse.FromModel(payment));
            }
            catch (PaymentException exception)
            {
                return Error(exception);
            }
        })
        .WithName("UploadPaymentReceipt")
        .DisableAntiforgery()
        .Accepts<IFormFile>("multipart/form-data")
        .Produces<PaymentResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/{id:guid}/send-receipt", async (
            Guid id,
            IPaymentService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var payment = await service.SendReceiptByEmailAsync(id, cancellationToken);
                return payment is null
                    ? Results.NotFound()
                    : Results.Ok(PaymentResponse.FromModel(payment));
            }
            catch (PaymentException exception)
            {
                return Error(exception);
            }
            catch (EmailDeliveryException exception)
            {
                return Results.Problem(
                    exception.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("SendPaymentReceiptByEmail")
        .Produces<PaymentResponse>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult Error(PaymentException exception)
        => Results.Problem(exception.Message, statusCode: exception.StatusCode);
}
