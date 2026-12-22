using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Documents;
using EBikeRental.Application.Passports;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Rentals;

public interface IRentalDealService
{
    Task<RentalDealView?> CreateAsync(
        CreateRentalDealCommand command,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RentalDealView>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RentalDealView>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> RefreshAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> ConfirmPaymentAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds a deal by the acquiring payment id (the T-Bank <c>OrderId</c>).
    /// </summary>
    Task<RentalDealView?> GetByPaymentIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirms the acquiring payment with the given id.
    /// </summary>
    Task<RentalDealView?> ConfirmPaymentByPaymentIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> ReplaceContractAsync(
        Guid id,
        byte[] content,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> SubmitContractAsync(
        Guid id,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> CancelAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<RentalRefreshResult> RefreshPendingAsync(
        CancellationToken cancellationToken = default);
}

public sealed class RentalDealService(
    IRentalRepository rentals,
    IBatteryRepository batteryRepository,
    IDocumentSigningService documents,
    IPassportDataService passports,
    IContractDocumentGenerator contractGenerator,
    IQrCodeGenerator qrCodes,
    ITBankClient tbank,
    RentalsOptions options,
    TimeProvider clock) : IRentalDealService
{
    private const int MaxDays = 365;
    private const int PendingBatchSize = 50;

    public async Task<RentalDealView?> CreateAsync(
        CreateRentalDealCommand command,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        if (command.Days is < 1 or > MaxDays)
        {
            throw new RentalDealException(
                "invalid_period",
                $"Срок аренды должен быть от 1 до {MaxDays} дней.");
        }

        var user = await rentals.GetUserAsync(command.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        var passport = await passports.GetPassportDataAsync(user.Id, cancellationToken);

        var bike = await rentals.GetBikeAsync(command.BikeId, cancellationToken);
        if (bike is null)
        {
            return null;
        }

        if (bike.Status != BikeStatus.Available ||
            await rentals.HasActiveRentalForBikeAsync(bike.Id, cancellationToken))
        {
            throw new RentalDealException(
                "bike_unavailable",
                "Этот велосипед уже занят или недоступен для аренды.",
                409);
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var periodStart = command.StartDate is null || command.StartDate < today
            ? today
            : command.StartDate.Value;
        var days = command.Days;
        var periodEnd = periodStart.AddDays(days - 1);

        var batteryIds = (command.BatteryIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        IReadOnlyList<Battery> batteries = batteryIds.Count == 0
            ? []
            : await batteryRepository.GetByIdsAsync(batteryIds, cancellationToken);

        if (batteries.Count != batteryIds.Count)
        {
            throw new RentalDealException(
                "battery_not_found",
                "Один из выбранных аккумуляторов не найден.",
                400);
        }

        if (batteries.Any(battery => !battery.IsActive))
        {
            throw new RentalDealException(
                "battery_inactive",
                "Один из выбранных аккумуляторов недоступен для аренды.",
                409);
        }

        batteries = batteries
            .OrderBy(battery => battery.Brand, StringComparer.OrdinalIgnoreCase)
            .ThenBy(battery => battery.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var batteriesDailyPriceKop = batteries.Sum(battery => battery.DailyPriceKop);
        var dailyTotalKop = checked(bike.DailyPriceKop + batteriesDailyPriceKop);
        var amountKop = checked(dailyTotalKop * days);

        var now = clock.GetUtcNow();
        var rentalId = Guid.NewGuid();
        var contractNumber = BuildContractNumber(rentalId, now);

        var contractContent = await contractGenerator.RenderAsync(new ContractDocumentData(
            contractNumber,
            contractNumber,
            periodStart,
            BuildFullName(user),
            user.Phone,
            user.Email,
            user.BirthDate,
            passport?.Series,
            passport?.Number,
            passport?.IssuedBy,
            passport?.IssueDate,
            passport?.RegistrationAddress,
            passport?.ActualAddress ?? passport?.RegistrationAddress,
            periodStart,
            periodEnd,
            days,
            bike.Name,
            bike.InventoryNo,
            bike.SerialNo,
            bike.DailyPriceKop,
            amountKop,
            bike.DepositKop,
            bike.ValueKop,
            bike.LossPenaltyKop,
            bike.Charger,
            bike.ChargerValueKop,
            batteries
                .Select(battery => new ContractBatteryData(
                    battery.Brand,
                    battery.Name,
                    battery.CompatibleModels,
                    battery.DailyPriceKop,
                    battery.ValueKop,
                    battery.LossPenaltyKop))
                .ToList(),
            new ContractRequisites(
                options.LessorName,
                options.LessorInn,
                options.LessorOgrn,
                options.LessorAddress,
                options.LessorPhone,
                options.LessorEmail,
                options.SettlementRequisites,
                options.PickupAddress,
                options.WorkingHours,
                options.Site,
                options.PrivacyPolicyUrl,
                options.StorageTerm,
                options.SignatureKind,
                options.RefundPeriod,
                options.MaterialLiabilityYearKop)),
            cancellationToken);

        var document = await documents.CreateDraftAsync(
            new CreateDraftSignableDocumentCommand(
                user.Id,
                DocumentKind.RentalContract,
                $"rental-contract-{contractNumber}.pdf",
                contractContent),
            cancellationToken);

        if (document is null)
        {
            return null;
        }

        var rental = new Rental
        {
            Id = rentalId,
            UserId = user.Id,
            BikeId = bike.Id,
            ContractDocumentId = document.Document.Id,
            DailyPriceKop = bike.DailyPriceKop,
            DepositKop = bike.DepositKop,
            StartedAt = now,
            NextPaymentDue = periodEnd.AddDays(1),
            Status = RentalStatus.Active
        };

        foreach (var battery in batteries)
        {
            rental.Batteries.Add(new RentalBattery
            {
                RentalId = rental.Id,
                BatteryId = battery.Id,
                Brand = battery.Brand,
                Name = battery.Name,
                CompatibleModels = battery.CompatibleModels,
                DailyPriceKop = battery.DailyPriceKop,
                ValueKop = battery.ValueKop,
                LossPenaltyKop = battery.LossPenaltyKop
            });
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            RentalId = rental.Id,
            Kind = PaymentKind.Daily,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            AmountKop = amountKop,
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };

        try
        {
            var session = await tbank.InitAsync(
                new TBankInitRequest(
                    payment.Id,
                    amountKop,
                    $"Прокат велосипеда «{bike.Name}» на {days} сут. по договору {contractNumber}."),
                cancellationToken);

            payment.ProviderTxId = session.PaymentId;
            payment.PaymentUrl = session.PaymentUrl;

            bike.Status = BikeStatus.Rented;

            await rentals.AddRentalAsync(rental, cancellationToken);
            await rentals.AddPaymentAsync(payment, cancellationToken);
            await rentals.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            bike.Status = BikeStatus.Available;

            if (document.Document.Status == DocumentStatus.Draft)
            {
                await documents.DeleteDraftAsync(document.Document.Id, cancellationToken);
            }

            throw;
        }

        rental.User = user;
        rental.Bike = bike;

        return ToView(rental, payment, document.Document);
    }

    public async Task<IReadOnlyList<RentalDealView>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var list = await rentals.GetRentalsAsync(cancellationToken);
        var views = new List<RentalDealView>(list.Count);

        foreach (var rental in list)
        {
            var payment = await rentals.GetLatestPaymentAsync(rental.Id, cancellationToken);
            views.Add(ToView(rental, payment, rental.ContractDocument));
        }

        return views;
    }

    public async Task<IReadOnlyList<RentalDealView>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var list = await rentals.GetRentalsForUserAsync(userId, cancellationToken);
        var views = new List<RentalDealView>(list.Count);

        foreach (var rental in list)
        {
            var payment = await rentals.GetLatestPaymentAsync(rental.Id, cancellationToken);
            views.Add(ToView(rental, payment, rental.ContractDocument));
        }

        return views;
    }

    public async Task<RentalDealView?> RefreshAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);

        if (payment is { Status: PaymentStatus.Pending } &&
            !string.IsNullOrWhiteSpace(payment.ProviderTxId))
        {
            var state = await tbank.GetStateAsync(payment.ProviderTxId, cancellationToken);

            if (state is { Confirmed: true })
            {
                payment.Status = PaymentStatus.Succeeded;
                payment.PaidAt = clock.GetUtcNow();
                await rentals.SaveChangesAsync(cancellationToken);
            }
            else if (state is { Failed: true })
            {
                payment.Status = PaymentStatus.Failed;
                rental.Status = RentalStatus.Cancelled;
                rental.EndedAt = clock.GetUtcNow();
                rental.Bike.Status = BikeStatus.Available;
                await rentals.SaveChangesAsync(cancellationToken);
            }
        }

        return ToView(rental, payment, rental.ContractDocument);
    }

    public async Task<RentalDealView?> ConfirmPaymentAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);
        if (payment is null)
        {
            throw new RentalDealException(
                "payment_missing",
                "У сделки нет платежа.",
                409);
        }

        if (payment.Status == PaymentStatus.Pending)
        {
            payment.Status = PaymentStatus.Succeeded;
            payment.PaidAt = clock.GetUtcNow();
            await rentals.SaveChangesAsync(cancellationToken);
        }

        return ToView(rental, payment, rental.ContractDocument);
    }

    public async Task<RentalDealView?> GetByPaymentIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await rentals.GetPaymentAsync(paymentId, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        var rental = await rentals.GetRentalAsync(payment.RentalId, cancellationToken);
        return rental is null ? null : ToView(rental, payment, rental.ContractDocument);
    }

    public async Task<RentalDealView?> ConfirmPaymentByPaymentIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await rentals.GetPaymentAsync(paymentId, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        var rental = await rentals.GetRentalAsync(payment.RentalId, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        if (payment.Status == PaymentStatus.Pending)
        {
            payment.Status = PaymentStatus.Succeeded;
            payment.PaidAt = clock.GetUtcNow();
            await rentals.SaveChangesAsync(cancellationToken);
        }

        return ToView(rental, payment, rental.ContractDocument);
    }

    public async Task<RentalDealView?> ReplaceContractAsync(
        Guid id,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        if (rental.ContractDocument.Status != DocumentStatus.Draft)
        {
            throw new RentalDealException(
                "contract_already_submitted",
                "Договор уже отправлен на подписание и не может быть изменён.",
                409);
        }

        var document = await documents.ReplaceDraftAsync(
            rental.ContractDocumentId,
            content,
            cancellationToken);

        if (document is null)
        {
            return null;
        }

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);

        return ToView(rental, payment, document.Document);
    }

    public async Task<RentalDealView?> SubmitContractAsync(
        Guid id,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);
        if (payment is not { Status: PaymentStatus.Succeeded })
        {
            throw new RentalDealException(
                "payment_not_succeeded",
                "Договор можно отправить на подписание только после оплаты.",
                409);
        }

        var document = rental.ContractDocument;

        if (document.Status == DocumentStatus.Draft)
        {
            var submitted = await documents.SubmitAsync(
                document.Id,
                ipAddress,
                userAgent,
                cancellationToken);

            if (submitted is not null)
            {
                document = submitted.Document;
            }
        }
        else if (document.Status is not (DocumentStatus.Pending or DocumentStatus.Signed))
        {
            throw new RentalDealException(
                "contract_not_submittable",
                "Договор нельзя отправить на подписание в текущем статусе.",
                409);
        }

        return ToView(rental, payment, document);
    }

