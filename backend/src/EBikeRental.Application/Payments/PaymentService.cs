using System.Globalization;
using System.Text;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Rentals;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Payments;

public interface IPaymentService
{
    Task<IReadOnlyList<PaymentView>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<PaymentView?> UploadReceiptAsync(
        UploadPaymentReceiptCommand command,
        CancellationToken cancellationToken = default);

    Task<PaymentView?> SendReceiptByEmailAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<PaymentReceiptFile?> OpenReceiptAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);
}

public sealed class PaymentService(
    IPaymentRepository payments,
    IReceiptStorage receiptStorage,
    IEmailSender emailSender,
    RentalsOptions options) : IPaymentService
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    public async Task<IReadOnlyList<PaymentView>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var list = await payments.GetAllAsync(cancellationToken);
        return list.Select(ToView).ToList();
    }

    public async Task<PaymentView?> UploadReceiptAsync(
        UploadPaymentReceiptCommand command,
        CancellationToken cancellationToken = default)
    {
        var payment = await payments.GetByIdAsync(command.PaymentId, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        if (!ReceiptFileTypes.TryNormalize(
                command.ContentType,
                command.FileName,
                out var normalizedContentType,
                out _))
        {
            throw new PaymentException(
                "invalid_receipt_type",
                "Поддерживаются только PDF и изображения (JPG, PNG, WEBP, GIF, BMP, HEIC).",
                400);
        }

        var newFileKey = await receiptStorage.SaveAsync(
            command.Content,
            normalizedContentType,
            cancellationToken);
        var previousFileKey = payment.ReceiptUrl;

        try
        {
            payment.ReceiptUrl = newFileKey;
            await payments.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            payment.ReceiptUrl = previousFileKey;
            await receiptStorage.DeleteAsync(newFileKey, cancellationToken);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousFileKey) &&
            !string.Equals(previousFileKey, newFileKey, StringComparison.Ordinal))
        {
            try
            {
                await receiptStorage.DeleteAsync(previousFileKey, cancellationToken);
            }
            catch
            {
                // Replacing the receipt succeeded; an old orphaned file must not
                // fail the upload request.
            }
        }

        return ToView(payment);
    }

    public async Task<PaymentView?> SendReceiptByEmailAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(payment.ReceiptUrl))
        {
            throw new PaymentException(
                "receipt_missing",
                "Сначала загрузите чек для этого платежа.",
                409);
        }

        var email = payment.User.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new PaymentException(
                "email_missing",
                "У арендатора не указан email — отправка чека недоступна.",
                409);
        }

        await using var stream = await receiptStorage.OpenReadAsync(
            payment.ReceiptUrl,
            cancellationToken);
        if (stream is null)
        {
            throw new PaymentException(
                "receipt_missing",
                "Файл чека не найден. Загрузите чек заново.",
                409);
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);

        var view = ToView(payment);
        var contentType = ReceiptFileTypes.GetContentType(payment.ReceiptUrl)
            ?? "application/octet-stream";
        var fileName = ReceiptFileTypes.BuildFileName(payment.Id, payment.ReceiptUrl);

        await emailSender.SendAsync(
            new EmailMessage(
                email,
                BuildEmailSubject(view),
                BuildEmailBody(view),
                [new EmailAttachment(fileName, contentType, buffer.ToArray())]),
            cancellationToken);

        return view;
    }

    public async Task<PaymentReceiptFile?> OpenReceiptAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || string.IsNullOrWhiteSpace(payment.ReceiptUrl))
        {
            return null;
        }

        var stream = await receiptStorage.OpenReadAsync(payment.ReceiptUrl, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        return new PaymentReceiptFile(
            stream,
            ReceiptFileTypes.GetContentType(payment.ReceiptUrl) ?? "application/octet-stream",
            ReceiptFileTypes.BuildFileName(payment.Id, payment.ReceiptUrl));
    }

    private static PaymentView ToView(Payment payment)
    {
        var rental = payment.Rental;
        var user = payment.User ?? rental.User;
        var bike = rental.Bike;
        var periodStart = payment.PeriodStart;
        var isInitialPayment = payment.Kind == PaymentKind.Daily &&
            periodStart is not null &&
            periodStart == rental.StartDate;

        var paymentType = payment.Kind switch
        {
            PaymentKind.Daily => isInitialPayment ? "rental" : "renewal",
            PaymentKind.DepositHold => "deposit_hold",
            PaymentKind.DepositRelease => "deposit_release",
            PaymentKind.Refund => "refund",
            PaymentKind.Penalty => "penalty",
            _ => payment.Kind.ToString().ToLowerInvariant()
        };

        var batteries = rental.Batteries
            .OrderBy(battery => battery.Brand, StringComparer.OrdinalIgnoreCase)
            .ThenBy(battery => battery.Name, StringComparer.OrdinalIgnoreCase)
            .Select(battery => new PaymentBatteryView(
                battery.BatteryId,
                battery.Brand,
                battery.Name,
                battery.Number,
                battery.Type,
                battery.CompatibleModels))
            .ToList();

        var hasReceipt = !string.IsNullOrWhiteSpace(payment.ReceiptUrl);

        return new PaymentView(
            payment.Id,
            payment.RentalId,
            payment.UserId,
            BuildFullName(user),
            user.Phone,
            user.Email,
            rental.BikeId,
            bike.Name,
            bike.InventoryNo,
            bike.SerialNo,
            batteries,
            payment.PeriodStart,
            payment.PeriodEnd,
            paymentType,
            payment.AmountKop,
            payment.Status.ToString().ToLowerInvariant(),
            payment.CreatedAt,
            payment.PaidAt,
            payment.ProviderTxId,
            hasReceipt,
            hasReceipt
                ? ReceiptFileTypes.GetContentType(payment.ReceiptUrl)
                : null);
    }

    private string BuildEmailSubject(PaymentView view)
    {
        var createdAt = FormatBusinessTime(view.CreatedAt, includeTime: false);
        return $"Чек по аренде велосипеда {view.BikeName} от {createdAt}";
    }

    private string BuildEmailBody(PaymentView view)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Здравствуйте, {view.UserFullName}!");
        builder.AppendLine();
        builder.AppendLine("Направляем чек об оплате аренды велосипеда.");
        builder.AppendLine();
        builder.AppendLine("Чек во вложении.");
        return builder.ToString();
    }

    private string FormatBusinessTime(DateTimeOffset value, bool includeTime)
    {
        var offset = TimeSpan.FromMinutes(options.TimeZoneOffsetMinutes);
        var format = includeTime ? "dd.MM.yyyy HH:mm:ss" : "dd.MM.yyyy";
        var text = value.ToOffset(offset).ToString(format, RuCulture);
        return includeTime && options.TimeZoneOffsetMinutes == 180
            ? $"{text} (МСК)"
            : text;
    }

    private static string BuildFullName(User user)
        => string.Join(
            " ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
}
