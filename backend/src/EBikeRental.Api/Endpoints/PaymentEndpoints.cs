using System.Globalization;
using System.Text.Json;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Payments;
using EBikeRental.Application.Rentals;
using EBikeRental.Infrastructure.Payments;
using Microsoft.Extensions.Logging;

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

        // Public T-Bank HTTP notification endpoint. T-Bank calls it with a signed
        // JSON body; the token is validated against the terminal password.
        var tbank = app.MapGroup("/api/payments/tbank")
            .WithTags("Payments: T-Bank");

        tbank.MapPost("/notification", async (
            HttpRequest request,
            ITBankClient tbankClient,
            IRentalDealService rentalService,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("EBikeRental.Api.Payments.TBankNotification");

            string rawBody;
            try
            {
                using var reader = new StreamReader(request.Body);
                rawBody = await reader.ReadToEndAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "T-Bank incoming notification body could not be read.");
                return Results.BadRequest();
            }

            logger.LogInformation(
                "T-Bank incoming notification: {Payload}",
                TBankLogSanitizer.SanitizeJson(rawBody));

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(rawBody);
            }
            catch (JsonException)
            {
                logger.LogWarning("T-Bank incoming notification rejected: invalid JSON.");
                return Results.BadRequest();
            }

            using (document)
            {
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    logger.LogWarning("T-Bank incoming notification rejected: body is not a JSON object.");
                    return Results.BadRequest();
                }

                var parameters = new Dictionary<string, object?>(
                    StringComparer.OrdinalIgnoreCase);

                foreach (var property in root.EnumerateObject())
                {
                    if (string.Equals(property.Name, "Data", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(property.Name, "Receipt", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    object? value = property.Value.ValueKind switch
                    {
                        JsonValueKind.String => property.Value.GetString(),
                        JsonValueKind.Number => property.Value.GetRawText(),
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        _ => null
                    };

                    if (value is not null)
                    {
                        parameters[property.Name] = value;
                    }
                }

                if (!tbankClient.VerifyNotificationToken(parameters))
                {
                    logger.LogWarning("T-Bank incoming notification rejected: invalid token.");
                    return Results.Unauthorized();
                }

                logger.LogInformation("T-Bank incoming notification token verified.");

                var dataAccountToken = ReadNestedString(root, "Data", "AccountToken");
                var dataRequestKey = ReadNestedString(root, "Data", "RequestKey");
                var notification = new TBankPaymentNotification(
                    PaymentId: ReadString(parameters, "PaymentId"),
                    OrderId: ReadString(parameters, "OrderId"),
                    Status: ReadString(parameters, "Status"),
                    Success: ReadBool(parameters, "Success"),
                    RebillId: ReadString(parameters, "RebillId"),
                    Pan: ReadString(parameters, "Pan"),
                    CardId: ReadString(parameters, "CardId"),
                    CardType: ReadString(parameters, "CardType"),
                    RequestKey: ReadString(parameters, "RequestKey") ?? dataRequestKey,
                    AccountToken: ReadString(parameters, "AccountToken") ?? dataAccountToken,
                    NotificationType: ReadString(parameters, "NotificationType"),
                    BankMemberName: ReadString(parameters, "BankMemberName"));

                var processed = await rentalService.ProcessPaymentNotificationAsync(
                    notification,
                    cancellationToken);

                logger.LogInformation(
                    "T-Bank incoming notification processed: {Processed}, type={NotificationType}, status={Status}, paymentId={PaymentId}, orderId={OrderId}.",
                    processed,
                    notification.NotificationType,
                    notification.Status,
                    notification.PaymentId,
                    notification.OrderId);

                return Results.Text("OK", "text/plain");
            }
        })
        .WithName("TBankPaymentNotification")
        .Produces<string>()
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static string? ReadString(
        IReadOnlyDictionary<string, object?> parameters,
        string name)
    {
        if (!parameters.TryGetValue(name, out var value) || value is null)
        {
            return null;
        }

        return value switch
        {
            string text => text,
            bool flag => flag ? "true" : "false",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };
    }

    private static string? ReadNestedString(
        JsonElement root,
        string objectName,
        string propertyName)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, objectName, StringComparison.OrdinalIgnoreCase) ||
                property.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var nested in property.Value.EnumerateObject())
            {
                if (!string.Equals(nested.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return nested.Value.ValueKind switch
                {
                    JsonValueKind.String => nested.Value.GetString(),
                    JsonValueKind.Number => nested.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => null
                };
            }
        }

        return null;
    }

    private static bool ReadBool(
        IReadOnlyDictionary<string, object?> parameters,
        string name)
    {
        if (!parameters.TryGetValue(name, out var value) || value is null)
        {
            return false;
        }

        return value switch
        {
            bool flag => flag,
            string text => bool.TryParse(text, out var parsed)
                ? parsed
                : string.Equals(text, "1", StringComparison.Ordinal),
            _ => false
        };
    }

    private static IResult Error(PaymentException exception)
        => Results.Problem(exception.Message, statusCode: exception.StatusCode);
}
