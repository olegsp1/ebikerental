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
    public async Task CreateAsync_SendsDocumentsForSigningWithoutCreatingPayment()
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
        Assert.Equal(new DateOnly(2026, 12, 10), result.RentalPeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 23), result.RentalPeriodEnd);
        Assert.Equal("active", result.Status);
        Assert.Equal(Guid.Empty, result.PaymentId);
        Assert.Equal("missing", result.PaymentStatus);
        Assert.Null(result.PaymentUrl);
        Assert.Null(result.QrCodeDataUrl);
        Assert.Null(result.CardMask);
        Assert.False(result.CardLinked);
        Assert.Null(result.NextPaymentDue);
        Assert.Equal("pending", result.DocumentStatus);
        Assert.Equal("pending", result.HandoverDocumentStatus);
        Assert.False(result.DocumentSigned);
        Assert.False(result.HandoverDocumentSigned);

        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Empty(fixture.Rentals.Payments);
        Assert.Equal(0, fixture.TBank.InitCalls);
        Assert.Equal(0, fixture.TBank.ChargeCalls);

        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(500_000, rental.DepositKop);
        Assert.Equal(50_000, rental.DailyPriceKop);
        Assert.Equal(new DateOnly(2026, 12, 10), rental.StartDate);
        Assert.Equal(14, rental.TermDays);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(rental.ContractDocumentId, fixture.Documents.Documents[0].Id);
        var handover = Assert.Single(rental.Acts);
        Assert.Equal(ActType.Handover, handover.ActType);
        Assert.Equal(fixture.Documents.Documents[1].Id, handover.DocumentId);

        Assert.Equal(2, fixture.Documents.Documents.Count);
        Assert.Equal(2, fixture.Documents.SubmitCalls);
        Assert.Equal(DocumentKind.RentalContract, fixture.Documents.Documents[0].Kind);
        Assert.Equal(DocumentKind.HandoverAct, fixture.Documents.Documents[1].Kind);
        Assert.All(
            fixture.Documents.Documents,
            document => Assert.Equal(DocumentStatus.Pending, document.Status));
        Assert.Contains(
            "handover-act-",
            fixture.Documents.CreatedFileNames[1],
            StringComparison.Ordinal);

        Assert.Equal(["framework", "handover"], fixture.ContractGenerator.Calls);
        var data = fixture.ContractGenerator.LastData!;
        Assert.Equal(700_000, data.TotalKop);
        Assert.StartsWith("ДП-", data.ContractNumber);
        Assert.EndsWith("/АП", data.HandoverActNumber);
        Assert.EndsWith("/АС", data.ReturnActNumber);
        Assert.Null(data.Return);
    }

    [Fact]
    public async Task CreateAsync_WhenFrameworkContractAlreadySigned_SendsOnlyHandoverAct()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var firstData = fixture.ContractGenerator.LastData!;
        var firstRental = Assert.Single(fixture.Rentals.Rentals);
        firstRental.ContractDocument.Status = DocumentStatus.Signed;
        firstRental.ContractDocument.SignedAt = Now;
        firstRental.Status = RentalStatus.Finished;
        fixture.Bike.Status = BikeStatus.Available;
        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 20),
                Days: 3),
            null,
            null);

        Assert.NotNull(result);
        var secondRental = fixture.Rentals.Rentals[1];
        Assert.Equal(firstRental.ContractDocumentId, secondRental.ContractDocumentId);
        Assert.Equal(DocumentStatus.Signed, secondRental.ContractDocument.Status);
        Assert.Equal("signed", result!.DocumentStatus);
        Assert.True(result.DocumentSigned);
        Assert.Equal("pending", result.HandoverDocumentStatus);
        Assert.False(result.HandoverDocumentSigned);
        Assert.Equal("missing", result.PaymentStatus);
        Assert.Equal(["framework", "handover", "handover"], fixture.ContractGenerator.Calls);
        Assert.Equal(3, fixture.Documents.Documents.Count);
        Assert.Equal(3, fixture.Documents.SubmitCalls);
        Assert.DoesNotContain(
            fixture.Documents.CreatedFileNames.Skip(2),
            name => name.StartsWith("framework-contract-", StringComparison.Ordinal));
        Assert.Contains(
            "handover-act-",
            fixture.Documents.CreatedFileNames[2],
            StringComparison.Ordinal);

        var secondData = fixture.ContractGenerator.LastData!;
        Assert.Equal(firstData.ContractNumber, secondData.ContractNumber);
        Assert.Equal(firstData.ContractDate, secondData.ContractDate);
        Assert.NotEqual(firstData.HandoverActNumber, secondData.HandoverActNumber);
        Assert.NotEqual(firstData.ReturnActNumber, secondData.ReturnActNumber);

        var handover = Assert.Single(secondRental.Acts, act => act.ActType == ActType.Handover);
        handover.Document!.Status = DocumentStatus.Signed;
        handover.Document.SignedAt = Now;
        var refreshed = await fixture.Service.RefreshAsync(secondRental.Id);

        Assert.NotNull(refreshed);
        Assert.Equal("pending", refreshed!.PaymentStatus);
        Assert.Equal(1, fixture.TBank.InitCalls);
        Assert.Single(fixture.Rentals.Payments);
    }

    [Fact]
    public async Task FinishAsync_OnRepeatRental_ReferencesOriginalFrameworkContract()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(
            startDate: new DateOnly(2026, 12, 7),
            days: 1);
        var firstData = fixture.ContractGenerator.LastData!;
        var firstRental = Assert.Single(fixture.Rentals.Rentals);
        firstRental.ContractDocument.Status = DocumentStatus.Signed;
        firstRental.ContractDocument.SignedAt = Now;
        firstRental.Status = RentalStatus.Finished;
        fixture.Bike.Status = BikeStatus.Available;

        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        var second = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 20),
                Days: 3),
            null,
            null);

        Assert.NotNull(second);
        var secondRental = fixture.Rentals.Rentals[1];
        var handoverData = fixture.ContractGenerator.LastData!;
        Assert.Equal(firstData.ContractNumber, handoverData.ContractNumber);
        Assert.Equal(firstData.ContractDate, handoverData.ContractDate);

        var finished = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                secondRental.Id,
                new DateOnly(2026, 12, 20),
                new TimeOnly(12, 0),
                "Без повреждений",
                "Нет"),
            null,
            null);

        Assert.NotNull(finished);
        var returnData = fixture.ContractGenerator.LastData!;
        Assert.Equal("return", fixture.ContractGenerator.Calls[^1]);
        Assert.Equal(firstData.ContractNumber, returnData.ContractNumber);
        Assert.Equal(firstData.ContractDate, returnData.ContractDate);
        Assert.NotEqual(firstData.ReturnActNumber, returnData.ReturnActNumber);
        Assert.NotEqual(firstData.HandoverActNumber, handoverData.HandoverActNumber);
    }

    [Fact]
    public async Task CreateAsync_WhenPreviousFrameworkContractIsNotSigned_CreatesNewContract()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var firstRental = Assert.Single(fixture.Rentals.Rentals);
        firstRental.Status = RentalStatus.Finished;
        fixture.Bike.Status = BikeStatus.Available;

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 20),
                Days: 3),
            null,
            null);

        Assert.NotNull(result);
        var secondRental = fixture.Rentals.Rentals[1];
        Assert.NotEqual(firstRental.ContractDocumentId, secondRental.ContractDocumentId);
        Assert.Equal(DocumentStatus.Pending, secondRental.ContractDocument.Status);
        Assert.Equal("pending", result!.DocumentStatus);
        Assert.Equal(["framework", "handover", "framework", "handover"], fixture.ContractGenerator.Calls);
        Assert.Equal(4, fixture.Documents.Documents.Count);
        Assert.Equal(4, fixture.Documents.SubmitCalls);
    }

    [Fact]
    public async Task CreateAsync_UsesBusinessDateNearUtcMidnight()
    {
        // 21:30 UTC on Dec 24 is already 00:30 on Dec 25 in Moscow (UTC+3).
        var fixture = new Fixture(new DateTimeOffset(2026, 12, 24, 21, 30, 0, TimeSpan.Zero));

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                StartDate: null,
                Days: 1),
            null,
            null);

        Assert.NotNull(result);
        Assert.Equal(new DateOnly(2026, 12, 25), result!.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 25), result.RentalPeriodStart);
        var data = fixture.ContractGenerator.LastData!;
        Assert.Equal(new DateOnly(2026, 12, 25), data.ContractDate);
        Assert.Contains("ДП-20261225-", data.ContractNumber, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateAsync_UsesDailyPriceIgnoringDiscountAndSnapshotsBatteries()
    {
        var fixture = new Fixture();
        fixture.Bike.DailyPriceWithoutDiscountKop = 70_000;
        var first = fixture.AddBattery(
            "Elvira",
            "48V 12Ah",
            "Elvira City 26",
            dailyPriceKop: 10_000,
            valueKop: 1_500_000,
            lossPenaltyKop: 2_000_000,
            number: "AB-001",
            type: "Li-ion");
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
        Assert.Equal(225_000, result!.AmountKop);
        Assert.Equal(25_000, result.BatteriesDailyPriceKop);
        Assert.Equal(2, result.Batteries.Count);
        Assert.Equal(0, fixture.TBank.InitCalls);

        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal(50_000, rental.DailyPriceKop);
        Assert.Equal(2, rental.Batteries.Count);
        var snapshot = Assert.Single(rental.Batteries, item => item.BatteryId == first.Id);
        Assert.Equal("Elvira", snapshot.Brand);
        Assert.Equal("48V 12Ah", snapshot.Name);
        Assert.Equal("AB-001", snapshot.Number);
        Assert.Equal("Li-ion", snapshot.Type);
        Assert.Equal("Elvira City 26", snapshot.CompatibleModels);
        Assert.Equal(10_000, snapshot.DailyPriceKop);
        Assert.Equal(1_500_000, snapshot.ValueKop);
        Assert.Equal(2_000_000, snapshot.LossPenaltyKop);

        var data = fixture.ContractGenerator.LastData!;
        Assert.Equal(225_000, data.TotalKop);
        Assert.Equal(2, data.Batteries.Count);
        Assert.Contains(
            data.Batteries,
            item => item.Number == "AB-001" && item.Type == "Li-ion");
        Assert.Contains(data.Batteries, item => item.CompatibleModels == "Elvira City 26");
        Assert.Contains(data.Batteries, item => item.LossPenaltyKop == 2_500_000);
    }

    [Fact]
    public async Task CreateAsync_FillsPassportBikeAndChargerFieldsIntoDocumentData()
    {
        var fixture = new Fixture();
        fixture.Passports.Data = new PassportData(
            "1234",
            "567890",
            "ОВД района",
            new DateOnly(2015, 3, 1),
            "770-001",
            "г. Чебоксары, ул. Ленина, д. 1",
            "г. Чебоксары, ул. Мира, д. 2");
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

        var data = fixture.ContractGenerator.LastData!;
        Assert.Equal("1234", data.PassportSeries);
        Assert.Equal("567890", data.PassportNumber);
        Assert.Equal("ОВД района", data.PassportIssuedBy);
        Assert.Equal(new DateOnly(2015, 3, 1), data.PassportIssueDate);
        Assert.Equal("г. Чебоксары, ул. Ленина, д. 1", data.PassportRegistration);
        Assert.Equal("г. Чебоксары, ул. Мира, д. 2", data.CustomerActualAddress);
        Assert.Equal("Elvira 54.6V 2A", data.Charger);
        Assert.Equal(150_000, data.ChargerValueKop);
        Assert.Equal(2_000_000, data.BikeValueKop);
        Assert.Equal(1_500_000, data.BikeLossPenaltyKop);
        Assert.NotEqual(fixture.Bike.DepositKop, data.BikeValueKop);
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
        Assert.Empty(fixture.Documents.Documents);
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
        Assert.Empty(fixture.Documents.Documents);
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
    public async Task CreateAsync_UnderageRental_StagesContractAndHandoverUntilConsentSigned()
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2010, 6, 1);

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 14,
                PaymentMethodType: PaymentMethodType.Card,
                ParentFullName: "Петров Пётр Петрович",
                ParentPhone: "8 999 111-22-33"),
            "127.0.0.1",
            "unit-test");

        Assert.NotNull(result);
        Assert.Equal("pending", result!.ParentalConsentStatus);
        Assert.False(result.ParentalConsentSigned);
        Assert.True(result.ParentalConsentRequired);
        Assert.Equal(new DateOnly(2028, 6, 1), result.ParentalConsentValidUntil);
        Assert.Equal("Петров Пётр Петрович", result.ParentFullName);
        Assert.Equal("draft", result.DocumentStatus);
        Assert.Equal("draft", result.HandoverDocumentStatus);
        Assert.Equal("missing", result.PaymentStatus);
        Assert.Equal(["framework", "handover", "consent"], fixture.ContractGenerator.Calls);
        Assert.Equal(1, fixture.Documents.SubmitCalls);
        Assert.Equal(0, fixture.TBank.InitCalls);
        Assert.Empty(fixture.Rentals.Payments);

        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal("Петров Пётр Петрович", rental.ParentFullName);
        Assert.Equal("+79991112233", rental.ParentPhone);
        Assert.Equal(new DateOnly(2028, 6, 1), rental.ParentalConsentValidUntil);
        var consent = Assert.Single(
            fixture.Documents.Documents,
            document => document.Kind == DocumentKind.ParentalConsent);
        Assert.Equal(DocumentStatus.Pending, consent.Status);
        Assert.Equal("Петров Пётр Петрович", consent.SignerFullName);
        Assert.Equal("+79991112233", consent.SignerPhone);
        Assert.Equal(consent.Id, rental.ParentalConsentDocumentId);
        Assert.Equal(consent.Id, result.ParentalConsentDocumentId);
        Assert.All(
            fixture.Documents.Documents.Where(document =>
                document.Kind != DocumentKind.ParentalConsent),
            document => Assert.Equal(DocumentStatus.Draft, document.Status));

        var data = fixture.ContractGenerator.LastData!;
        Assert.NotNull(data.ParentalConsent);
        Assert.StartsWith("СОГ-20261207-", data.ParentalConsent!.Number, StringComparison.Ordinal);
        Assert.Equal(new DateOnly(2026, 12, 7), data.ParentalConsent.Date);
        Assert.Equal("Петров Пётр Петрович", data.ParentalConsent.ParentFullName);
        Assert.Equal("+79991112233", data.ParentalConsent.ParentPhone);
        Assert.Equal(new DateOnly(2028, 6, 1), data.ParentalConsent.ValidUntil);

        // The poller resolves the pending consent and submits the staged documents.
        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;
        var refreshResult = await fixture.Service.RefreshPendingAsync();

        Assert.Equal(1, refreshResult.Checked);
        Assert.Equal(3, fixture.Documents.SubmitCalls);
        fixture.Documents.StatusAfterRefresh = null;
        var afterConsent = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(afterConsent);
        Assert.True(afterConsent!.ParentalConsentSigned);
        Assert.Equal("pending", afterConsent.DocumentStatus);
        Assert.Equal("pending", afterConsent.HandoverDocumentStatus);
        Assert.Equal("missing", afterConsent.PaymentStatus);
        Assert.Empty(fixture.Rentals.Payments);
        Assert.Equal(0, fixture.TBank.InitCalls);
        Assert.Equal(
            [
                fixture.Documents.Documents.First(document =>
                    document.Kind == DocumentKind.ParentalConsent).FileKey,
                fixture.Documents.Documents.First(document =>
                    document.Kind == DocumentKind.RentalContract).FileKey,
                fixture.Documents.Documents.First(document =>
                    document.Kind == DocumentKind.HandoverAct).FileKey
            ],
            fixture.Documents.SubmittedFileNames);

        // Once the renter signs both documents, the initial payment is created.
        rental.ContractDocument.Status = DocumentStatus.Signed;
        var handover = Assert.Single(rental.Acts, act => act.ActType == ActType.Handover);
        handover.Document!.Status = DocumentStatus.Signed;
        var withPayment = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(withPayment);
        Assert.Equal("pending", withPayment!.PaymentStatus);
        Assert.Equal(1, fixture.TBank.InitCalls);
        Assert.Single(fixture.Rentals.Payments);
    }

    [Fact]
    public async Task CreateAsync_UnderageRental_ValidatesParentData()
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2010, 6, 1);

        async Task<string> ExpectErrorAsync(string? name, string? phone)
        {
            var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
                fixture.Service.CreateAsync(
                    new CreateRentalDealCommand(
                        fixture.User.Id,
                        fixture.Bike.Id,
                        null,
                        1,
                        ParentFullName: name,
                        ParentPhone: phone),
                    null,
                    null));
            return exception.Code;
        }

        Assert.Equal("parent_full_name_required", await ExpectErrorAsync(null, "+79991112233"));
        Assert.Equal("parent_full_name_required", await ExpectErrorAsync("   ", "+79991112233"));
        Assert.Equal("invalid_parent_full_name", await ExpectErrorAsync("Иванов", "+79991112233"));
        Assert.Equal(
            "parent_full_name_too_long",
            await ExpectErrorAsync(new string('А', 256), "+79991112233"));
        Assert.Equal("invalid_parent_phone", await ExpectErrorAsync("Петров Пётр", null));
        Assert.Equal("invalid_parent_phone", await ExpectErrorAsync("Петров Пётр", "12345"));

        Assert.Empty(fixture.Rentals.Rentals);
        Assert.Empty(fixture.Documents.Documents);
        Assert.Empty(fixture.ContractGenerator.Calls);
    }

    [Fact]
    public async Task CreateAsync_TreatsRenterAsAdultOnEighteenthBirthdayAndWithoutBirthDate()
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2008, 12, 7);

        var adult = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(fixture.User.Id, fixture.Bike.Id, null, 1),
            null,
            null);

        Assert.NotNull(adult);
        Assert.False(adult!.ParentalConsentRequired);
        Assert.Null(adult.ParentalConsentDocumentId);
        Assert.Equal(["framework", "handover"], fixture.ContractGenerator.Calls);
        Assert.Null(fixture.ContractGenerator.LastData!.ParentalConsent);
        Assert.Equal(2, fixture.Documents.SubmitCalls);

        var noBirthDateFixture = new Fixture();
        var noBirthDate = await noBirthDateFixture.Service.CreateAsync(
            new CreateRentalDealCommand(noBirthDateFixture.User.Id, noBirthDateFixture.Bike.Id, null, 1),
            null,
            null);

        Assert.NotNull(noBirthDate);
        Assert.False(noBirthDate!.ParentalConsentRequired);
        Assert.Equal(["framework", "handover"], noBirthDateFixture.ContractGenerator.Calls);
    }

    [Fact]
    public async Task CreateAsync_TreatsRenterAsMinorTheDayBeforeEighteenthBirthday()
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2008, 12, 8);

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreateAsync(
                new CreateRentalDealCommand(fixture.User.Id, fixture.Bike.Id, null, 1),
                null,
                null));

        Assert.Equal("parent_full_name_required", exception.Code);
        Assert.Empty(fixture.Rentals.Rentals);
    }

    [Fact]
    public async Task CreateAsync_UnderageRepeatRental_ReusesContractAndRequiresFreshConsent()
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2010, 6, 1);

        var first = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 7,
                ParentFullName: "Петров Пётр",
                ParentPhone: "+79991112233"),
            null,
            null);
        Assert.NotNull(first);
        var firstRental = Assert.Single(fixture.Rentals.Rentals);
        var firstConsent = Assert.Single(
            fixture.Documents.Documents,
            document => document.Kind == DocumentKind.ParentalConsent);
        firstConsent.Status = DocumentStatus.Signed;
        firstConsent.SignedAt = Now;
        firstRental.ContractDocument.Status = DocumentStatus.Signed;
        firstRental.ContractDocument.SignedAt = Now;
        var firstHandover = Assert.Single(firstRental.Acts, act => act.ActType == ActType.Handover);
        firstHandover.Document!.Status = DocumentStatus.Signed;
        firstHandover.Document.SignedAt = Now;
        firstRental.Status = RentalStatus.Finished;
        fixture.Bike.Status = BikeStatus.Available;
        var firstContractNumber = fixture.ContractGenerator.LastData!.ContractNumber;
        var firstContractDate = fixture.ContractGenerator.LastData!.ContractDate;
        var submitCallsBefore = fixture.Documents.SubmitCalls;

        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        var second = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 20),
                Days: 3,
                ParentFullName: "Сидоров Иван",
                ParentPhone: "8 916 555-44-33"),
            null,
            null);

        Assert.NotNull(second);
        var secondRental = fixture.Rentals.Rentals[1];
        Assert.Equal(firstRental.ContractDocumentId, secondRental.ContractDocumentId);
        Assert.True(second!.DocumentSigned);
        Assert.Equal("draft", second.HandoverDocumentStatus);
        Assert.Equal("pending", second.ParentalConsentStatus);
        Assert.False(second.ParentalConsentSigned);
        Assert.True(second.ParentalConsentRequired);
        Assert.NotEqual(firstConsent.Id, secondRental.ParentalConsentDocumentId);
        Assert.Equal("Сидоров Иван", secondRental.ParentFullName);
        Assert.Equal("+79165554433", secondRental.ParentPhone);
        Assert.Equal(submitCallsBefore + 1, fixture.Documents.SubmitCalls);

        var secondData = fixture.ContractGenerator.LastData!;
        Assert.Equal(firstContractNumber, secondData.ContractNumber);
        Assert.Equal(firstContractDate, secondData.ContractDate);
        Assert.NotNull(secondData.ParentalConsent);
        Assert.StartsWith(
            "СОГ-20261220-",
            secondData.ParentalConsent!.Number,
            StringComparison.Ordinal);
        Assert.Equal(new DateOnly(2026, 12, 20), secondData.ParentalConsent.Date);
        Assert.Equal("Сидоров Иван", secondData.ParentalConsent.ParentFullName);
        Assert.Equal("+79165554433", secondData.ParentalConsent.ParentPhone);
        Assert.Equal(secondRental.ParentFullName, secondData.ParentalConsent.ParentFullName);

        var secondConsent = Assert.Single(
            fixture.Documents.Documents,
            document => document.Id == secondRental.ParentalConsentDocumentId);
        secondConsent.Status = DocumentStatus.Signed;
        secondConsent.SignedAt = fixture.Clock.UtcNow;
        var refreshed = await fixture.Service.RefreshAsync(secondRental.Id);

        Assert.NotNull(refreshed);
        Assert.True(refreshed!.ParentalConsentSigned);
        Assert.Equal("signed", refreshed.DocumentStatus);
        Assert.Equal("pending", refreshed.HandoverDocumentStatus);
        Assert.Equal(submitCallsBefore + 2, fixture.Documents.SubmitCalls);
        Assert.Equal("missing", refreshed.PaymentStatus);
    }

    [Theory]
    [InlineData(DocumentStatus.Pending)]
    [InlineData(DocumentStatus.Cancelled)]
    [InlineData(DocumentStatus.Expired)]
    public async Task ParentalConsentBlocking_BlocksPaymentRetryRenewalAndFinishUntilConsentSigned(
        DocumentStatus consentStatus)
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2010, 6, 1);
        var created = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                StartDate: null,
                Days: 1,
                PaymentMethodType: PaymentMethodType.Card,
                ParentFullName: "Петров Пётр",
                ParentPhone: "+79991112233"),
            null,
            null);
        Assert.NotNull(created);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        rental.ContractDocument.Status = DocumentStatus.Signed;
        rental.ContractDocument.SignedAt = Now;
        var handover = Assert.Single(rental.Acts, act => act.ActType == ActType.Handover);
        handover.Document!.Status = DocumentStatus.Signed;
        handover.Document.SignedAt = Now;
        var consent = Assert.Single(
            fixture.Documents.Documents,
            document => document.Kind == DocumentKind.ParentalConsent);
        consent.Status = consentStatus;
        consent.SignedAt = null;

        var refreshed = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(refreshed);
        Assert.False(refreshed!.ParentalConsentSigned);
        Assert.Equal("missing", refreshed.PaymentStatus);
        Assert.Empty(fixture.Rentals.Payments);
        Assert.Equal(0, fixture.TBank.InitCalls);

        var retry = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.RetryPaymentAsync(rental.Id, fixture.User.Id));
        Assert.Equal("parental_consent_required", retry.Code);
        Assert.Equal(409, retry.StatusCode);

        var finish = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(12, 0),
                    "Без повреждений",
                    "Нет"),
                null,
                null));
        Assert.Equal("parental_consent_required", finish.Code);
        Assert.Equal(409, finish.StatusCode);

        rental.NextPaymentDue = new DateOnly(2026, 12, 7);
        await fixture.Service.ProcessDueRenewalsAsync();
        Assert.Equal(0, fixture.TBank.InitCalls);
        Assert.Equal(0, fixture.TBank.ChargeCalls);
        Assert.Empty(fixture.Rentals.Payments);
    }

    [Fact]
    public async Task RefreshAsync_AfterRenterTurns18_SubmitsStagedDocumentsWithoutConsent()
    {
        var fixture = new Fixture();
        fixture.User.BirthDate = new DateOnly(2010, 6, 1);
        var created = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                StartDate: new DateOnly(2026, 12, 7),
                Days: 1,
                ParentFullName: "Петров Пётр",
                ParentPhone: "+79991112233"),
            null,
            null);
        Assert.NotNull(created);
        var rental = Assert.Single(fixture.Rentals.Rentals);

        fixture.Clock.UtcNow = new DateTimeOffset(2028, 6, 1, 10, 0, 0, TimeSpan.Zero);
        var refreshed = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(refreshed);
        Assert.False(refreshed!.ParentalConsentRequired);
        Assert.Equal("pending", refreshed.DocumentStatus);
        Assert.Equal("pending", refreshed.HandoverDocumentStatus);
        Assert.Equal(3, fixture.Documents.SubmitCalls);
    }

    [Fact]
    public async Task RefreshAsync_DoesNotCreatePaymentUntilBothPrimaryDocumentsSigned()
    {
        var fixture = new Fixture();
        var created = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 14,
                PaymentMethodType: PaymentMethodType.Card),
            null,
            null);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        rental.ContractDocument.Status = DocumentStatus.Signed;
        rental.ContractDocument.SignedAt = Now;

        var partial = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(partial);
        Assert.True(partial!.DocumentSigned);
        Assert.False(partial.HandoverDocumentSigned);
        Assert.Equal("missing", partial.PaymentStatus);
        Assert.Empty(fixture.Rentals.Payments);
        Assert.Equal(0, fixture.TBank.InitCalls);

        var handover = Assert.Single(rental.Acts);
        handover.Document!.Status = DocumentStatus.Signed;
        handover.Document.SignedAt = Now;

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal("pending", result!.PaymentStatus);
        Assert.Equal(1, fixture.TBank.InitCalls);
        var receipt = Assert.Single(fixture.Rentals.Payments);
        Assert.Equal(700_000, receipt.AmountKop);
        Assert.Equal(PaymentKind.Daily, receipt.Kind);
        Assert.Equal(new DateOnly(2026, 12, 10), receipt.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 23), receipt.PeriodEnd);
        Assert.Equal(PaymentStatus.Pending, receipt.Status);
        Assert.Equal("payment-1", receipt.ProviderTxId);
        Assert.Equal("https://pay.tbank.test/1", receipt.PaymentUrl);

        var request = Assert.Single(fixture.TBank.InitRequests);
        Assert.True(request.Recurrent);
        Assert.Equal(fixture.User.Id.ToString("N"), request.CustomerKey);
        Assert.Equal("1", request.OperationInitiatorType);
        Assert.Equal("https://pay.tbank.test/1", result.PaymentUrl);
        Assert.StartsWith("data:image/png", result.QrCodeDataUrl);
        Assert.Equal(Guid.Empty, created!.PaymentId);
    }

    [Fact]
    public async Task RefreshAsync_OnConfirmedInitialPayment_StoresRebillIdAndNextDue()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);

        await fixture.Service.RefreshAsync(rental.Id);
        Assert.Null(rental.NextPaymentDue);
        var payment = Assert.Single(fixture.Rentals.Payments);

        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: "rebill-1",
            CardMask: "2200 **** **** 1234",
            CardBrand: "Visa");

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(Now, payment.PaidAt);
        Assert.NotNull(payment.MethodId);
        Assert.Equal(new DateOnly(2026, 12, 24), rental.NextPaymentDue);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal("tbank", method.Provider);
        Assert.Equal("rebill-1", method.Token);
        Assert.Equal("2200 **** **** 1234", method.CardMask);
        Assert.Equal("Visa", method.CardBrand);
        Assert.True(method.IsDefault);
        Assert.Equal(method.Id, payment.MethodId);
        Assert.Equal("succeeded", result!.PaymentStatus);
        Assert.Equal("2200 **** **** 1234", result.CardMask);
        Assert.True(result.CardLinked);
        Assert.Equal(new DateOnly(2026, 12, 24), result.NextPaymentDue);
        Assert.Null(result.PaymentUrl);
        Assert.Null(result.QrCodeDataUrl);

        await fixture.Service.RefreshAsync(rental.Id);
        Assert.Single(fixture.Rentals.PaymentMethods);
    }

    [Fact]
    public async Task RefreshAsync_OnConfirmedInitialPayment_WithoutCardMaskMarksCardLinked()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);

        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);
        // Real T-Bank GetState returns RebillId but not Pan/CardType.
        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: "rebill-1");

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal("rebill-1", method.Token);
        Assert.Null(method.CardMask);
        Assert.True(result!.CardLinked);
        Assert.Null(result.CardMask);
        Assert.Equal(new DateOnly(2026, 12, 24), result.NextPaymentDue);

        var listed = Assert.Single(await fixture.Service.GetAllAsync());
        Assert.True(listed.CardLinked);
        Assert.Null(listed.CardMask);
    }

    [Fact]
    public async Task PaymentNotification_LinksCardFromAuthorizedNotification()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "payment-1",
                OrderId: payment.Id.ToString("N"),
                Status: "AUTHORIZED",
                Success: true,
                RebillId: "rebill-notification",
                Pan: "2200******1234",
                CardId: "card-1",
                CardType: "0"));

        Assert.True(handled);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal("rebill-notification", method.Token);
        Assert.Equal("2200******1234", method.CardMask);
        Assert.Equal(method.Id, payment.MethodId);

        var pendingView = Assert.Single(await fixture.Service.GetAllAsync());
        Assert.False(pendingView.CardLinked);

        handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "payment-1",
                OrderId: payment.Id.ToString("N"),
                Status: "CONFIRMED",
                Success: true));

        Assert.True(handled);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(new DateOnly(2026, 12, 24), rental.NextPaymentDue);
        var view = Assert.Single(await fixture.Service.GetAllAsync());
        Assert.True(view.CardLinked);
        Assert.Equal("2200******1234", view.CardMask);
        Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal(0, fixture.TBank.GetCardsCalls);
    }

    [Fact]
    public async Task PaymentNotification_ConfirmedRenewalExtendsRental()
    {
        var fixture = new Fixture();
        var (rental, _, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.ChargeResult = new TBankPaymentState(
            "payment-1",
            "PENDING",
            Confirmed: false,
            Failed: false);
        await fixture.Service.ProcessDueRenewalsAsync();
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Pending, renewal.Status);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "payment-1",
                OrderId: renewal.Id.ToString("N"),
                Status: "CONFIRMED",
                Success: true));

        Assert.True(handled);
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
        Assert.Equal(method.Id, renewal.MethodId);
        Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal(0, fixture.TBank.GetCardsCalls);
        var view = Assert.Single(await fixture.Service.GetAllAsync());
        Assert.True(view.CardLinked);
        Assert.Equal(new DateOnly(2026, 12, 7), view.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 13), view.PeriodEnd);
    }

    [Fact]
    public async Task PaymentNotification_RejectedMarksPaymentFailedAndKeepsRentalActive()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "payment-1",
                OrderId: payment.Id.ToString("N"),
                Status: "REJECTED",
                Success: true));

        Assert.True(handled);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
    }

    [Fact]
    public async Task RefreshAsync_WhenStateHasNoRebillId_FallsBackToSavedCards()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);
        fixture.TBank.Cards.Add(new TBankCard(
            "card-1",
            "rebill-list",
            "2200******1234",
            "A",
            "0"));
        fixture.TBank.Cards.Add(new TBankCard(
            "card-2",
            "rebill-deleted",
            "1111******0000",
            "D",
            "0"));
        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false);

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(1, fixture.TBank.GetCardsCalls);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal("rebill-list", method.Token);
        Assert.Equal("2200******1234", method.CardMask);
        Assert.Equal(method.Id, payment.MethodId);
        Assert.True(result!.CardLinked);
        Assert.Equal("2200******1234", result.CardMask);
        Assert.Equal(new DateOnly(2026, 12, 24), result.NextPaymentDue);
    }

    [Fact]
    public async Task RefreshPendingAsync_RepairsSucceededPaymentWithoutLinkedCard()
    {
        var fixture = new Fixture();
        var (rental, payment, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 12, 10),
            termDays: 14,
            withPaymentMethod: false);
        fixture.TBank.Cards.Add(new TBankCard(
            "card-1",
            "rebill-repair",
            "2200******1234",
            "A",
            "0"));

        var refresh = await fixture.Service.RefreshPendingAsync();

        Assert.Equal(1, refresh.Checked);
        Assert.Equal(1, fixture.TBank.GetCardsCalls);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.MethodId);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal("rebill-repair", method.Token);
        var view = Assert.Single(await fixture.Service.GetAllAsync());
        Assert.Equal(rental.Id, view.Id);
        Assert.True(view.CardLinked);
        Assert.Equal("2200******1234", view.CardMask);
    }

    [Fact]
    public async Task RefreshAsync_OnFailedInitialPayment_KeepsRentalActiveForRetry()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.EndedAt);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Equal("active", result!.Status);
        Assert.Equal("failed", result.PaymentStatus);
        Assert.Null(result.PaymentUrl);
    }

    [Fact]
    public async Task RefreshAsync_MarksPendingPaymentFailedWhenProviderTransactionNotFound()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

        fixture.TBank.StateException = new TBankException(
            "T-Bank GetState failed: Неверный статус транзакции.",
            providerErrorCode: "8",
            providerDetails: "Транзакция не найдена.");

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal("failed", result!.PaymentStatus);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
    }

    [Fact]
    public async Task RetryPaymentAsync_OnFailedInitialPayment_CreatesNewRecurrentPaymentLink()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var failedPayment = Assert.Single(fixture.Rentals.Payments);
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);
        await fixture.Service.RefreshAsync(rental.Id);
        Assert.Equal(PaymentStatus.Failed, failedPayment.Status);

        var result = await fixture.Service.RetryPaymentAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var retry = fixture.Rentals.Payments[1];
        Assert.NotEqual(failedPayment.Id, retry.Id);
        Assert.Equal(PaymentStatus.Pending, retry.Status);
        Assert.Equal(new DateOnly(2026, 12, 10), retry.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 16), retry.PeriodEnd);
        Assert.Equal(failedPayment.AmountKop, retry.AmountKop);
        Assert.Equal("payment-2", retry.ProviderTxId);
        Assert.Equal("https://pay.tbank.test/2", retry.PaymentUrl);
        Assert.Equal(2, fixture.TBank.InitCalls);
        var retryInit = fixture.TBank.InitRequests[1];
        Assert.True(retryInit.Recurrent);
        Assert.Equal(fixture.User.Id.ToString("N"), retryInit.CustomerKey);
        Assert.Equal("1", retryInit.OperationInitiatorType);
        Assert.Contains("Повторная оплата", retryInit.Description, StringComparison.Ordinal);
        Assert.Equal("pending", result!.PaymentStatus);
        Assert.Equal("https://pay.tbank.test/2", result.PaymentUrl);
        Assert.NotNull(result.QrCodeDataUrl);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Null(rental.NextPaymentDue);
    }

    [Fact]
    public async Task RetryPaymentAsync_OnFailedRenewalCreatesPaymentLinkForSamePeriod()
    {
        var fixture = new Fixture();
        var (rental, initialPayment, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            batteryDailyPriceKop: 10_000);
        fixture.TBank.ChargeResult = new TBankPaymentState(
            "payment-1",
            "REJECTED",
            Confirmed: false,
            Failed: true);
        await fixture.Service.ProcessDueRenewalsAsync();
        var failedRenewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Failed, failedRenewal.Status);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);

        var result = await fixture.Service.RetryPaymentAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(3, fixture.Rentals.Payments.Count);
        var retry = fixture.Rentals.Payments[2];
        Assert.Equal(PaymentStatus.Pending, retry.Status);
        Assert.Equal(new DateOnly(2026, 12, 7), retry.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 13), retry.PeriodEnd);
        Assert.Equal(initialPayment.AmountKop, retry.AmountKop);
        Assert.Equal(method.Id, retry.MethodId);
        Assert.Equal("payment-2", retry.ProviderTxId);
        Assert.Equal("https://pay.tbank.test/2", retry.PaymentUrl);
        var retryInit = fixture.TBank.InitRequests[1];
        Assert.False(retryInit.Recurrent);
        Assert.Equal("0", retryInit.OperationInitiatorType);
        Assert.Null(retryInit.CustomerKey);
        Assert.Contains("Повторная оплата", retryInit.Description, StringComparison.Ordinal);
        Assert.Equal("pending", result!.PaymentStatus);
        Assert.Equal("https://pay.tbank.test/2", result.PaymentUrl);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);
        Assert.Equal(RentalStatus.Active, rental.Status);

        fixture.TBank.State = new TBankPaymentState(
            "payment-2",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: method.Token,
            CardMask: method.CardMask);
        var refreshed = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(refreshed);
        Assert.Equal(PaymentStatus.Succeeded, retry.Status);
        Assert.NotNull(retry.PaidAt);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
        Assert.Equal("succeeded", refreshed!.PaymentStatus);
    }

    [Fact]
    public async Task RetryPaymentAsync_RejectsWhenLatestPaymentDidNotFail()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.RetryPaymentAsync(rental.Id));

        Assert.Equal("payment_not_failed", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.Single(fixture.Rentals.Payments);
        Assert.Equal(1, fixture.TBank.InitCalls);
    }

    [Fact]
    public async Task RetryPaymentAsync_WithOwnerId_HidesForeignRental()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);
        await fixture.Service.RefreshAsync(rental.Id);

        var result = await fixture.Service.RetryPaymentAsync(
            rental.Id,
            ownerUserId: Guid.NewGuid());

        Assert.Null(result);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Single(fixture.Rentals.Payments);
    }

    [Fact]
    public async Task RefreshAsync_SyncsPendingDocumentsBeforeCreatingPayment()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 2);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(2, fixture.Documents.RefreshCalls);
        Assert.True(result!.DocumentSigned);
        Assert.True(result.HandoverDocumentSigned);
        Assert.Equal("pending", result.PaymentStatus);
        Assert.Single(fixture.Rentals.Payments);
        Assert.Equal(1, fixture.TBank.InitCalls);
    }

    [Fact]
    public async Task ConfirmPaymentAsync_SavesSandboxRecurringCard()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

        var result = await fixture.Service.ConfirmPaymentAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Equal("succeeded", result!.PaymentStatus);
        Assert.Equal("0000 **** **** 0000", result.CardMask);
        Assert.True(result.CardLinked);
        Assert.Equal(new DateOnly(2026, 12, 24), rental.NextPaymentDue);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal($"sandbox-{payment.Id:N}", method.Token);
        Assert.Equal(method.Id, payment.MethodId);
    }

    [Fact]
    public async Task GetAndConfirmByPaymentId_ResolveDealByAcquiringOrderId()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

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
    public async Task CancelAsync_BeforePayment_CancelsRentalAndReleasesBike()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);

        var result = await fixture.Service.CancelAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(RentalStatus.Cancelled, rental.Status);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Null(rental.NextPaymentDue);
        Assert.Empty(fixture.Rentals.Payments);
        Assert.Equal("cancelled", result!.Status);
        Assert.Equal("missing", result.PaymentStatus);
    }

    [Fact]
    public async Task CancelAsync_FailsPendingPaymentWhenProviderReportsFailure()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);

        var result = await fixture.Service.CancelAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(RentalStatus.Cancelled, rental.Status);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal("failed", result!.PaymentStatus);
    }

    [Fact]
    public async Task CancelAsync_RejectsDealWhenPendingPaymentJustConfirmed()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);
        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: "rebill-1",
            CardMask: "2200 **** **** 1234");

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CancelAsync(rental.Id));

        Assert.Equal("payment_already_succeeded", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Single(fixture.Rentals.PaymentMethods);
    }

    [Fact]
    public async Task CancelAsync_RejectsPaidDealEvenWhenLatestRenewalFailed()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.Rentals.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(),
            UserId = fixture.User.Id,
            RentalId = rental.Id,
            Kind = PaymentKind.Daily,
            PeriodStart = new DateOnly(2026, 12, 7),
            PeriodEnd = new DateOnly(2026, 12, 13),
            AmountKop = 350_000,
            Status = PaymentStatus.Failed,
            CreatedAt = Now.AddMinutes(1)
        });

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CancelAsync(rental.Id));

        Assert.Equal("payment_already_succeeded", exception.Code);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_ChargesSameAmountAndExtendsByOriginalTerm()
    {
        var fixture = new Fixture();
        var (rental, initialPayment, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            batteryDailyPriceKop: 10_000);
        var initialAmount = initialPayment.AmountKop;
        Assert.Equal(420_000, initialAmount);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(1, result.Succeeded);
        Assert.Equal(0, result.Failed);

        var initRequest = Assert.Single(fixture.TBank.InitRequests);
        Assert.Equal(initialAmount, initRequest.AmountKop);
        Assert.Equal("R", initRequest.OperationInitiatorType);
        Assert.False(initRequest.Recurrent);
        Assert.Null(initRequest.CustomerKey);

        var chargeRequest = Assert.Single(fixture.TBank.ChargeRequests);
        Assert.Equal("payment-1", chargeRequest.PaymentId);
        Assert.Equal(method.Token, chargeRequest.RebillId);

        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(PaymentKind.Daily, renewal.Kind);
        Assert.Equal(new DateOnly(2026, 12, 7), renewal.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 13), renewal.PeriodEnd);
        Assert.Equal(initialAmount, renewal.AmountKop);
        Assert.Equal(method.Id, renewal.MethodId);
        Assert.Equal("payment-1", renewal.ProviderTxId);
        Assert.Equal(Now, renewal.PaidAt);

        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);

        var secondRun = await fixture.Service.ProcessDueRenewalsAsync();
        Assert.Equal(0, secondRun.Checked);
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(2, fixture.Rentals.Payments.Count);

        var view = Assert.Single(await fixture.Service.GetAllAsync());
        Assert.Equal(new DateOnly(2026, 12, 7), view.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 13), view.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 11, 30), view.RentalPeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 13), view.RentalPeriodEnd);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_WithoutSavedMethodCreatesPaymentLink()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false);

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(0, result.Failed);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.False(init.Recurrent);
        Assert.Equal("0", init.OperationInitiatorType);
        Assert.Empty(fixture.TBank.ChargeRequests);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Pending, renewal.Status);
        Assert.Equal("payment-1", renewal.ProviderTxId);
        Assert.Equal("https://pay.tbank.test/1", renewal.PaymentUrl);
        Assert.Equal(new DateOnly(2026, 12, 7), renewal.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 13), renewal.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);
        Assert.Equal(RentalStatus.Active, rental.Status);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_FailedChargeDoesNotExtendRental()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.ChargeResult = new TBankPaymentState(
            "payment-1",
            "REJECTED",
            Confirmed: false,
            Failed: true);

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(1, result.Failed);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Failed, renewal.Status);
        Assert.Null(renewal.PaidAt);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(1, fixture.TBank.ChargeCalls);

        var secondRun = await fixture.Service.ProcessDueRenewalsAsync();
        Assert.Equal(1, secondRun.Checked);
        Assert.Equal(1, secondRun.Failed);
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_ChargeTimeoutKeepsPendingAndPollerConfirms()
    {
        var fixture = new Fixture();
        var (rental, _, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.ChargeException = new TaskCanceledException("HttpClient timeout");

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(0, result.Failed);
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Pending, renewal.Status);
        Assert.Equal("payment-1", renewal.ProviderTxId);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);

        // The next renewal tick must not start another charge for the same period.
        var secondRun = await fixture.Service.ProcessDueRenewalsAsync();
        Assert.Equal(1, secondRun.Checked);
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        Assert.Equal(PaymentStatus.Pending, renewal.Status);

        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: method.Token,
            CardMask: method.CardMask);
        var refreshed = await fixture.Service.RefreshPendingAsync();

        Assert.Equal(1, refreshed.Checked);
        Assert.Equal(1, refreshed.Succeeded);
        // One immediate GetState after the timeout (NEW/unknown) and one by the poller.
        Assert.Equal(2, fixture.TBank.GetStateCalls);
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(Now, renewal.PaidAt);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_ChargeExceptionReconcilesViaGetState()
    {
        var fixture = new Fixture();
        var (rental, _, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.ChargeException = new HttpRequestException("connection reset");
        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: method.Token,
            CardMask: method.CardMask);

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(1, result.Succeeded);
        Assert.Equal(0, result.Failed);
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(1, fixture.TBank.GetStateCalls);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_InitTimeoutFailsAttemptWithoutCharge()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.InitException = new TaskCanceledException("HttpClient timeout");

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(1, result.Failed);
        Assert.Equal(0, fixture.TBank.ChargeCalls);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Failed, renewal.Status);
        Assert.Null(renewal.ProviderTxId);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);
    }

    [Fact]
    public async Task FinishAsync_CreatesAndSubmitsReturnActAndStopsRecurring()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);

        var result = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 5),
                new TimeOnly(14, 30),
                "  Без повреждений  ",
                " Нет "),
            "127.0.0.1",
            "unit-test");

        Assert.NotNull(result);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.EndedAt);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Equal("active", result!.Status);
        Assert.Equal("pending", result.ReturnDocumentStatus);
        Assert.False(result.ReturnDocumentSigned);
        Assert.Equal(new DateOnly(2026, 12, 5), result.ActualReturnDate);
        Assert.Equal(new TimeOnly(14, 30), result.ActualReturnTime);
        Assert.Equal("Без повреждений", result.ReturnCondition);
        Assert.Equal("Нет", result.DamageDescription);
        Assert.NotNull(result.ReturnDocumentId);

        var returnAct = Assert.Single(rental.Acts, act => act.ActType == ActType.Return);
        Assert.Contains(returnAct, fixture.Rentals.AddedActs);
        Assert.Equal(result.ReturnDocumentId, returnAct.DocumentId);
        Assert.Equal(new DateOnly(2026, 12, 5), returnAct.ActualReturnDate);
        Assert.Equal(new TimeOnly(14, 30), returnAct.ActualReturnTime);
        Assert.Equal("Без повреждений", returnAct.ReturnCondition);
        Assert.Equal("Нет", returnAct.DamageDescription);

        Assert.Equal(3, fixture.Documents.Documents.Count);
        var returnDocument = fixture.Documents.Documents[2];
        Assert.Equal(DocumentKind.ReturnAct, returnDocument.Kind);
        Assert.Equal(DocumentStatus.Pending, returnDocument.Status);
        Assert.Equal(returnAct.DocumentId, returnDocument.Id);

        Assert.Equal("return", fixture.ContractGenerator.Calls[^1]);
        var data = fixture.ContractGenerator.LastData!;
        Assert.NotNull(data.Return);
        Assert.Equal(new DateOnly(2026, 12, 5), data.Return!.ActualReturnDate);
        Assert.Equal(new TimeOnly(14, 30), data.Return.ActualReturnTime);
        Assert.Equal("Без повреждений", data.Return.ReturnCondition);
        Assert.Equal("Нет", data.Return.DamageDescription);
        Assert.EndsWith("/АС", data.ReturnActNumber);
        Assert.EndsWith("/АП", data.HandoverActNumber);

        var refreshed = await fixture.Service.RefreshAsync(rental.Id);
        Assert.NotNull(refreshed);
        Assert.Equal("active", refreshed!.Status);
        Assert.Equal("pending", refreshed.ReturnDocumentStatus);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        Assert.Equal(0, fixture.TBank.ChargeCalls);

        var renewals = await fixture.Service.ProcessDueRenewalsAsync();
        Assert.Equal(0, renewals.Checked);
        Assert.Equal(0, fixture.TBank.ChargeCalls);

        var duplicate = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 5),
                    new TimeOnly(14, 30),
                    "Повторно",
                    ""),
                null,
                null));
        Assert.Equal("return_act_pending", duplicate.Code);
    }

    [Fact]
    public async Task FinishAsync_ValidatesReturnData()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);

        var future = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 8),
                    new TimeOnly(10, 0),
                    "Ок",
                    ""),
                null,
                null));
        Assert.Equal("invalid_return_date", future.Code);

        var beforeStart = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 11, 29),
                    new TimeOnly(10, 0),
                    "Ок",
                    ""),
                null,
                null));
        Assert.Equal("invalid_return_date", beforeStart.Code);

        var noCondition = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 5),
                    new TimeOnly(10, 0),
                    "   ",
                    ""),
                null,
                null));
        Assert.Equal("return_condition_required", noCondition.Code);

        var longCondition = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 5),
                    new TimeOnly(10, 0),
                    new string('а', 2001),
                    ""),
                null,
                null));
        Assert.Equal("return_condition_too_long", longCondition.Code);

        var longDamage = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 5),
                    new TimeOnly(10, 0),
                    "Ок",
                    new string('а', 2001)),
                null,
                null));
        Assert.Equal("damage_description_too_long", longDamage.Code);

        rental.Status = RentalStatus.Cancelled;
        var notActive = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.FinishAsync(
                new FinishRentalDealCommand(
                    rental.Id,
                    new DateOnly(2026, 12, 5),
                    new TimeOnly(10, 0),
                    "Ок",
                    ""),
                null,
                null));
        Assert.Equal("rental_not_active", notActive.Code);

        Assert.Equal(2, fixture.Documents.Documents.Count);
        Assert.DoesNotContain("return", fixture.ContractGenerator.Calls);
        Assert.Null(await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                Guid.NewGuid(),
                new DateOnly(2026, 12, 5),
                new TimeOnly(10, 0),
                "Ок",
                ""),
            null,
            null));
    }

    [Fact]
    public async Task RefreshAsync_SyncsReturnActSignatureAfterFinish()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        var finished = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 5),
                new TimeOnly(14, 30),
                "Без повреждений",
                ""),
            null,
            null);
        Assert.NotNull(finished);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);
        var returnDocument = Assert.Single(
            fixture.Documents.Documents,
            document => document.Kind == DocumentKind.ReturnAct);
        returnDocument.CreatedAt = Now.AddHours(-2);
        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal("finished", result!.Status);
        Assert.Equal("signed", result.ReturnDocumentStatus);
        Assert.True(result.ReturnDocumentSigned);
        Assert.Equal(1, fixture.Documents.RefreshCalls);
        Assert.Empty(fixture.Documents.ExpiredDocumentIds);
        Assert.Equal(RentalStatus.Finished, rental.Status);
        Assert.Equal(Now, rental.EndedAt);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Equal(0, fixture.TBank.ChargeCalls);
    }

    [Fact]
    public async Task RefreshAsync_DeletesUnsignedReturnActAfterOneHourAndKeepsRentalActive()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        var finished = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 5),
                new TimeOnly(14, 30),
                "Без повреждений",
                ""),
            null,
            null);
        Assert.NotNull(finished);
        var returnAct = Assert.Single(rental.Acts, act => act.ActType == ActType.Return);
        var returnDocument = Assert.Single(
            fixture.Documents.Documents,
            document => document.Kind == DocumentKind.ReturnAct);
        returnDocument.CreatedAt = Now.AddMinutes(-61);

        var result = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Null(result!.ReturnDocumentId);
        Assert.Null(result.ReturnDocumentStatus);
        Assert.Equal("active", result.Status);
        Assert.Contains(returnDocument.Id, fixture.Documents.ExpiredDocumentIds);
        Assert.Equal(DocumentStatus.Expired, returnDocument.Status);
        Assert.Contains(returnAct, fixture.Rentals.RemovedActs);
        Assert.DoesNotContain(rental.Acts, act => act.ActType == ActType.Return);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.EndedAt);
        Assert.Equal(BikeStatus.Rented, fixture.Bike.Status);

        // Recurring charges resume once the expired return act is removed: the due
        // renewal is charged on the same refresh and advances the next due date.
        Assert.Equal(1, fixture.TBank.ChargeCalls);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
        var renewals = await fixture.Service.ProcessDueRenewalsAsync();
        Assert.Equal(0, renewals.Checked);
        Assert.Equal(1, fixture.TBank.ChargeCalls);

        // The admin can start the return flow again and a fresh act is created.
        var retried = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 7),
                new TimeOnly(10, 0),
                "Без повреждений",
                ""),
            null,
            null);
        Assert.NotNull(retried);
        Assert.NotNull(retried!.ReturnDocumentId);
        Assert.NotEqual(finished!.ReturnDocumentId, retried.ReturnDocumentId);
        Assert.Equal("pending", retried.ReturnDocumentStatus);
        Assert.Single(rental.Acts, act => act.ActType == ActType.Return);
    }

    [Fact]
    public async Task RefreshPendingAsync_RefreshesPendingSigningDeals()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 2);
        var rental = Assert.Single(fixture.Rentals.Rentals);

        var firstRun = await fixture.Service.RefreshPendingAsync();

        Assert.Equal(1, firstRun.Checked);
        Assert.Equal(0, firstRun.Failed);
        Assert.Equal(2, fixture.Documents.RefreshCalls);
        Assert.Empty(fixture.Rentals.Payments);

        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;
        var secondRun = await fixture.Service.RefreshPendingAsync();

        Assert.Equal(1, secondRun.Checked);
        Assert.Equal(0, secondRun.Failed);
        Assert.Single(fixture.Rentals.Payments);
        Assert.Equal(1, fixture.TBank.InitCalls);
        Assert.Equal(RentalStatus.Active, rental.Status);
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

    [Fact]
    public async Task CreateAsync_DefaultsToSbpPaymentMethod()
    {
        var fixture = new Fixture();

        var result = await fixture.Service.CreateAsync(
            new CreateRentalDealCommand(
                fixture.User.Id,
                fixture.Bike.Id,
                new DateOnly(2026, 12, 10),
                Days: 7),
            null,
            null);

        Assert.NotNull(result);
        Assert.Equal("sbp", result!.PaymentMethod);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        Assert.Equal(PaymentMethodType.Sbp, rental.PaymentMethodType);
    }

    [Fact]
    public async Task RefreshAsync_SbpInitialPayment_UsesQrAndLinksAccountFromState()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14, paymentMethodType: PaymentMethodType.Sbp);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);

        var created = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(created);
        var payment = Assert.Single(fixture.Rentals.Payments);
        Assert.Equal(PaymentMethodType.Sbp, payment.MethodType);
        Assert.Equal("payment-1", payment.ProviderTxId);
        Assert.Equal("request-payment-1", payment.SbpRequestKey);
        Assert.Equal("https://qr.tbank.test/payment-1", payment.PaymentUrl);
        Assert.Equal(1, fixture.TBank.GetQrCalls);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.Equal(TBankPaymentMethod.Sbp, init.Method);
        Assert.True(init.Recurrent);
        Assert.Null(init.OperationInitiatorType);
        Assert.Null(init.CustomerKey);
        Assert.True(init.Description.Length <= 140);
        Assert.Equal("sbp", created!.PaymentMethod);
        Assert.Equal("https://qr.tbank.test/payment-1", created.PaymentUrl);
        Assert.NotNull(created.QrCodeDataUrl);
        Assert.False(created.CardLinked);

        fixture.TBank.AccountLinkState = new TBankAccountLinkState(
            "ACTIVE",
            "sbp-account-1",
            "bank-1",
            "Сбербанк");
        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false);

        var confirmed = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(confirmed);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(1, fixture.TBank.GetAddAccountQrStateCalls);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal(PaymentMethodType.Sbp, method.MethodType);
        Assert.Equal("sbp-account-1", method.Token);
        Assert.Equal(method.Id, payment.MethodId);
        Assert.True(confirmed!.CardLinked);
        Assert.Null(confirmed.CardMask);
        Assert.Equal("sbp", confirmed.PaymentMethod);
        Assert.Equal(new DateOnly(2026, 12, 24), rental.NextPaymentDue);
    }

    [Fact]
    public async Task PaymentNotification_SbpConfirmedLinksAccountTokenFromData()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14, paymentMethodType: PaymentMethodType.Sbp);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "payment-1",
                OrderId: payment.Id.ToString("N"),
                Status: "CONFIRMED",
                Success: true,
                AccountToken: "sbp-notification-token"));

        Assert.True(handled);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(0, fixture.TBank.GetAddAccountQrStateCalls);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal(PaymentMethodType.Sbp, method.MethodType);
        Assert.Equal("sbp-notification-token", method.Token);
        Assert.Equal(method.Id, payment.MethodId);
        Assert.Equal(new DateOnly(2026, 12, 24), rental.NextPaymentDue);
    }

    [Fact]
    public async Task PaymentNotification_SbpLinkAccountNotificationLinksPayment()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 14, paymentMethodType: PaymentMethodType.Sbp);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        var payment = Assert.Single(fixture.Rentals.Payments);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: null,
                OrderId: null,
                Status: "ACTIVE",
                Success: true,
                RequestKey: payment.SbpRequestKey,
                AccountToken: "sbp-link-token",
                NotificationType: "LINKACCOUNT"));

        Assert.True(handled);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal(PaymentMethodType.Sbp, method.MethodType);
        Assert.Equal("sbp-link-token", method.Token);
        Assert.Equal(method.Id, payment.MethodId);
    }

    [Fact]
    public async Task RetryPaymentAsync_SbpFailedInitialPaymentCreatesNewQrPayment()
    {
        var fixture = new Fixture();
        await fixture.CreateDealAsync(days: 7, paymentMethodType: PaymentMethodType.Sbp);
        var rental = Assert.Single(fixture.Rentals.Rentals);
        fixture.MarkPrimaryDocumentsSigned(rental);
        await fixture.Service.RefreshAsync(rental.Id);
        fixture.TBank.State = new TBankPaymentState("payment-1", "REJECTED", false, true);
        await fixture.Service.RefreshAsync(rental.Id);

        var result = await fixture.Service.RetryPaymentAsync(rental.Id);

        Assert.NotNull(result);
        Assert.Equal(2, fixture.Rentals.Payments.Count);
        var retry = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentMethodType.Sbp, retry.MethodType);
        Assert.Equal("payment-2", retry.ProviderTxId);
        Assert.Equal("request-payment-2", retry.SbpRequestKey);
        Assert.Equal("https://qr.tbank.test/payment-2", retry.PaymentUrl);
        Assert.Equal(2, fixture.TBank.GetQrCalls);
        Assert.Equal(TBankPaymentMethod.Sbp, fixture.TBank.InitRequests[1].Method);
        Assert.True(fixture.TBank.InitRequests[1].Recurrent);
        Assert.Equal("pending", result!.PaymentStatus);
        Assert.Equal("https://qr.tbank.test/payment-2", result.PaymentUrl);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_SbpChargesLinkedAccountViaChargeQr()
    {
        var fixture = new Fixture();
        var (rental, _, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            paymentMethodType: PaymentMethodType.Sbp);

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(1, result.Succeeded);
        Assert.Equal(0, result.Failed);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.Equal(TBankPaymentMethod.Sbp, init.Method);
        Assert.False(init.Recurrent);
        Assert.Null(init.OperationInitiatorType);
        Assert.Empty(fixture.TBank.ChargeRequests);
        var charge = Assert.Single(fixture.TBank.ChargeQrRequests);
        Assert.Equal("payment-1", charge.PaymentId);
        Assert.Equal(method.Token, charge.AccountToken);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(PaymentMethodType.Sbp, renewal.MethodType);
        Assert.Equal(method.Id, renewal.MethodId);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_SbpWithoutLinkedAccountCreatesQrPayment()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false,
            paymentMethodType: PaymentMethodType.Sbp);

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(0, result.Failed);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.Equal(TBankPaymentMethod.Sbp, init.Method);
        Assert.False(init.Recurrent);
        Assert.Equal(1, fixture.TBank.GetQrCalls);
        Assert.Empty(fixture.TBank.ChargeQrRequests);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentMethodType.Sbp, renewal.MethodType);
        Assert.Equal(PaymentStatus.Pending, renewal.Status);
        Assert.Equal("payment-1", renewal.ProviderTxId);
        Assert.Equal("https://qr.tbank.test/payment-1", renewal.PaymentUrl);
        Assert.Equal("request-payment-1", renewal.SbpRequestKey);
        Assert.Equal(new DateOnly(2026, 12, 7), rental.NextPaymentDue);

        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false);
        var confirmed = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(confirmed);
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
        Assert.Equal("succeeded", confirmed!.PaymentStatus);
    }

    [Fact]
    public async Task UpdateNextPaymentSettingsAsync_UpdatesMethodAndLinkFlag()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false,
            paymentMethodType: PaymentMethodType.Card);

        var result = await fixture.Service.UpdateNextPaymentSettingsAsync(
            rental.Id,
            linkMethodOnNextPayment: true,
            paymentMethod: PaymentMethodType.Sbp);

        Assert.NotNull(result);
        Assert.Equal("sbp", result!.PaymentMethod);
        Assert.True(result.LinkMethodOnNextPayment);
        Assert.Equal(PaymentMethodType.Sbp, rental.PaymentMethodType);
        Assert.True(rental.LinkMethodOnNextPayment);
    }

    [Fact]
    public async Task UpdateNextPaymentSettingsAsync_RejectsNonActiveRental()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false);
        rental.Status = RentalStatus.Finished;

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.UpdateNextPaymentSettingsAsync(
                rental.Id,
                linkMethodOnNextPayment: true));

        Assert.Equal("rental_not_active", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.False(rental.LinkMethodOnNextPayment);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_WithLinkRequested_RequestsCardBinding()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false,
            paymentMethodType: PaymentMethodType.Card);
        rental.LinkMethodOnNextPayment = true;

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(0, result.Failed);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.True(init.Recurrent);
        Assert.Equal(fixture.User.Id.ToString("N"), init.CustomerKey);
        Assert.Equal("1", init.OperationInitiatorType);
        Assert.Equal(TBankPaymentMethod.Card, init.Method);
        Assert.Empty(fixture.TBank.ChargeRequests);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Pending, renewal.Status);
        Assert.Equal("https://pay.tbank.test/1", renewal.PaymentUrl);
        Assert.False(rental.LinkMethodOnNextPayment);
    }

    [Fact]
    public async Task ProcessDueRenewalsAsync_WithLinkRequested_RequestsSbpBinding()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false,
            paymentMethodType: PaymentMethodType.Sbp);
        rental.LinkMethodOnNextPayment = true;

        var result = await fixture.Service.ProcessDueRenewalsAsync();

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(0, result.Failed);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.Equal(TBankPaymentMethod.Sbp, init.Method);
        Assert.True(init.Recurrent);
        Assert.Null(init.CustomerKey);
        Assert.Null(init.OperationInitiatorType);
        Assert.Equal(1, fixture.TBank.GetQrCalls);
        var renewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Pending, renewal.Status);
        Assert.Equal("request-payment-1", renewal.SbpRequestKey);
        Assert.False(rental.LinkMethodOnNextPayment);
    }

    [Fact]
    public async Task RetryPaymentAsync_OnFailedRenewalWithLinkRequested_RequestsCardBinding()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.ChargeResult = new TBankPaymentState(
            "payment-1",
            "REJECTED",
            Confirmed: false,
            Failed: true);
        await fixture.Service.ProcessDueRenewalsAsync();
        var failedRenewal = fixture.Rentals.Payments[1];
        Assert.Equal(PaymentStatus.Failed, failedRenewal.Status);

        rental.LinkMethodOnNextPayment = true;
        var result = await fixture.Service.RetryPaymentAsync(rental.Id);

        Assert.NotNull(result);
        var retry = fixture.Rentals.Payments[2];
        Assert.Equal(PaymentStatus.Pending, retry.Status);
        Assert.Null(retry.MethodId);
        Assert.Equal("payment-2", retry.ProviderTxId);
        var retryInit = fixture.TBank.InitRequests[1];
        Assert.True(retryInit.Recurrent);
        Assert.Equal(fixture.User.Id.ToString("N"), retryInit.CustomerKey);
        Assert.Equal("1", retryInit.OperationInitiatorType);
        Assert.False(rental.LinkMethodOnNextPayment);
    }

    [Fact]
    public async Task GetForUserAsync_AccruesLateReturnPenaltyFromFirstUnpaidDay()
    {
        var fixture = new Fixture();
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);

        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);
        var beforeDue = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));
        Assert.Null(beforeDue.Penalty);

        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        var overdue = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));

        Assert.NotNull(overdue.Penalty);
        Assert.Equal(new DateOnly(2026, 12, 7), overdue.Penalty!.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 9), overdue.Penalty.PeriodEnd);
        Assert.Equal(3, overdue.Penalty.AccruedDays);
        Assert.Equal(150_000, overdue.Penalty.AccruedAmountKop);
        Assert.Equal(3, overdue.Penalty.OutstandingDays);
        Assert.Equal(150_000, overdue.Penalty.OutstandingAmountKop);
        Assert.False(overdue.Penalty.IsFixed);
        Assert.Equal("accruing", overdue.Penalty.PaymentStatus);
        Assert.Null(overdue.Penalty.PaymentUrl);
        Assert.DoesNotContain(fixture.Rentals.Payments, payment =>
            payment.Kind == PaymentKind.Penalty);

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreatePenaltyPaymentAsync(rental.Id, fixture.User.Id));
        Assert.Equal("penalty_not_fixed", exception.Code);
        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task LateReturnPenalty_RemainsPayableAfterRentalFinished()
    {
        var fixture = new Fixture(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);

        var finishedFlow = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 8),
                new TimeOnly(14, 30),
                "Без повреждений",
                ""),
            null,
            null);

        Assert.NotNull(finishedFlow);
        Assert.NotNull(finishedFlow!.Penalty);
        Assert.Equal(2, finishedFlow.Penalty!.AccruedDays);
        Assert.Equal(100_000, finishedFlow.Penalty.OutstandingAmountKop);

        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;
        var finished = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(finished);
        Assert.Equal("finished", finished!.Status);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.NotNull(finished.Penalty);
        Assert.Equal(2, finished.Penalty!.OutstandingDays);
        Assert.Equal(100_000, finished.Penalty.OutstandingAmountKop);

        var withPenaltyPayment = await fixture.Service.CreatePenaltyPaymentAsync(
            rental.Id,
            fixture.User.Id);

        Assert.NotNull(withPenaltyPayment);
        Assert.NotNull(withPenaltyPayment!.Penalty);
        Assert.Equal("pending", withPenaltyPayment.Penalty!.PaymentStatus);
        Assert.Equal(100_000, withPenaltyPayment.Penalty.OutstandingAmountKop);
        Assert.Equal("https://pay.tbank.test/1", withPenaltyPayment.Penalty.PaymentUrl);
        var penaltyPayment = Assert.Single(
            fixture.Rentals.Payments,
            payment => payment.Kind == PaymentKind.Penalty);
        Assert.Equal(new DateOnly(2026, 12, 7), penaltyPayment.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 8), penaltyPayment.PeriodEnd);
        Assert.Equal(100_000, penaltyPayment.AmountKop);
        Assert.Equal(PaymentStatus.Pending, penaltyPayment.Status);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.False(init.Recurrent);
        Assert.Null(init.CustomerKey);
        Assert.Equal("0", init.OperationInitiatorType);

        fixture.TBank.State = new TBankPaymentState(
            "payment-1",
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: "should-not-be-linked",
            CardMask: "2200 **** **** 9999");
        var paid = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(paid);
        Assert.Equal("finished", paid!.Status);
        Assert.Equal(RentalStatus.Finished, rental.Status);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(BikeStatus.Available, fixture.Bike.Status);
        Assert.Equal(PaymentStatus.Succeeded, penaltyPayment.Status);
        Assert.Null(penaltyPayment.MethodId);
        var method = Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal("rebill-1", method.Token);
        Assert.NotNull(paid.Penalty);
        Assert.Equal("succeeded", paid.Penalty!.PaymentStatus);
        Assert.Equal(0, paid.Penalty.OutstandingDays);
        Assert.Equal(2, paid.Penalty.PaidDays);
        Assert.Equal(100_000, paid.Penalty.PaidAmountKop);
        Assert.Null(paid.Penalty.PaymentUrl);
    }

    [Fact]
    public async Task LateReturnPenalty_RenewalUnpaidShowsSeparatePenaltyPayment()
    {
        var fixture = new Fixture();
        var (rental, _, initialMethod) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.TBank.ChargeResult = new TBankPaymentState(
            "payment-1",
            "REJECTED",
            Confirmed: false,
            Failed: true);
        await fixture.Service.ProcessDueRenewalsAsync();
        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

        var overdue = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));
        Assert.Equal("failed", overdue.PaymentStatus);
        Assert.Equal(350_000, overdue.AmountKop);
        Assert.NotNull(overdue.Penalty);
        Assert.False(overdue.Penalty!.IsFixed);
        Assert.Equal("accruing", overdue.Penalty.PaymentStatus);
        Assert.Equal(3, overdue.Penalty.OutstandingDays);
        Assert.Equal(150_000, overdue.Penalty.OutstandingAmountKop);

        var notFixed = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreatePenaltyPaymentAsync(rental.Id, fixture.User.Id));
        Assert.Equal("penalty_not_fixed", notFixed.Code);
        Assert.Equal(409, notFixed.StatusCode);
        Assert.DoesNotContain(fixture.Rentals.Payments, payment =>
            payment.Kind == PaymentKind.Penalty);

        var finishedFlow = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 9),
                new TimeOnly(14, 30),
                "Без повреждений",
                ""),
            null,
            null);
        Assert.NotNull(finishedFlow);
        Assert.False(finishedFlow!.Penalty!.IsFixed);

        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;
        var finished = await fixture.Service.RefreshAsync(rental.Id);
        Assert.NotNull(finished);
        Assert.Equal("finished", finished!.Status);
        Assert.True(finished.Penalty!.IsFixed);

        var result = await fixture.Service.CreatePenaltyPaymentAsync(
            rental.Id,
            fixture.User.Id);

        Assert.NotNull(result);
        Assert.Equal("finished", result!.Status);
        Assert.Equal("failed", result.PaymentStatus);
        Assert.Equal(350_000, result.AmountKop);
        Assert.NotNull(result.Penalty);
        Assert.True(result.Penalty!.IsFixed);
        Assert.Equal("pending", result.Penalty.PaymentStatus);
        Assert.Equal(3, result.Penalty.OutstandingDays);
        Assert.Equal(150_000, result.Penalty.OutstandingAmountKop);
        Assert.NotNull(result.Penalty.PaymentUrl);
        Assert.Equal(3, fixture.Rentals.Payments.Count);
        var dailyRenewal = Assert.Single(
            fixture.Rentals.Payments,
            payment => payment.Kind == PaymentKind.Daily && payment.Status == PaymentStatus.Failed);
        Assert.Equal(rental.Id, dailyRenewal.RentalId);
        var penaltyPayment = Assert.Single(
            fixture.Rentals.Payments,
            payment => payment.Kind == PaymentKind.Penalty);
        Assert.Equal(new DateOnly(2026, 12, 7), penaltyPayment.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 9), penaltyPayment.PeriodEnd);
        Assert.Equal(150_000, penaltyPayment.AmountKop);
        Assert.Equal(PaymentStatus.Pending, penaltyPayment.Status);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "payment-2",
                OrderId: penaltyPayment.Id.ToString("N"),
                Status: "CONFIRMED",
                Success: true));
        Assert.True(handled);
        Assert.Equal(PaymentStatus.Succeeded, penaltyPayment.Status);
        Assert.Null(penaltyPayment.MethodId);
        Assert.Null(rental.NextPaymentDue);
        Assert.Equal(RentalStatus.Finished, rental.Status);
        Assert.Equal(PaymentStatus.Failed, dailyRenewal.Status);
        Assert.Single(fixture.Rentals.PaymentMethods);
        Assert.Equal(initialMethod.Id, Assert.Single(fixture.Rentals.PaymentMethods).Id);

        var view = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));
        Assert.Equal("failed", view.PaymentStatus);
        Assert.Equal(350_000, view.AmountKop);
        Assert.Equal("succeeded", view.Penalty!.PaymentStatus);
        Assert.Equal(0, view.Penalty.OutstandingDays);
        Assert.Equal(3, view.Penalty.PaidDays);

        var exception = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreatePenaltyPaymentAsync(rental.Id, fixture.User.Id));
        Assert.Equal("penalty_not_due", exception.Code);
        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task LateRenewalSuccess_FixesPenaltyForGapDays()
    {
        var fixture = new Fixture();
        var (rental, _, method) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        fixture.Clock.UtcNow = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        var overdue = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));
        Assert.False(overdue.Penalty!.IsFixed);
        Assert.Equal("accruing", overdue.Penalty.PaymentStatus);

        fixture.Rentals.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(),
            UserId = fixture.User.Id,
            RentalId = rental.Id,
            MethodId = method.Id,
            MethodType = PaymentMethodType.Card,
            Kind = PaymentKind.Daily,
            PeriodStart = new DateOnly(2026, 12, 7),
            PeriodEnd = new DateOnly(2026, 12, 13),
            AmountKop = 350_000,
            Status = PaymentStatus.Succeeded,
            ProviderTxId = "payment-late",
            PaidAt = fixture.Clock.UtcNow,
            CreatedAt = fixture.Clock.UtcNow
        });
        rental.NextPaymentDue = new DateOnly(2026, 12, 14);

        var refreshed = await fixture.Service.RefreshAsync(rental.Id);

        Assert.NotNull(refreshed);
        Assert.Equal("active", refreshed!.Status);
        Assert.NotNull(refreshed.Penalty);
        Assert.True(refreshed.Penalty!.IsFixed);
        Assert.Equal(new DateOnly(2026, 12, 7), refreshed.Penalty.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 8), refreshed.Penalty.PeriodEnd);
        Assert.Equal(2, refreshed.Penalty.AccruedDays);
        Assert.Equal(100_000, refreshed.Penalty.AccruedAmountKop);
        Assert.Equal(2, refreshed.Penalty.OutstandingDays);
        Assert.Equal(100_000, refreshed.Penalty.OutstandingAmountKop);
        Assert.Equal("none", refreshed.Penalty.PaymentStatus);
        Assert.Null(refreshed.Penalty.PaymentUrl);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);
        Assert.DoesNotContain(fixture.Rentals.Payments, payment =>
            payment.Kind == PaymentKind.Penalty);

        var withPenalty = await fixture.Service.CreatePenaltyPaymentAsync(
            rental.Id,
            fixture.User.Id);
        Assert.NotNull(withPenalty);
        Assert.Equal("pending", withPenalty!.Penalty!.PaymentStatus);
        Assert.Equal(100_000, withPenalty.Penalty.OutstandingAmountKop);
        var penaltyPayment = Assert.Single(
            fixture.Rentals.Payments,
            payment => payment.Kind == PaymentKind.Penalty);
        Assert.Equal(new DateOnly(2026, 12, 7), penaltyPayment.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 8), penaltyPayment.PeriodEnd);
    }

    [Fact]
    public async Task LateReturnPenalty_SbpCreatesOneOffQrWithoutRecurring()
    {
        var fixture = new Fixture(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7,
            withPaymentMethod: false,
            paymentMethodType: PaymentMethodType.Sbp);
        await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 8),
                new TimeOnly(14, 30),
                "Без повреждений",
                ""),
            null,
            null);
        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;
        var finished = await fixture.Service.RefreshAsync(rental.Id);
        Assert.True(finished!.Penalty!.IsFixed);

        var result = await fixture.Service.CreatePenaltyPaymentAsync(
            rental.Id,
            fixture.User.Id);

        Assert.NotNull(result);
        Assert.NotNull(result!.Penalty);
        Assert.Equal("pending", result.Penalty!.PaymentStatus);
        Assert.Equal("sbp", result.Penalty.PaymentMethod);
        Assert.Equal(100_000, result.Penalty.OutstandingAmountKop);
        Assert.Equal("https://qr.tbank.test/payment-1", result.Penalty.PaymentUrl);
        Assert.NotNull(result.Penalty.QrCodeDataUrl);
        var init = Assert.Single(fixture.TBank.InitRequests);
        Assert.Equal(TBankPaymentMethod.Sbp, init.Method);
        Assert.False(init.Recurrent);
        Assert.Null(init.OperationInitiatorType);
        Assert.Null(init.CustomerKey);
        Assert.Equal(1, fixture.TBank.GetQrCalls);
        Assert.Empty(fixture.Rentals.PaymentMethods);
    }

    [Fact]
    public async Task FinishAsync_CapsPenaltyAndFailsStalePendingPenaltyPayment()
    {
        var fixture = new Fixture(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        var stalePenalty = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = fixture.User.Id,
            RentalId = rental.Id,
            MethodType = PaymentMethodType.Card,
            Kind = PaymentKind.Penalty,
            PeriodStart = new DateOnly(2026, 12, 7),
            PeriodEnd = new DateOnly(2026, 12, 9),
            AmountKop = 150_000,
            Status = PaymentStatus.Pending,
            ProviderTxId = "stale-penalty-1",
            PaymentUrl = "https://pay.tbank.test/stale",
            CreatedAt = fixture.Clock.UtcNow
        };
        fixture.Rentals.Payments.Add(stalePenalty);

        var finishedFlow = await fixture.Service.FinishAsync(
            new FinishRentalDealCommand(
                rental.Id,
                new DateOnly(2026, 12, 8),
                new TimeOnly(10, 0),
                "Без повреждений",
                ""),
            null,
            null);

        Assert.NotNull(finishedFlow);
        Assert.Equal(PaymentStatus.Failed, stalePenalty.Status);
        Assert.NotNull(finishedFlow!.Penalty);
        Assert.Equal(new DateOnly(2026, 12, 8), finishedFlow.Penalty!.PeriodEnd);
        Assert.Equal(2, finishedFlow.Penalty.OutstandingDays);
        Assert.Equal(100_000, finishedFlow.Penalty.OutstandingAmountKop);
        Assert.Equal("accruing", finishedFlow.Penalty.PaymentStatus);
        Assert.False(finishedFlow.Penalty.IsFixed);

        fixture.Documents.StatusAfterRefresh = DocumentStatus.Signed;
        var finished = await fixture.Service.RefreshAsync(rental.Id);
        Assert.NotNull(finished);
        Assert.Equal("finished", finished!.Status);
        Assert.True(finished.Penalty!.IsFixed);
        Assert.Equal("none", finished.Penalty.PaymentStatus);

        var fresh = await fixture.Service.CreatePenaltyPaymentAsync(
            rental.Id,
            fixture.User.Id);
        Assert.NotNull(fresh);
        Assert.Equal("pending", fresh!.Penalty!.PaymentStatus);
        Assert.Equal(100_000, fresh.Penalty.OutstandingAmountKop);
        Assert.Equal(
            2,
            fixture.Rentals.Payments.Count(payment => payment.Kind == PaymentKind.Penalty));
    }

    [Fact]
    public async Task LateRenewalNotification_FixesPenaltyForGapDays()
    {
        var fixture = new Fixture(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var (rental, _, _) = fixture.AddActiveRental(
            startDate: new DateOnly(2026, 11, 30),
            termDays: 7);
        var before = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));
        Assert.False(before.Penalty!.IsFixed);
        var notFixed = await Assert.ThrowsAsync<RentalDealException>(() =>
            fixture.Service.CreatePenaltyPaymentAsync(rental.Id, fixture.User.Id));
        Assert.Equal("penalty_not_fixed", notFixed.Code);

        var renewal = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = fixture.User.Id,
            RentalId = rental.Id,
            MethodType = PaymentMethodType.Sbp,
            Kind = PaymentKind.Daily,
            PeriodStart = new DateOnly(2026, 12, 7),
            PeriodEnd = new DateOnly(2026, 12, 13),
            AmountKop = 350_000,
            Status = PaymentStatus.Pending,
            ProviderTxId = "provider-renewal",
            CreatedAt = fixture.Clock.UtcNow
        };
        fixture.Rentals.Payments.Add(renewal);

        var handled = await fixture.Service.ProcessPaymentNotificationAsync(
            new TBankPaymentNotification(
                PaymentId: "provider-renewal",
                OrderId: renewal.Id.ToString("N"),
                Status: "CONFIRMED",
                Success: true));

        Assert.True(handled);
        Assert.Equal(PaymentStatus.Succeeded, renewal.Status);
        Assert.Equal(new DateOnly(2026, 12, 14), rental.NextPaymentDue);

        var view = Assert.Single(await fixture.Service.GetForUserAsync(fixture.User.Id));
        Assert.NotNull(view.Penalty);
        Assert.True(view.Penalty!.IsFixed);
        Assert.Equal(new DateOnly(2026, 12, 7), view.Penalty.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 8), view.Penalty.PeriodEnd);
        Assert.Equal(2, view.Penalty.AccruedDays);
        Assert.Equal(100_000, view.Penalty.OutstandingAmountKop);
        Assert.Equal("none", view.Penalty.PaymentStatus);
        Assert.DoesNotContain(fixture.Rentals.Payments, payment =>
            payment.Kind == PaymentKind.Penalty);

        var withPenalty = await fixture.Service.CreatePenaltyPaymentAsync(
            rental.Id,
            fixture.User.Id);
        Assert.NotNull(withPenalty);
        Assert.Equal("pending", withPenalty!.Penalty!.PaymentStatus);
        Assert.Equal(100_000, withPenalty.Penalty.OutstandingAmountKop);
    }

    private sealed class Fixture
    {
        public Fixture(DateTimeOffset? now = null)
        {
            var currentTime = now ?? Now;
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

            Clock = new FixedTimeProvider(currentTime);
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
                Clock);
        }

        public User User { get; }
        public Bike Bike { get; }
        public FixedTimeProvider Clock { get; }
        public FakeRentalRepository Rentals { get; } = new();
        public FakeBatteryRepository Batteries { get; } = new();
        public FakeDocumentSigningService Documents { get; } = new();
        public FakePassportDataService Passports { get; } = new();
        public FakeContractGenerator ContractGenerator { get; } = new();
        public FakeTBankClient TBank { get; } = new();
        public RentalDealService Service { get; }

        public async Task<RentalDealView> CreateDealAsync(
            DateOnly? startDate = null,
            int days = 7,
            PaymentMethodType paymentMethodType = PaymentMethodType.Card)
        {
            var result = await Service.CreateAsync(
                new CreateRentalDealCommand(
                    User.Id,
                    Bike.Id,
                    startDate ?? new DateOnly(2026, 12, 10),
                    days,
                    PaymentMethodType: paymentMethodType),
                null,
                null);
            Assert.NotNull(result);
            return result!;
        }

        public void MarkPrimaryDocumentsSigned(Rental rental)
        {
            rental.ContractDocument.Status = DocumentStatus.Signed;
            rental.ContractDocument.SignedAt = Now;
            var handover = Assert.Single(rental.Acts, act => act.ActType == ActType.Handover);
            handover.Document!.Status = DocumentStatus.Signed;
            handover.Document.SignedAt = Now;
        }

        public Battery AddBattery(
            string brand,
            string name,
            string compatibleModels,
            int dailyPriceKop,
            int valueKop,
            int lossPenaltyKop = 0,
            string number = "",
            string type = "")
        {
            var battery = new Battery
            {
                Id = Guid.NewGuid(),
                Brand = brand,
                Name = name,
                Number = number,
                Type = type,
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

        public (Rental Rental, Payment InitialPayment, PaymentMethod Method) AddActiveRental(
            DateOnly startDate,
            int termDays,
            int batteryDailyPriceKop = 0,
            bool withPaymentMethod = true,
            PaymentMethodType paymentMethodType = PaymentMethodType.Card)
        {
            var contractDocument = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                User = User,
                Kind = DocumentKind.RentalContract,
                FileKey = "contract.pdf",
                ContentHash = new string('a', 64),
                Provider = "podpislon",
                Status = DocumentStatus.Signed,
                ExternalDocId = "external-contract",
                SignedAt = Now,
                CreatedAt = Now
            };
            var handoverDocument = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                User = User,
                Kind = DocumentKind.HandoverAct,
                FileKey = "handover.pdf",
                ContentHash = new string('a', 64),
                Provider = "podpislon",
                Status = DocumentStatus.Signed,
                ExternalDocId = "external-handover",
                SignedAt = Now,
                CreatedAt = Now
            };
            Documents.Documents.Add(contractDocument);
            Documents.Documents.Add(handoverDocument);

            var rental = new Rental
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                BikeId = Bike.Id,
                ContractDocumentId = contractDocument.Id,
                ContractDocument = contractDocument,
                DailyPriceKop = Bike.DailyPriceKop,
                DepositKop = Bike.DepositKop,
                PaymentMethodType = paymentMethodType,
                StartDate = startDate,
                TermDays = termDays,
                StartedAt = Now,
                NextPaymentDue = startDate.AddDays(termDays),
                Status = RentalStatus.Active,
                User = User,
                Bike = Bike
            };
            rental.Acts.Add(new RentalAct
            {
                Id = Guid.NewGuid(),
                RentalId = rental.Id,
                ActType = ActType.Handover,
                DocumentId = handoverDocument.Id,
                Document = handoverDocument,
                CreatedAt = Now
            });

            if (batteryDailyPriceKop > 0)
            {
                rental.Batteries.Add(new RentalBattery
                {
                    RentalId = rental.Id,
                    BatteryId = Guid.NewGuid(),
                    Brand = "Elvira",
                    Name = "48V 12Ah",
                    CompatibleModels = "Elberg A-900",
                    DailyPriceKop = batteryDailyPriceKop,
                    ValueKop = 1_500_000,
                    LossPenaltyKop = 2_000_000
                });
            }

            PaymentMethod method;
            if (withPaymentMethod)
            {
                method = new PaymentMethod
                {
                    Id = Guid.NewGuid(),
                    UserId = User.Id,
                    Provider = "tbank",
                    MethodType = paymentMethodType,
                    Token = paymentMethodType == PaymentMethodType.Sbp
                        ? "sbp-account-1"
                        : "rebill-1",
                    CardMask = paymentMethodType == PaymentMethodType.Card
                        ? "2200 **** **** 1234"
                        : null,
                    CardBrand = paymentMethodType == PaymentMethodType.Card
                        ? "Visa"
                        : null,
                    IsDefault = true,
                    CreatedAt = Now
                };
                Rentals.PaymentMethods.Add(method);
            }
            else
            {
                method = new PaymentMethod
                {
                    Id = Guid.Empty,
                    UserId = User.Id,
                    Provider = "tbank",
                    MethodType = paymentMethodType,
                    Token = string.Empty
                };
            }

            var amountKop = (Bike.DailyPriceKop + batteryDailyPriceKop) * termDays;
            var initialPayment = new Payment
            {
                Id = Guid.NewGuid(),
                UserId = User.Id,
                RentalId = rental.Id,
                MethodId = withPaymentMethod ? method.Id : null,
                Method = withPaymentMethod ? method : null,
                MethodType = paymentMethodType,
                Kind = PaymentKind.Daily,
                PeriodStart = startDate,
                PeriodEnd = startDate.AddDays(termDays - 1),
                AmountKop = amountKop,
                Status = PaymentStatus.Succeeded,
                ProviderTxId = "payment-initial",
                PaidAt = Now,
                CreatedAt = Now
            };

            Bike.Status = BikeStatus.Rented;
            Rentals.Rentals.Add(rental);
            Rentals.Payments.Add(initialPayment);
            return (rental, initialPayment, method);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => UtcNow;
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
        public List<PaymentMethod> PaymentMethods { get; } = [];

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

        public List<RentalAct> AddedActs { get; } = [];
        public List<RentalAct> RemovedActs { get; } = [];

        public Task AddRentalActAsync(
            RentalAct act,
            CancellationToken cancellationToken = default)
        {
            AddedActs.Add(act);
            return Task.CompletedTask;
        }

        public void RemoveRentalAct(RentalAct act)
        {
            RemovedActs.Add(act);
            var rental = Rentals.FirstOrDefault(item => item.Id == act.RentalId);
            rental?.Acts.Remove(act);
        }

        public Task AddPaymentAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
        {
            Payments.Add(payment);
            return Task.CompletedTask;
        }

        public Task<bool> TryAddPaymentAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
        {
            var hasActiveAttempt = Payments.Any(item =>
                item.RentalId == payment.RentalId &&
                item.Kind == payment.Kind &&
                item.PeriodStart == payment.PeriodStart &&
                (item.Status == PaymentStatus.Pending ||
                 item.Status == PaymentStatus.Succeeded));
            if (hasActiveAttempt)
            {
                return Task.FromResult(false);
            }

            Payments.Add(payment);
            return Task.FromResult(true);
        }

        public void RemovePayment(Payment payment) => Payments.Remove(payment);

        public Task AddPaymentMethodAsync(
            PaymentMethod paymentMethod,
            CancellationToken cancellationToken = default)
        {
            PaymentMethods.Add(paymentMethod);
            return Task.CompletedTask;
        }

        public Task<PaymentMethod?> GetPaymentMethodByTokenAsync(
            Guid userId,
            string provider,
            string token,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PaymentMethods.FirstOrDefault(method =>
                method.UserId == userId &&
                method.Provider == provider &&
                method.Token == token));

        public Task<Rental?> GetRentalAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            var rental = Rentals.FirstOrDefault(item => item.Id == id);
            if (rental is not null)
            {
                rental.User = Users.FirstOrDefault(user => user.Id == rental.UserId) ?? rental.User;
                rental.Bike = Bikes.FirstOrDefault(bike => bike.Id == rental.BikeId) ?? rental.Bike;
                AttachPaymentMethods();
            }

            return Task.FromResult(rental);
        }

        public Task<Rental?> GetFirstRentalByContractDocumentAsync(
            Guid contractDocumentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Rentals
                .Where(rental => rental.ContractDocumentId == contractDocumentId)
                .OrderBy(rental => rental.StartedAt)
                .FirstOrDefault());

        public Task<IReadOnlyList<Rental>> GetRentalsAsync(
            CancellationToken cancellationToken = default)
        {
            AttachPaymentMethods();
            return Task.FromResult<IReadOnlyList<Rental>>(Rentals);
        }

        public Task<IReadOnlyList<Rental>> GetRentalsForUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            AttachPaymentMethods();
            return Task.FromResult<IReadOnlyList<Rental>>(
                Rentals.Where(rental => rental.UserId == userId).ToList());
        }

        public Task<Payment?> GetPaymentAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            var payment = Payments.FirstOrDefault(item => item.Id == paymentId);
            AttachMethod(payment);
            return Task.FromResult(payment);
        }

        public Task<Payment?> GetPaymentBySbpRequestKeyAsync(
            string requestKey,
            CancellationToken cancellationToken = default)
        {
            var payment = Payments.FirstOrDefault(item =>
                string.Equals(item.SbpRequestKey, requestKey, StringComparison.Ordinal));
            AttachMethod(payment);
            return Task.FromResult(payment);
        }

        public Task<Payment?> GetLatestPaymentAsync(
            Guid rentalId,
            CancellationToken cancellationToken = default)
        {
            var payment = OrderedPayments(rentalId)
                .FirstOrDefault(item => item.Kind == PaymentKind.Daily);
            AttachMethod(payment);
            return Task.FromResult(payment);
        }

        public Task<IReadOnlyList<Payment>> GetPaymentsAsync(
            Guid rentalId,
            CancellationToken cancellationToken = default)
        {
            var payments = Payments
                .Where(item => item.RentalId == rentalId)
                .OrderBy(item => item.CreatedAt)
                .ToList();
            foreach (var payment in payments)
            {
                AttachMethod(payment);
            }

            return Task.FromResult<IReadOnlyList<Payment>>(payments);
        }

        public Task<Payment?> GetPaymentForPeriodAsync(
            Guid rentalId,
            DateOnly periodStart,
            CancellationToken cancellationToken = default)
        {
            var payment = OrderedPayments(rentalId)
                .FirstOrDefault(item =>
                    item.Kind == PaymentKind.Daily &&
                    item.PeriodStart == periodStart);
            AttachMethod(payment);
            return Task.FromResult(payment);
        }

        public Task<Payment?> GetLatestSucceededPaymentAsync(
            Guid rentalId,
            CancellationToken cancellationToken = default)
        {
            var payment = OrderedPayments(rentalId)
                .FirstOrDefault(item =>
                    item.Kind == PaymentKind.Daily &&
                    item.Status == PaymentStatus.Succeeded);
            AttachMethod(payment);
            return Task.FromResult(payment);
        }

        public Task<IReadOnlyList<Guid>> GetRentalsWithPendingPaymentsAsync(
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>(Payments
                .Where(payment =>
                    (payment.Status == PaymentStatus.Pending &&
                     payment.ProviderTxId != null) ||
                    (payment.Kind == PaymentKind.Daily &&
                     payment.Status == PaymentStatus.Succeeded &&
                     payment.MethodId == null &&
                     Rentals.Any(rental =>
                         rental.Id == payment.RentalId &&
                         rental.Status == RentalStatus.Active)))
                .Select(payment => payment.RentalId)
                .Distinct()
                .Take(limit)
                .ToList());

        public Task<IReadOnlyList<Guid>> GetRentalIdsWithPendingSigningAsync(
            DateOnly today,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>(Rentals
                .Where(rental =>
                    rental.ContractDocument.Status == DocumentStatus.Pending ||
                    (rental.Status == RentalStatus.Active &&
                     rental.ParentalConsentDocument != null &&
                     rental.ParentalConsentDocument.Status == DocumentStatus.Pending) ||
                    (rental.Status == RentalStatus.Active &&
                     rental.ParentalConsentDocument != null &&
                     (rental.ParentalConsentDocument.Status == DocumentStatus.Signed ||
                      (rental.ParentalConsentValidUntil != null &&
                       rental.ParentalConsentValidUntil <= today)) &&
                     (rental.ContractDocument.Status == DocumentStatus.Draft ||
                      rental.Acts.Any(act =>
                          act.ActType == ActType.Handover &&
                          act.Document != null &&
                          act.Document.Status == DocumentStatus.Draft))) ||
                    rental.Acts.Any(act =>
                        act.Document != null &&
                        (act.Document.Status == DocumentStatus.Pending ||
                         (act.ActType == ActType.Return &&
                          act.Document.Status != DocumentStatus.Signed))) ||
                    (rental.Status == RentalStatus.Active &&
                     rental.NextPaymentDue == null &&
                     rental.ContractDocument.Status == DocumentStatus.Signed &&
                     rental.Acts.Any(act =>
                         act.ActType == ActType.Handover &&
                         act.Document != null &&
                         act.Document.Status == DocumentStatus.Signed)))
                .OrderBy(rental => rental.StartedAt)
                .Select(rental => rental.Id)
                .Take(limit)
                .ToList());

        public Task<IReadOnlyList<Guid>> GetDueRenewalRentalIdsAsync(
            DateOnly today,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>(Rentals
                .Where(rental =>
                    rental.Status == RentalStatus.Active &&
                    rental.NextPaymentDue != null &&
                    rental.NextPaymentDue <= today &&
                    !rental.Acts.Any(act => act.ActType == ActType.Return) &&
                    rental.ContractDocument.Status == DocumentStatus.Signed &&
                    (rental.ParentalConsentDocumentId == null ||
                     (rental.ParentalConsentValidUntil != null &&
                      rental.ParentalConsentValidUntil <= today) ||
                     (rental.ParentalConsentDocument != null &&
                      rental.ParentalConsentDocument.Status == DocumentStatus.Signed)) &&
                    rental.Acts.Any(act =>
                        act.ActType == ActType.Handover &&
                        act.Document != null &&
                        act.Document.Status == DocumentStatus.Signed))
                .OrderBy(rental => rental.NextPaymentDue)
                .Select(rental => rental.Id)
                .Take(limit)
                .ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        private IReadOnlyList<Payment> OrderedPayments(Guid rentalId)
            => Payments
                .Select((payment, index) => (payment, index))
                .Where(item => item.payment.RentalId == rentalId)
                .OrderByDescending(item => item.payment.CreatedAt)
                .ThenByDescending(item => item.index)
                .Select(item => item.payment)
                .ToList();

        private void AttachPaymentMethods()
        {
            foreach (var payment in Payments)
            {
                AttachMethod(payment);
            }
        }

        private void AttachMethod(Payment? payment)
        {
            if (payment?.MethodId is { } methodId)
            {
                payment.Method = PaymentMethods.FirstOrDefault(method => method.Id == methodId)
                    ?? payment.Method;
            }
        }
    }

    private sealed class FakeDocumentSigningService : IDocumentSigningService
    {
        public List<SignableDocument> Documents { get; } = [];
        public List<string> CreatedFileNames { get; } = [];
        public List<string> SubmittedFileNames { get; } = [];
        public byte[]? LastContent { get; private set; }
        public int SubmitCalls { get; private set; }
        public int RefreshCalls { get; private set; }
        public List<Guid> ExpiredDocumentIds { get; } = [];
        public DocumentStatus? StatusAfterRefresh { get; set; }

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
            CreatedFileNames.Add(command.FileName);
            var document = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = command.UserId,
                Kind = command.Kind,
                FileKey = command.FileName,
                ContentHash = new string('a', 64),
                Provider = "podpislon",
                SignerFullName = command.SignerFullName,
                SignerPhone = command.SignerPhone,
                Status = DocumentStatus.Draft,
                CreatedAt = Now
            };

            Documents.Add(document);
            return Task.FromResult<SignableDocumentView?>(
                new SignableDocumentView(document, null, false));
        }

        public Task<SignableDocumentView?> ReplaceDraftAsync(
            Guid documentId,
            byte[] content,
            CancellationToken cancellationToken = default)
            => Task.FromResult<SignableDocumentView?>(null);

        public Task<SignableDocumentView?> SubmitAsync(
            Guid documentId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            SubmitCalls++;
            var document = Documents.First(item => item.Id == documentId);
            SubmittedFileNames.Add(document.FileKey);
            document.Status = DocumentStatus.Pending;
            document.ExternalDocId = $"external-{SubmitCalls}";
            return Task.FromResult<SignableDocumentView?>(
                new SignableDocumentView(document, document.User, false));
        }

        public Task<bool> DeleteDraftAsync(
            Guid documentId,
            CancellationToken cancellationToken = default)
        {
            var document = Documents.FirstOrDefault(item => item.Id == documentId);
            if (document is null || document.Status != DocumentStatus.Draft)
            {
                return Task.FromResult(false);
            }

            Documents.Remove(document);
            return Task.FromResult(true);
        }

        public Task<bool> ExpirePendingAsync(
            Guid documentId,
            string reason,
            CancellationToken cancellationToken = default)
        {
            var document = Documents.FirstOrDefault(item => item.Id == documentId);
            if (document is null)
            {
                return Task.FromResult(false);
            }

            if (document.Status == DocumentStatus.Expired)
            {
                return Task.FromResult(true);
            }

            if (document.Status != DocumentStatus.Pending)
            {
                return Task.FromResult(false);
            }

            document.Status = DocumentStatus.Expired;
            ExpiredDocumentIds.Add(documentId);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<SignableDocumentView>> GetVisibleAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignableDocumentView>>([]);

        public Task<IReadOnlyList<SignableDocumentView>> GetHiddenAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignableDocumentView>>([]);

        public Task<IReadOnlyList<SignableDocumentView>> GetForUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignableDocumentView>>([]);

        public Task<SignableDocumentView?> GetLatestSignedDocumentAsync(
            Guid userId,
            DocumentKind kind,
            CancellationToken cancellationToken = default)
        {
            var document = Documents
                .Where(item =>
                    item.UserId == userId &&
                    item.Kind == kind &&
                    item.Status == DocumentStatus.Signed)
                .OrderByDescending(item => item.SignedAt ?? item.CreatedAt)
                .FirstOrDefault();
            return Task.FromResult(
                document is null
                    ? null
                    : new SignableDocumentView(document, document.User, HasSignature: true));
        }

        public Task<SignableDocumentView?> RefreshAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            RefreshCalls++;
            var document = Documents.FirstOrDefault(item => item.Id == id);
            if (document is null)
            {
                return Task.FromResult<SignableDocumentView?>(null);
            }

            if (StatusAfterRefresh is { } nextStatus &&
                document.Status == DocumentStatus.Pending)
            {
                document.Status = nextStatus;
                if (nextStatus == DocumentStatus.Signed)
                {
                    document.SignedAt = Now;
                }
            }

            return Task.FromResult<SignableDocumentView?>(
                new SignableDocumentView(
                    document,
                    document.User,
                    document.Status == DocumentStatus.Signed));
        }

        public Task<DocumentFileContent?> OpenFileAsync(
            Guid id,
            bool signed,
            CancellationToken cancellationToken = default)
            => Task.FromResult<DocumentFileContent?>(null);

        public Task<DocumentFileContent?> OpenSignedFileForUserAsync(
            Guid userId,
            Guid documentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<DocumentFileContent?>(null);
    }

    private sealed class FakeContractGenerator : IContractDocumentGenerator
    {
        public List<string> Calls { get; } = [];
        public RentalDocumentData? LastData { get; private set; }

        public Task<byte[]> RenderFrameworkContractAsync(
            RentalDocumentData data,
            CancellationToken cancellationToken = default)
            => Render("framework", data);

        public Task<byte[]> RenderHandoverActAsync(
            RentalDocumentData data,
            CancellationToken cancellationToken = default)
            => Render("handover", data);

        public Task<byte[]> RenderReturnActAsync(
            RentalDocumentData data,
            CancellationToken cancellationToken = default)
            => Render("return", data);

        public Task<byte[]> RenderParentalConsentAsync(
            RentalDocumentData data,
            CancellationToken cancellationToken = default)
            => Render("consent", data);

        private Task<byte[]> Render(string kind, RentalDocumentData data)
        {
            Calls.Add(kind);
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
        public List<TBankInitRequest> InitRequests { get; } = [];
        public List<TBankChargeRequest> ChargeRequests { get; } = [];
        public List<TBankChargeQrRequest> ChargeQrRequests { get; } = [];
        public int InitCalls => InitRequests.Count;
        public int ChargeCalls => ChargeRequests.Count;
        public int ChargeQrCalls => ChargeQrRequests.Count;
        public TBankPaymentState? State { get; set; }
        public TBankPaymentState? ChargeResult { get; set; }
        public TBankPaymentState? ChargeQrResult { get; set; }
        public TBankAccountLinkState? AccountLinkState { get; set; }
        public Exception? InitException { get; set; }
        public Exception? StateException { get; set; }
        public Exception? ChargeException { get; set; }
        public Exception? ChargeQrException { get; set; }
        public List<TBankCard> Cards { get; } = [];
        public int GetCardsCalls { get; private set; }
        public int GetStateCalls { get; private set; }
        public int GetQrCalls { get; private set; }
        public int GetAddAccountQrStateCalls { get; private set; }

        public Task<TBankPaymentSession> InitAsync(
            TBankInitRequest request,
            CancellationToken cancellationToken = default)
        {
            InitRequests.Add(request);
            if (InitException is not null)
            {
                throw InitException;
            }

            var number = InitRequests.Count;
            return Task.FromResult(new TBankPaymentSession(
                $"payment-{number}",
                $"https://pay.tbank.test/{number}",
                "NEW"));
        }

        public Task<TBankPaymentState?> GetStateAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            GetStateCalls++;
            if (StateException is not null)
            {
                throw StateException;
            }

            return Task.FromResult(State);
        }

        public Task<TBankPaymentState> ChargeAsync(
            TBankChargeRequest request,
            CancellationToken cancellationToken = default)
        {
            ChargeRequests.Add(request);
            if (ChargeException is not null)
            {
                throw ChargeException;
            }

            return Task.FromResult(ChargeResult ?? new TBankPaymentState(
                request.PaymentId,
                "CONFIRMED",
                Confirmed: true,
                Failed: false,
                RebillId: request.RebillId));
        }

        public Task<TBankQrSession> GetQrAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            GetQrCalls++;
            return Task.FromResult(new TBankQrSession(
                $"https://qr.tbank.test/{paymentId}",
                $"request-{paymentId}"));
        }

        public Task<TBankAccountLinkState?> GetAddAccountQrStateAsync(
            string requestKey,
            CancellationToken cancellationToken = default)
        {
            GetAddAccountQrStateCalls++;
            return Task.FromResult(AccountLinkState);
        }

        public Task<TBankPaymentState> ChargeQrAsync(
            TBankChargeQrRequest request,
            CancellationToken cancellationToken = default)
        {
            ChargeQrRequests.Add(request);
            if (ChargeQrException is not null)
            {
                throw ChargeQrException;
            }

            return Task.FromResult(ChargeQrResult ?? new TBankPaymentState(
                request.PaymentId,
                "CONFIRMED",
                Confirmed: true,
                Failed: false,
                AccountToken: request.AccountToken));
        }

        public Task<IReadOnlyList<TBankCard>> GetCardsAsync(
            string customerKey,
            CancellationToken cancellationToken = default)
        {
            GetCardsCalls++;
            return Task.FromResult<IReadOnlyList<TBankCard>>(Cards.ToList());
        }

        public bool VerifyNotificationToken(IReadOnlyDictionary<string, object?> parameters)
            => true;
    }
}