    public async Task<RentalDealView?> CancelAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);

        // Cancellation is only allowed while the deal is unpaid. Re-check the
        // provider first: the scheduled poller may not have caught a confirmation
        // that happened moments ago.
        if (payment is { Status: PaymentStatus.Pending } &&
            !string.IsNullOrWhiteSpace(payment.ProviderTxId))
        {
            var state = await tbank.GetStateAsync(payment.ProviderTxId, cancellationToken);

            if (state is { Confirmed: true })
            {
                payment.Status = PaymentStatus.Succeeded;
                payment.PaidAt = clock.GetUtcNow();
                await rentals.SaveChangesAsync(cancellationToken);
            }
            else if (state is { Failed: true })
            {
                payment.Status = PaymentStatus.Failed;
            }
        }

        if (payment is { Status: PaymentStatus.Succeeded })
        {
            throw new RentalDealException(
                "payment_already_succeeded",
                "Сделка уже оплачена. Отмена без возврата платежа недоступна.",
                409);
        }

        if (rental.Status == RentalStatus.Active)
        {
            rental.Status = RentalStatus.Cancelled;
            rental.EndedAt = clock.GetUtcNow();
            rental.Bike.Status = BikeStatus.Available;
        }

        if (payment is { Status: PaymentStatus.Pending })
        {
            payment.Status = PaymentStatus.Failed;
        }

        await rentals.SaveChangesAsync(cancellationToken);

        return ToView(rental, payment, rental.ContractDocument);
    }

    public async Task<RentalRefreshResult> RefreshPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var ids = await rentals.GetRentalsWithPendingPaymentsAsync(
            PendingBatchSize,
            cancellationToken);

        var succeeded = 0;
        var failed = 0;

        foreach (var id in ids)
        {
            try
            {
                var view = await RefreshAsync(id, cancellationToken);
                if (view?.PaymentStatus == "succeeded")
                {
                    succeeded++;
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
            }
        }

        return new RentalRefreshResult(ids.Count, succeeded, failed);
    }

    private RentalDealView ToView(Rental rental, Payment? payment, SignableDocument document)
    {
        var paymentUrl = payment?.PaymentUrl;

        return new RentalDealView(
            rental.Id,
            rental.UserId,
            BuildFullName(rental.User),
            rental.User.Phone,
            rental.BikeId,
            rental.Bike.Name,
            rental.Bike.InventoryNo,
            payment?.PeriodStart ?? DateOnly.FromDateTime(rental.StartedAt.UtcDateTime),
            payment?.PeriodEnd ?? DateOnly.FromDateTime(rental.StartedAt.UtcDateTime),
            payment is null || payment.PeriodStart is null || payment.PeriodEnd is null
                ? 0
                : payment.PeriodEnd.Value.DayNumber - payment.PeriodStart.Value.DayNumber + 1,
            rental.DailyPriceKop,
            payment?.AmountKop ?? rental.DailyPriceKop,
            rental.DepositKop,
            rental.StartedAt,
            rental.Status.ToString().ToLowerInvariant(),
            payment?.Id ?? Guid.Empty,
            payment?.Status.ToString().ToLowerInvariant() ?? "missing",
            paymentUrl,
            string.IsNullOrWhiteSpace(paymentUrl)
                ? null
                : qrCodes.CreatePngDataUrl(paymentUrl),
            document.Id,
            document.Status.ToString().ToLowerInvariant(),
            document.Status == DocumentStatus.Signed,
            rental.Batteries
                .OrderBy(battery => battery.Brand, StringComparer.OrdinalIgnoreCase)
                .ThenBy(battery => battery.Name, StringComparer.OrdinalIgnoreCase)
                .Select(battery => new RentalBatteryView(
                    battery.BatteryId,
                    battery.Brand,
                    battery.Name,
                    battery.CompatibleModels,
                    battery.DailyPriceKop,
                    battery.ValueKop,
                    battery.LossPenaltyKop))
                .ToList(),
            rental.Batteries.Sum(battery => battery.DailyPriceKop));
    }

    private static string BuildContractNumber(Guid rentalId, DateTimeOffset now)
        => $"ДП-{now:yyyyMMdd}-{rentalId.ToString("N")[..8].ToUpperInvariant()}";

    private static string BuildFullName(User user)
        => string.Join(
            " ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
}
