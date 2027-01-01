using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Payments;
using EBikeRental.Application.Rentals;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Mail;

namespace EBikeRental.UnitTests;

public sealed class PaymentServiceTests
{
    [Fact]
    public async Task GetAllAsync_MapsRenterTransportTypeAndTimestamps()
    {
        var fixture = new Fixture();

        var result = await fixture.Service.GetAllAsync();

        Assert.Equal(2, result.Count);
        var initial = Assert.Single(result, item => item.Id == fixture.InitialPayment.Id);
        Assert.Equal("rental", initial.PaymentType);
        Assert.Equal("Иванов Иван Иванович", initial.UserFullName);
        Assert.Equal("+79990001122", initial.UserPhone);
        Assert.Equal("ivan@example.com", initial.UserEmail);
        Assert.Equal("Elvira City", initial.BikeName);
        Assert.Equal("INV-001", initial.BikeInventoryNo);
        Assert.Equal("SN-001", initial.BikeSerialNo);
        var battery = Assert.Single(initial.Batteries);
        Assert.Equal("Elvira", battery.Brand);
        Assert.Equal("48V 12Ah", battery.Model);
        Assert.Equal("AB-001", battery.Number);
        Assert.Equal("Li-ion", battery.Type);
        Assert.Equal("Elvira City", battery.CompatibleModels);
        Assert.Equal(new DateOnly(2026, 12, 10), initial.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 23), initial.PeriodEnd);
        Assert.Equal(700_000, initial.AmountKop);
        Assert.Equal("succeeded", initial.Status);
        Assert.Equal(Fixture.InitialCreatedAt, initial.CreatedAt);
        Assert.Equal(Fixture.InitialPaidAt, initial.PaidAt);
        Assert.False(initial.HasReceipt);
        Assert.Null(initial.ReceiptContentType);

