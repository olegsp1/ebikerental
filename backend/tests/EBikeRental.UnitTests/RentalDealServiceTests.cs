using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Documents;
using EBikeRental.Application.Passports;
using EBikeRental.Application.Rentals;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Payments;

namespace EBikeRental.UnitTests;

public sealed class RentalDealServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateAsync_CreatesDraftPaymentAndReservesBike()
    {
        var fixture = new Fixture();
        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 14),
            "127.0.0.1",
            "unit-test");

        Assert.NotNull(result);
        Assert.Equal(700_000, result!.AmountKop);
        Assert.Equal(14, result.Days);
        Assert.Equal(new DateOnly(2026, 12, 10), result.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 23), result.PeriodEnd);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Equal("draft", result.DocumentStatus);
        Assert.Equal("pending", result.PaymentStatus);
        Assert.Equal("https://pay.tbank.test/1", result.PaymentUrl);
        Assert.StartsWith("data:image/png", result.QrCodeDataUrl);

        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(50_000, rental.DailyPriceKop);
        Assert.Equal(500_000, rental.DepositKop);

        var payment = Assert.Single(fixture.Rentals.Payments);
        Assert.Equal(700_000, payment.AmountKop);
        Assert.Equal(PaymentKind.Daily, payment.Kind);
        Assert.Equal("payment-1", payment.ProviderTxId);
        Assert.Equal(1, fixture.TBank.InitCalls);
        Assert.Equal(700_000, fixture.TBank.LastAmountKop);

        var draft = Assert.Single(fixture.Documents.Drafts);
        Assert.Equal(DocumentStatus.Draft, draft.Status);
        Assert.Equal(DocumentKind.RentalContract, draft.Kind);
        Assert.Equal(3, fixture.Documents.LastContent!.Length);
    }

    [Fact]
    public async Task CreateAsync_UsesDailyPriceIgnoringPriceWithoutDiscount()
    {
        var fixture = new Fixture();
        fixture.Bike.DailyPriceWithoutDiscountKop = 70_000;

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 2),
            null,
            null);

        Assert.NotNull(result);
        Assert.Equal(100_000, result!.AmountKop);
        Assert.Equal(100_000, fixture.TBank.LastAmountKop);
        Assert.Equal(50_000, fixture.ContractGenerator.LastData!.DailyPriceKop);
        Assert.Equal(100_000, fixture.ContractGenerator.LastData!.TotalKop);

        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal(50_000, rental.DailyPriceKop);
    }

    [Fact]
    public async Task CreateAsync_FillsPassportDataIntoContract()
    {
        var fixture = new Fixture();
        fixture.Passports.Data = new PassportData(
            "1234",
            "567890",
            "ОВД района",
            new DateOnly(2015, 3, 1),
            "770-001");

        await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 1),
            null,
            null);

        Assert.NotNull(fixture.ContractGenerator.LastData);
        Assert.Equal("1234", fixture.ContractGenerator.LastData!.PassportSeries);
        Assert.Equal("567890", fixture.ContractGenerator.LastData!.PassportNumber);
        Assert.Equal("ОВД района", fixture.ContractGenerator.LastData!.PassportIssuedBy);
        Assert.Equal(new DateOnly(2015, 3, 1), fixture.ContractGenerator.LastData!.PassportIssueDate);
    }

    [Fact]
    public async Task CreateAsync_FillsBikeContractFieldsIntoContract()
    {
        var fixture = new Fixture();
        fixture.Bike.Charger = "Elvira 54.6V 2A";
        fixture.Bike.ChargerValueKop = 150_000;
        fixture.Bike.ValueKop = 2_000_000;
        fixture.Bike.LossPenaltyKop = 1_500_000;

        await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 1),
            null,
            null);

        var contract = fixture.ContractGenerator.LastData!;
        Assert.Equal("Elvira 54.6V 2A", contract.Charger);
        Assert.Equal(150_000, contract.ChargerValueKop);
        Assert.Equal(2_000_000, contract.BikeValueKop);
        Assert.Equal(1_500_000, contract.BikeLossPenaltyKop);
        Assert.NotEqual(fixture.Bike.DepositKop, contract.BikeValueKop);
    }

    [Fact]
    public async Task CreateAsync_AddsSelectedBatteriesToTotalAndSnapshotsThem()
    {
        var fixture = new Fixture();
        var first = fixture.AddBattery(
            "Elvira",
            "48V 12Ah",
            "Elvira City 26",
            dailyPriceKop: 10_000,
            valueKop: 1_500_000,
            lossPenaltyKop: 2_000_000);
        var second = fixture.AddBattery(
            "Elvira",
            "48V 16Ah",
            "Elvira City 26, Elvira Cargo",
            dailyPriceKop: 15_000,
            valueKop: 2_000_000,
            lossPenaltyKop: 2_500_000);

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 3,
                BatteryIds: [first.Id, second.Id]),
            null,
            null);

        Assert.NotNull(result);
        // (50 000 bike + 10 000 + 15 000 batteries) * 3 days
        Assert.Equal(225_000, result!.AmountKop);
        Assert.Equal(225_000, fixture.TBank.LastAmountKop);
        Assert.Equal(25_000, result.BatteriesDailyPriceKop);
        Assert.Equal(2, result.Batteries.Count);

        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal(2, rental.Batteries.Count);
        var snapshot = Assert.Single(rental.Batteries, item => item.BatteryId == first.Id);
        Assert.Equal("Elvira", snapshot.Brand);
        Assert.Equal("48V 12Ah", snapshot.Name);
        Assert.Equal("Elvira City 26", snapshot.CompatibleModels);
        Assert.Equal(10_000, snapshot.DailyPriceKop);
        Assert.Equal(1_500_000, snapshot.ValueKop);
        Assert.Equal(2_000_000, snapshot.LossPenaltyKop);

        var contract = fixture.ContractGenerator.LastData!;
        Assert.Equal(225_000, contract.TotalKop);
        Assert.Equal(2, contract.Batteries.Count);
        Assert.Contains(contract.Batteries, item => item.CompatibleModels == "Elvira City 26");
        Assert.Contains(
            contract.Batteries,
            item => item.LossPenaltyKop == 2_500_000);
    }

    [Fact]
    public async Task CreateAsync_RejectsUnknownOrInactiveBattery()
    {
        var fixture = new Fixture();
        var inactive = fixture.AddBattery(
            "Elvira",
            "48V 12Ah",
            "Elvira City 26",
            dailyPriceKop: 10_000,
            valueKop: 1_500_000);
        inactive.IsActive = false;

        var missing = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreateAsync(
                new CreateRentalDealCommand(
                    fixture.User.Id,
                    fixture.Bike.Id,
                    null,
                    1,
                    BatteryIds: [Guid.NewGuid()]),
                null,
                null));
        Assert.Equal("battery_not_found", missing.Code);

        var disabled = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreateAsync(
                new CreateRentalDealCommand(
                    fixture.User.Id,
                    fixture.Bike.Id,
                    null,
                    1,
                    BatteryIds: [inactive.Id]),
                null,
                null));
        Assert.Equal("battery_inactive", disabled.Code);

        Assert.Empty(fixture.Rentals.Rentals);
        Assert.Equal(0, fixture.TBank.InitCalls);
    }

    [Fact]
    public async Task CreateAsync_RejectsBusyBike()
    {
        var fixture = new Fixture();
        fixture.Rentals.Rentals.Add(new Rental
        {
            Id = Guid.NewGuid(),
            UserId = fixture.User.Id,
            BikeId = fixture.Bike.Id,
            Status = RentalStatus.Active
        });

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreateAsync(
                new CreateRentalDealCommand(fixture.User.Id, fixture.Bike.Id, null, 1),
                null,
                null));

        Assert.Equal("bike_unavailable", exception.Code);
        Assert.Empty(fixture.Rentals.Payments);
        Assert.Equal(0, fixture.TBank.InitCalls);
    }

    [Fact]
    public async Task CreateAsync_ValidatesDays()
    {
        var fixture = new Fixture();

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreateAsync(
                new CreateRentalDealCommand(fixture.User.Id, fixture.Bike.Id, null, 0),
                null,
                null));
        Assert.Equal("invalid_period", exception.Code);

        var tooLong = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreateAsync(
                new CreateRentalDealCommand(fixture.User.Id, fixture.Bike.Id, null, 366),
                null,
                null));
        Assert.Equal("invalid_period", tooLong.Code);
    }

    [Fact]
    public async Task RefreshAsync_OnConfirmedPayment_KeepsContractDraftForReview()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();
        fixture.TBank.State = new TBankPaymentState("payment-1", "CONFIRMED", true, false);

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Equal(0, fixture.Documents.SubmitCalls);
        Assert.Equal(DocumentStatus.Draft, rental.ContractDocument.Status);
        Assert.Equal("draft", result!.DocumentStatus);
    }

    [Fact]
    public async Task ConfirmPaymentAsync_MarksPaidWithoutSubmittingContract()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();

        var result = await fixture.Service.ConfirmPaymentAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Equal(0, fixture.Documents.SubmitCalls);
        Assert.Equal(DocumentStatus.Draft, rental.ContractDocument.Status);
        Assert.Equal("draft", result!.DocumentStatus);
    }

    [Fact]
    public async Task GetAndConfirmByPaymentId_ResolveDealByAcquiringOrderId()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();

        var found = await fixture.Service.GetByPaymentIdAsync(payment.Id);
        Assert.NotNull(found);
        Assert.Equal(rental.Id, found!.Id);
        Assert.Equal("pending", found.PaymentStatus);

        var confirmed = await fixture.Service.ConfirmPaymentByPaymentIdAsync(payment.Id);
        Assert.NotNull(confirmed);
        Assert.Equal("succeeded", confirmed!.PaymentStatus);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.PaidAt);
    }

    [Fact]
    public async Task SubmitContractAsync_AfterPayment_SubmitsDraft()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();
        payment.Status = PaymentStatus.Succeeded;
        payment.PaidAt = Now;

        var result = await fixture.Service.SubmitContractAsync(
            rental.Id,
            "127.0.0.1",
            "unit-test");

        Assert.NotNull(result);
        Assert.Equal(1, fixture.Documents.SubmitCalls);
        Assert.Equal(DocumentStatus.Pending, rental.ContractDocument.Status);
        Assert.Equal("pending", result!.DocumentStatus);
    }

    [Fact]
    public async Task SubmitContractAsync_RejectsUnpaidDeal()
    {
        var fixture = new Fixture();
        var (rental, _) = fixture.AddPendingDeal();

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.SubmitContractAsync(rental.Id, null, null));

        Assert.Equal("payment_not_succeeded", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(0, fixture.Documents.SubmitCalls);
        Assert.Equal(DocumentStatus.Draft, rental.ContractDocument.Status);
    }

    [Fact]
    public async Task ReplaceContractAsync_ReplacesDraftContent()
    {
        var fixture = new Fixture();
        var (rental, _) = fixture.AddPendingDeal();
        var content = new byte[] { 9, 8, 7 };

        var result = await fixture.Service.ReplaceContractAsync(rental.Id, content);

        Assert.NotNull(result);
        Assert.Equal(1, fixture.Documents.ReplaceCalls);
        Assert.Equal(content, fixture.Documents.LastReplacedContent);
    }

    [Fact]
    public async Task ReplaceContractAsync_RejectsSubmittedContract()
    {
        var fixture = new Fixture();
        var (rental, _) = fixture.AddPendingDeal();
        rental.ContractDocument.Status = DocumentStatus.Pending;

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.ReplaceContractAsync(rental.Id, [1]));

        Assert.Equal("contract_already_submitted", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(0, fixture.Documents.ReplaceCalls);
    }

    [Fact]
    public async Task RefreshAsync_OnFailedPayment_ReleasesBike()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);

        await fixture.Service.RefreshAsync(rental.Id);

        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(RentalStatus.Cancelled, rental.Status);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Equal(0, fixture.Documents.SubmitCalls);
    }

    [Fact]
    public async Task CancelAsync_ReleasesBikeAndFailsPayment()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();

        var result = await fixture.Service.CancelAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(RentalStatus.Cancelled, rental.Status);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
    }

    [Fact]
    public async Task CancelAsync_RejectsAlreadyPaidDeal()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();
        fixture.TBank.State = new TBankPaymentState("payment-1", "CONFIRMED", true, false);

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CancelAsync(rental.Id));

        Assert.Equal("payment_already_succeeded", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
    }

    [Fact]
    public async Task CancelAsync_ProceedsWhenProviderReportsFailure()
    {
        var fixture = new Fixture();
        var (rental, payment) = fixture.AddPendingDeal();
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);

        var result = await fixture.Service.CancelAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(RentalStatus.Cancelled, rental.Status);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
    }

    [Fact]
    public void TBankToken_IsOrderIndependentAndStable()
    {
        var first = TBankToken.Compute(
            new Dictionary<string, object?>
            {
                ["Amount"] = 1000,
                ["OrderId"] = "42",
                ["TerminalKey"] = "T"
            },
            "P");

        var second = TBankToken.Compute(
            new Dictionary<string, object?>
            {
                ["TerminalKey"] = "T",
                ["OrderId"] = "42",
                ["Amount"] = 1000
            },
            "P");

        Assert.Equal(first, second);
        Assert.Equal("980f366573bb670e21021482bdd89c50a6a1df33721a8195d118b210219731ca", first);
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            User = new User
            {
                Id = Guid.NewGuid(),
                Phone = "+79990000000",
                FirstName = "Иван",
                LastName = "Иванов",
                Status = UserStatus.Active,
                CreatedAt = Now,
                UpdatedAt = Now
            };

            Bike = new Bike
            {
                Id = Guid.NewGuid(),
                Name = "Elberg A-900",
                InventoryNo = "INV-001",
                DailyPriceKop = 50_000,
                DepositKop = 500_000,
                Status = BikeStatus.Available,
                CreatedAt = Now
            };

            Rentals.Users.Add(User);
            Rentals.Bikes.Add(Bike);

            Service = new RentalDealService(
                Rentals,
                Batteries,
                Documents,
                Passports,
                ContractGenerator,
                new FakeQrCodeGenerator(),
                TBank,
                new RentalsOptions
                {
                    SettlementRequisites = "Р/с 40817810000000000000, Т-Банк"
                },
                new FixedTimeProvider(Now));
        }

        public User User { get; }
        public Bike Bike { get; }
        public FakeRentalRepository Rentals { get; } = new();
        public FakeBatteryRepository Batteries { get; } = new();
        public FakeDocumentSigningService Documents { get; } = new();
        public FakePassportDataService Passports { get; } = new();
        public FakeContractGenerator ContractGenerator { get; } = new();
        public FakeTBankClient TBank { get; } = new();
        public RentalDealService Service { get; }

        public Battery AddBattery(
            string brand,
            string name,
            string compatibleModels,
            int dailyPriceKop,
            int valueKop,
            int lossPenaltyKop = 0)
        {
            var battery = new Battery
            {
                Id = Guid.NewGuid(),
                Brand = brand,
                Name = name,
                CompatibleModels = compatibleModels,
                DailyPriceKop = dailyPriceKop,
                ValueKop = valueKop,
                LossPenaltyKop = lossPenaltyKop,
                IsActive = true,
                CreatedAt = Now
            };

            Batteries.Batteries.Add(battery);
            return battery;
        }

        public (Rental Rental, Payment Payment) AddPendingDeal()
        {
            var document = Documents.AddDraft(User, "contract.pdf");
            var rental = new Rental
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                BikeId = Bike.Id,
                ContractDocumentId = document.Id,
                ContractDocument = document,
                DailyPriceKop = Bike.DailyPriceKop,
                DepositKop = Bike.DepositKop,
                StartedAt = Now,
                Status = RentalStatus.Active,
                User = User,
                Bike = Bike
            };

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                RentalId = rental.Id,
                Kind = PaymentKind.Daily,
                PeriodStart = new DateOnly(2026, 12, 7),
                PeriodEnd = new DateOnly(2026, 12, 13),
                AmountKop = 350_000,
                Status = PaymentStatus.Pending,
                ProviderTxId = "payment-1",
                PaymentUrl = "https://pay.tbank.test/1",
                CreatedAt = Now
            };

            Bike.Status = BikeStatus.Rented;
            Rentals.Rentals.Add(rental);
            Rentals.Payments.Add(payment);

            return (rental, payment);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeBatteryRepository : IBatteryRepository
    {
        public List<Battery> Batteries { get; } = [];

        public Task<IReadOnlyList<Battery>> GetAllAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Battery>>(Batteries.ToList());

        public Task<IReadOnlyList<Battery>> GetActiveAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Battery>>(
                Batteries.Where(battery => battery.IsActive).ToList());

        public Task<Battery?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Batteries.FirstOrDefault(battery => battery.Id == id));

        public Task<Battery?> GetByIdForUpdateAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Batteries.FirstOrDefault(battery => battery.Id == id));

        public Task<IReadOnlyList<Battery>> GetByIdsAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Battery>>(
                Batteries.Where(battery => ids.Contains(battery.Id)).ToList());

        public Task AddAsync(Battery battery, CancellationToken cancellationToken = default)
        {
            Batteries.Add(battery);
            return Task.CompletedTask;
        }

        public void Remove(Battery battery) => Batteries.Remove(battery);

        public Task<bool> HasRentalsAsync(
            Guid batteryId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeRentalRepository : IRentalRepository
    {
        public List<User> Users { get; } = [];
        public List<Bike> Bikes { get; } = [];
        public List<Rental> Rentals { get; } = [];
        public List<Payment> Payments { get; } = [];

        public Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(user => user.Id == userId));

        public Task<Bike?> GetBikeAsync(Guid bikeId, CancellationToken cancellationToken = default)
            => Task.FromResult(Bikes.FirstOrDefault(bike => bike.Id == bikeId));

        public Task<bool> HasActiveRentalForBikeAsync(
            Guid bikeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Rentals.Any(rental =>
                rental.BikeId == bikeId && rental.Status == RentalStatus.Active));

        public Task AddRentalAsync(
            Rental rental,
            CancellationToken cancellationToken = default)
        {
            Rentals.Add(rental);
            return Task.CompletedTask;
        }

        public Task AddPaymentAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
        {
            Payments.Add(payment);
            return Task.CompletedTask;
        }

        public Task<Rental?> GetRentalAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            var rental = Rentals.FirstOrDefault(item => item.Id == id);
            if (rental is not null)
            {
                rental.User = Users.FirstOrDefault(user => user.Id == rental.UserId) ?? rental.User;
                rental.Bike = Bikes.FirstOrDefault(bike => bike.Id == rental.BikeId) ?? rental.Bike;
            }

            return Task.FromResult(rental);
        }

        public Task<IReadOnlyList<Rental>> GetRentalsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Rental>>(Rentals);

        public Task<IReadOnlyList<Rental>> GetRentalsForUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Rental>>(
                Rentals.Where(rental => rental.UserId == userId).ToList());

        public Task<Payment?> GetPaymentAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Payments.FirstOrDefault(payment => payment.Id == paymentId));

        public Task<Payment?> GetLatestPaymentAsync(
            Guid rentalId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Payments
                .Where(payment => payment.RentalId == rentalId)
                .OrderByDescending(payment => payment.CreatedAt)
                .FirstOrDefault());

        public Task<IReadOnlyList<Guid>> GetRentalsWithPendingPaymentsAsync(
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>(Payments
                .Where(payment =>
                    payment.Status == PaymentStatus.Pending &&
                    payment.ProviderTxId != null)
                .Select(payment => payment.RentalId)
                .Distinct()
                .Take(limit)
                .ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeDocumentSigningService : IDocumentSigningService
    {
        public List<SignableDocument> Drafts { get; } = [];
        public byte[]? LastContent { get; private set; }
        public byte[]? LastReplacedContent { get; private set; }
        public int ReplaceCalls { get; private set; }
        public int SubmitCalls { get; private set; }

        public SignableDocument AddDraft(User user, string fileName)
        {
            var document = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                User = user,
                Kind = DocumentKind.RentalContract,
                FileKey = fileName,
                ContentHash = new string('a', 64),
                Provider = "podpislon",
                Status = DocumentStatus.Draft,
                CreatedAt = Now
            };

            Drafts.Add(document);
            return document;
        }

        public Task<IReadOnlyList<UserOption>> SearchUsersAsync(
            string? search,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<UserOption>>([]);

        public Task<SignableDocumentView?> CreateAsync(
            CreateSignableDocumentCommand command,
            CancellationToken cancellationToken = default)
            => Task.FromResult<SignableDocumentView?>(null);

        public Task<SignableDocumentView?> CreateDraftAsync(
            CreateDraftSignableDocumentCommand command,
            CancellationToken cancellationToken = default)
        {
            LastContent = command.Content;
            var document = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = command.UserId,
                Kind = command.Kind,
                FileKey = command.FileName,
                ContentHash = new string('a', 64),
                Provider = "podpislon",
                Status = DocumentStatus.Draft,
                CreatedAt = Now
            };

            Drafts.Add(document);
            return Task.FromResult<SignableDocumentView?>(
                new SignableDocumentView(document, null, false));
        }

        public Task<SignableDocumentView?> ReplaceDraftAsync(
            Guid documentId,
            byte[] content,
            CancellationToken cancellationToken = default)
        {
            ReplaceCalls++;
            LastReplacedContent = content;
            var document = Drafts.First(item => item.Id == documentId);
            document.ContentHash = new string('b', 64);
            return Task.FromResult<SignableDocumentView?>(
                new SignableDocumentView(document, document.User, false));
        }

        public Task<SignableDocumentView?> SubmitAsync(
            Guid documentId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            SubmitCalls++;
            var document = Drafts.First(item => item.Id == documentId);
            document.Status = DocumentStatus.Pending;
            document.ExternalDocId = "external-1";
            return Task.FromResult<SignableDocumentView?>(
                new SignableDocumentView(document, null, false));
        }

        public Task<bool> DeleteDraftAsync(
            Guid documentId,
            CancellationToken cancellationToken = default)
        {
            var document = Drafts.FirstOrDefault(item => item.Id == documentId);
            return Task.FromResult(document is not null && Drafts.Remove(document));
        }

        public Task<IReadOnlyList<SignableDocumentView>> GetVisibleAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignableDocumentView>>([]);

        public Task<IReadOnlyList<SignableDocumentView>> GetHiddenAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignableDocumentView>>([]);

        public Task<SignableDocumentView?> RefreshAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult<SignableDocumentView?>(null);

        public Task<DocumentFileContent?> OpenFileAsync(
            Guid id,
            bool signed,
            CancellationToken cancellationToken = default)
            => Task.FromResult<DocumentFileContent?>(null);
    }

    private sealed class FakeContractGenerator : IContractDocumentGenerator
    {
        public ContractDocumentData? LastData { get; private set; }

        public Task<byte[]> RenderAsync(
            ContractDocumentData data,
            CancellationToken cancellationToken = default)
        {
            LastData = data;
            return Task.FromResult<byte[]>([1, 2, 3]);
        }
    }

    private sealed class FakePassportDataService : IPassportDataService
    {
        public PassportData? Data { get; set; }

        public Task<PassportProfile?> GetAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<PassportProfile?>(null);

        public Task<PassportProfile?> SaveAsync(
            Guid userId,
            PassportDataInput input,
            CancellationToken cancellationToken = default)
            => Task.FromResult<PassportProfile?>(null);

        public Task<PassportData?> GetPassportDataAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Data);
    }

    private sealed class FakeQrCodeGenerator : IQrCodeGenerator
    {
        public string CreatePngDataUrl(string content) => "data:image/png;base64,AAA";
    }

    private sealed class FakeTBankClient : ITBankClient
    {
        public int InitCalls { get; private set; }
        public int LastAmountKop { get; private set; }
        public TBankPaymentState? State { get; set; }

        public Task<TBankPaymentSession> InitAsync(
            TBankInitRequest request,
            CancellationToken cancellationToken = default)
        {
            InitCalls++;
            LastAmountKop = request.AmountKop;
            return Task.FromResult(new TBankPaymentSession(
                $"payment-{InitCalls}",
                "https://pay.tbank.test/1",
                "NEW"));
        }

        public Task<TBankPaymentState?> GetStateAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(State);
    }
}