        var renewal = Assert.Single(result, item => item.Id == fixture.RenewalPayment.Id);
        Assert.Equal("renewal", renewal.PaymentType);
        Assert.Equal(new DateOnly(2026, 12, 24), renewal.PeriodStart);
        Assert.Equal("pending", renewal.Status);
        Assert.Null(renewal.PaidAt);
    }

    [Fact]
    public async Task UploadReceipt_StoresAndReplacesPreviousFile()
    {
        var fixture = new Fixture();
        var pdfBytes = new byte[] { 1, 2, 3, 4 };
        var pngBytes = new byte[] { 5, 6, 7, 8 };

        await using var pdfStream = new MemoryStream(pdfBytes);
        var first = await fixture.Service.UploadReceiptAsync(
            new UploadPaymentReceiptCommand(
                fixture.InitialPayment.Id,
                "receipt.pdf",
                "application/pdf",
                pdfStream));

        Assert.NotNull(first);
        Assert.True(first!.HasReceipt);
        Assert.Equal("application/pdf", first.ReceiptContentType);
        var firstKey = fixture.InitialPayment.ReceiptUrl;
        Assert.NotNull(firstKey);
        Assert.EndsWith(".pdf", firstKey, StringComparison.Ordinal);
        Assert.Equal(pdfBytes, fixture.Receipts.Files[firstKey!].Content);

        await using var pngStream = new MemoryStream(pngBytes);
        var second = await fixture.Service.UploadReceiptAsync(
            new UploadPaymentReceiptCommand(
                fixture.InitialPayment.Id,
                "receipt.png",
                "image/png",
                pngStream));

        Assert.NotNull(second);
        Assert.Equal("image/png", second!.ReceiptContentType);
        var secondKey = fixture.InitialPayment.ReceiptUrl;
        Assert.NotNull(secondKey);
        Assert.NotEqual(firstKey, secondKey);
        Assert.EndsWith(".png", secondKey, StringComparison.Ordinal);
        Assert.Contains(firstKey!, fixture.Receipts.DeletedKeys);
        Assert.False(fixture.Receipts.Files.ContainsKey(firstKey!));
        Assert.Equal(pngBytes, fixture.Receipts.Files[secondKey!].Content);
    }

    [Fact]
    public async Task UploadReceipt_FallsBackToFileNameForOctetStream()
    {
        var fixture = new Fixture();
        var bytes = new byte[] { 9, 8, 7 };
        await using var stream = new MemoryStream(bytes);

        var result = await fixture.Service.UploadReceiptAsync(
            new UploadPaymentReceiptCommand(
                fixture.InitialPayment.Id,
                "photo.HEIC",
                "application/octet-stream",
                stream));

        Assert.NotNull(result);
        Assert.Equal("image/heic", result!.ReceiptContentType);
        var fileKey = fixture.InitialPayment.ReceiptUrl;
        Assert.NotNull(fileKey);
        Assert.EndsWith(".heic", fileKey, StringComparison.Ordinal);
        Assert.Equal(bytes, fixture.Receipts.Files[fileKey!].Content);
    }

    [Fact]
    public async Task UploadReceipt_RejectsUnsupportedContentType()
    {
        var fixture = new Fixture();
        await using var stream = new MemoryStream([1, 2, 3]);

        var exception = await Assert.ThrowsAsync<PaymentException>(() =>
            fixture.Service.UploadReceiptAsync(
                new UploadPaymentReceiptCommand(
                    fixture.InitialPayment.Id,
                    "receipt.exe",
                    "application/octet-stream",
                    stream)));

        Assert.Equal("invalid_receipt_type", exception.Code);
        Assert.Equal(400, exception.StatusCode);
        Assert.Empty(fixture.Receipts.Files);
        Assert.Null(fixture.InitialPayment.ReceiptUrl);
    }

    [Fact]
    public async Task UploadReceipt_ReturnsNullForUnknownPayment()
    {
        var fixture = new Fixture();
        await using var stream = new MemoryStream([1, 2, 3]);

        var result = await fixture.Service.UploadReceiptAsync(
            new UploadPaymentReceiptCommand(
                Guid.NewGuid(),
                "receipt.pdf",
                "application/pdf",
                stream));

        Assert.Null(result);
        Assert.Empty(fixture.Receipts.Files);
    }

    [Fact]
    public async Task OpenReceipt_ReturnsStoredFileContentAndType()
    {
        var fixture = new Fixture();
        var bytes = new byte[] { 10, 20, 30 };
        await using (var upload = new MemoryStream(bytes))
        {
            await fixture.Service.UploadReceiptAsync(
                new UploadPaymentReceiptCommand(
                    fixture.InitialPayment.Id,
                    "receipt.png",
                    "image/png",
                    upload));
        }

        var file = await fixture.Service.OpenReceiptAsync(fixture.InitialPayment.Id);
        Assert.NotNull(file);
        Assert.Equal("image/png", file!.ContentType);
        Assert.StartsWith("receipt-", file.FileName, StringComparison.Ordinal);
        Assert.EndsWith(".png", file.FileName, StringComparison.Ordinal);
        await using (file.Content)
        {
            using var copy = new MemoryStream();
            await file.Content.CopyToAsync(copy);
            Assert.Equal(bytes, copy.ToArray());
        }

        Assert.Null(await fixture.Service.OpenReceiptAsync(fixture.RenewalPayment.Id));
        Assert.Null(await fixture.Service.OpenReceiptAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task SendReceiptByEmail_AttachesReceiptWithoutPaymentDetails()
    {
        var fixture = new Fixture();
        var bytes = new byte[] { 11, 22, 33 };
        await using (var upload = new MemoryStream(bytes))
        {
            await fixture.Service.UploadReceiptAsync(
                new UploadPaymentReceiptCommand(
                    fixture.InitialPayment.Id,
                    "receipt.pdf",
                    "application/pdf",
                    upload));
        }

        var result = await fixture.Service.SendReceiptByEmailAsync(fixture.InitialPayment.Id);

        Assert.NotNull(result);
        var message = Assert.Single(fixture.Email.Messages);
        Assert.Equal("ivan@example.com", message.To);
        Assert.Contains("Elvira City", message.Subject, StringComparison.Ordinal);
        Assert.Contains("Здравствуйте, Иванов Иван Иванович!", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Чек во вложении.", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Арендатор", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Телефон", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Транспорт", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("INV-001", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("SN-001", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Тип платежа", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Период оплаты", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Сумма", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Время платежа", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Статус", message.TextBody, StringComparison.Ordinal);

        var attachment = Assert.Single(message.Attachments);
        Assert.Equal("application/pdf", attachment.ContentType);
        Assert.StartsWith("receipt-", attachment.FileName, StringComparison.Ordinal);
        Assert.EndsWith(".pdf", attachment.FileName, StringComparison.Ordinal);
        Assert.Equal(bytes, attachment.Content);
    }

    [Fact]
    public async Task SendReceiptByEmail_RequiresReceiptAndCustomerEmail()
    {
        var fixture = new Fixture();

        var missingReceipt = await Assert.ThrowsAsync<PaymentException>(() =>
            fixture.Service.SendReceiptByEmailAsync(fixture.InitialPayment.Id));
        Assert.Equal("receipt_missing", missingReceipt.Code);
        Assert.Equal(409, missingReceipt.StatusCode);

        await using (var upload = new MemoryStream([1, 2, 3]))
        {
            await fixture.Service.UploadReceiptAsync(
                new UploadPaymentReceiptCommand(
                    fixture.InitialPayment.Id,
                    "receipt.pdf",
                    "application/pdf",
                    upload));
        }

        fixture.User.Email = null;
        var missingEmail = await Assert.ThrowsAsync<PaymentException>(() =>
            fixture.Service.SendReceiptByEmailAsync(fixture.InitialPayment.Id));
        Assert.Equal("email_missing", missingEmail.Code);
        Assert.Equal(409, missingEmail.StatusCode);
        Assert.Empty(fixture.Email.Messages);
    }

    [Fact]
    public async Task SendReceiptByEmail_PropagatesEmailDeliveryFailure()
    {
        var fixture = new Fixture();
        await using (var upload = new MemoryStream([1, 2, 3]))
        {
            await fixture.Service.UploadReceiptAsync(
                new UploadPaymentReceiptCommand(
                    fixture.InitialPayment.Id,
                    "receipt.pdf",
                    "application/pdf",
                    upload));
        }

        fixture.Email.Failure = new EmailDeliveryException("SMTP is unavailable");

        await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            fixture.Service.SendReceiptByEmailAsync(fixture.InitialPayment.Id));
    }

    [Fact]
    public void SmtpEmailSender_UsesImplicitTlsOnPort465()
    {
        Assert.False(new SmtpOptions().CheckCertificateRevocation);
        Assert.True(SmtpEmailSender.UsesImplicitTls(new SmtpOptions
        {
            Host = "smtp.mail.ru",
            Port = 465,
            UseSsl = true
        }));
        Assert.False(SmtpEmailSender.UsesImplicitTls(new SmtpOptions
        {
            Host = "smtp.mail.ru",
            Port = 587,
            UseSsl = true
        }));
        Assert.False(SmtpEmailSender.UsesImplicitTls(new SmtpOptions
        {
            Host = "smtp.mail.ru",
            Port = 465,
            UseSsl = false
        }));
    }

    [Fact]
    public async Task SmtpEmailSender_RejectsUnconfiguredOptions()
    {
        var sender = new SmtpEmailSender(new SmtpOptions());

        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            sender.SendAsync(new EmailMessage(
                "customer@example.com",
                "Subject",
                "Body",
                [])));

        Assert.Contains("SMTP", exception.Message, StringComparison.Ordinal);
    }

    private sealed class Fixture
    {
        public static readonly DateTimeOffset InitialCreatedAt =
            new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        public static readonly DateTimeOffset InitialPaidAt =
            new(2026, 12, 7, 10, 5, 0, TimeSpan.Zero);
        public static readonly DateTimeOffset RenewalCreatedAt =
            new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

        public FakePaymentRepository Payments { get; } = new();
        public FakeReceiptStorage Receipts { get; } = new();
        public FakeEmailSender Email { get; } = new();
        public PaymentService Service { get; }

        public User User { get; }
        public Bike Bike { get; }
        public Rental Rental { get; }
        public Payment InitialPayment { get; }
        public Payment RenewalPayment { get; }

        public Fixture()
        {
            User = new User
            {
                Id = Guid.NewGuid(),
                Phone = "+79990001122",
                Email = "ivan@example.com",
                LastName = "Иванов",
                FirstName = "Иван",
                MiddleName = "Иванович",
                BirthDate = new DateOnly(1990, 1, 1)
            };
            Bike = new Bike
            {
                Id = Guid.NewGuid(),
                Name = "Elvira City",
                InventoryNo = "INV-001",
                SerialNo = "SN-001"
            };
            Rental = new Rental
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                BikeId = Bike.Id,
                StartDate = new DateOnly(2026, 12, 10),
                TermDays = 14,
                StartedAt = InitialCreatedAt,
                Status = RentalStatus.Active,
                User = User,
                Bike = Bike
            };
            Rental.Batteries.Add(new RentalBattery
            {
                RentalId = Rental.Id,
                BatteryId = Guid.NewGuid(),
                Brand = "Elvira",
                Name = "48V 12Ah",
                Number = "AB-001",
                Type = "Li-ion",
                CompatibleModels = "Elvira City",
                DailyPriceKop = 10_000
            });

            InitialPayment = new Payment
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                RentalId = Rental.Id,
                Kind = PaymentKind.Daily,
                PeriodStart = new DateOnly(2026, 12, 10),
                PeriodEnd = new DateOnly(2026, 12, 23),
                AmountKop = 700_000,
                Status = PaymentStatus.Succeeded,
                PaidAt = InitialPaidAt,
                CreatedAt = InitialCreatedAt,
                User = User,
                Rental = Rental
            };
            RenewalPayment = new Payment
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                RentalId = Rental.Id,
                Kind = PaymentKind.Daily,
                PeriodStart = new DateOnly(2026, 12, 24),
                PeriodEnd = new DateOnly(2027, 1, 6),
                AmountKop = 700_000,
                Status = PaymentStatus.Pending,
                CreatedAt = RenewalCreatedAt,
                User = User,
                Rental = Rental
            };
            Payments.Payments.Add(InitialPayment);
            Payments.Payments.Add(RenewalPayment);

            Service = new PaymentService(
                Payments,
                Receipts,
                Email,
                new RentalsOptions());
        }
    }

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        public List<Payment> Payments { get; } = [];

        public Task<IReadOnlyList<Payment>> GetAllAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Payment>>(
                Payments.OrderByDescending(payment => payment.CreatedAt).ToList());

        public Task<Payment?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Payment?>(Payments.FirstOrDefault(payment => payment.Id == id));

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeReceiptStorage : IReceiptStorage
    {
        public Dictionary<string, (byte[] Content, string ContentType)> Files { get; } = [];
        public List<string> DeletedKeys { get; } = [];

        public async Task<string> SaveAsync(
            Stream content,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            var extension = ReceiptFileTypes.TryGetExtension(contentType, out var found)
                ? found
                : ".bin";
            var fileKey = $"{Guid.NewGuid():N}{extension}";
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            Files[fileKey] = (buffer.ToArray(), contentType);
            return fileKey;
        }

        public Task<Stream?> OpenReadAsync(
            string fileKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Stream?>(
                Files.TryGetValue(fileKey, out var file)
                    ? new MemoryStream(file.Content, writable: false)
                    : null);
        }

        public Task DeleteAsync(
            string fileKey,
            CancellationToken cancellationToken = default)
        {
            DeletedKeys.Add(fileKey);
            Files.Remove(fileKey);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];
        public Exception? Failure { get; set; }

        public Task SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            if (Failure is not null)
            {
                return Task.FromException(Failure);
            }

            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
