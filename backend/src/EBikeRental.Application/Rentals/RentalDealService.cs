using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Auth;
using EBikeRental.Application.Documents;
using EBikeRental.Application.Passports;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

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
    /// Creates a fresh payment attempt and payment link after the latest payment
    /// attempt failed. When <paramref name="ownerUserId"/> is set, only rentals
    /// belonging to that customer are accessible.
    /// </summary>
    Task<RentalDealView?> RetryPaymentAsync(
        Guid id,
        Guid? ownerUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates (or reuses) a separate one-off payment for the accrued late-return
    /// penalty. Penalty collection is independent from recurring rental payments
    /// and remains available after the rental is finished.
    /// </summary>
    Task<RentalDealView?> CreatePenaltyPaymentAsync(
        Guid id,
        Guid? ownerUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the payment method and the binding request applied to the next
    /// renewal payment of an active rental.
    /// </summary>
    Task<RentalDealView?> UpdateNextPaymentSettingsAsync(
        Guid id,
        bool linkMethodOnNextPayment,
        PaymentMethodType? paymentMethod = null,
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

    /// <summary>
    /// Applies a signed T-Bank HTTP notification to the matching payment.
    /// Returns <c>false</c> when the notification does not match a local payment.
    /// </summary>
    Task<bool> ProcessPaymentNotificationAsync(
        TBankPaymentNotification notification,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> FinishAsync(
        FinishRentalDealCommand command,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default);

    Task<RentalDealView?> CancelAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<RentalRefreshResult> RefreshPendingAsync(
        CancellationToken cancellationToken = default);

    Task<RentalRefreshResult> ProcessDueRenewalsAsync(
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
    TimeProvider clock,
    ILogger<RentalDealService>? logger = null) : IRentalDealService
{
    private readonly ILogger<RentalDealService> _logger =
        logger ?? NullLogger<RentalDealService>.Instance;

    private const int MaxDays = 365;
    private const int PendingBatchSize = 50;
    private const string PaymentProvider = "tbank";
    private const int MaxProviderDescriptionLength = 140;
    private const int MaxReturnTextLength = 2000;
    private const int LateReturnPenaltyPerDayKop = 50_000;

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

        var today = GetBusinessToday();
        var user = await rentals.GetUserAsync(command.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        var isUnderage = IsRenterUnderage(user, today);
        string? parentFullName = null;
        string? parentPhone = null;
        DateOnly? consentValidUntil = null;
        if (isUnderage)
        {
            parentFullName = ValidateParentFullName(command.ParentFullName);
            parentPhone = NormalizeParentPhone(command.ParentPhone);
            consentValidUntil = user.BirthDate!.Value.AddYears(18);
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

        var periodStart = command.StartDate is null || command.StartDate < today
            ? today
            : command.StartDate.Value;
        var days = command.Days;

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

        var now = clock.GetUtcNow();
        var rentalId = Guid.NewGuid();

        var rental = new Rental
        {
            Id = rentalId,
            UserId = user.Id,
            BikeId = bike.Id,
            ParentFullName = parentFullName,
            ParentPhone = parentPhone,
            ParentalConsentValidUntil = consentValidUntil,
            DailyPriceKop = bike.DailyPriceKop,
            DepositKop = bike.DepositKop,
            PaymentMethodType = command.PaymentMethodType,
            StartDate = periodStart,
            TermDays = days,
            StartedAt = now,
            NextPaymentDue = null,
            Status = RentalStatus.Active,
            User = user,
            Bike = bike
        };

        foreach (var battery in batteries)
        {
            rental.Batteries.Add(new RentalBattery
            {
                RentalId = rental.Id,
                BatteryId = battery.Id,
                Brand = battery.Brand,
                Name = battery.Name,
                Number = battery.Number,
                Type = battery.Type,
                CompatibleModels = battery.CompatibleModels,
                DailyPriceKop = battery.DailyPriceKop,
                ValueKop = battery.ValueKop,
                LossPenaltyKop = battery.LossPenaltyKop
            });
        }

        var previousContract = await documents.GetLatestSignedDocumentAsync(
            user.Id,
            DocumentKind.RentalContract,
            cancellationToken);
        var needsContract = previousContract is null;
        var frameworkContract = previousContract is not null
            ? await ResolveFrameworkContractReferenceAsync(
                previousContract.Document.Id,
                rental,
                cancellationToken)
            : BuildFrameworkContractReference(rental);
        var documentData = BuildDocumentData(
            rental,
            user,
            bike,
            passport,
            frameworkContract);
        var frameworkContent = needsContract
            ? await contractGenerator.RenderFrameworkContractAsync(documentData, cancellationToken)
            : null;
        var handoverContent = await contractGenerator.RenderHandoverActAsync(
            documentData,
            cancellationToken);
        var consentContent = isUnderage
            ? await contractGenerator.RenderParentalConsentAsync(documentData, cancellationToken)
            : null;

        SignableDocumentView? consentDraft = null;
        SignableDocumentView? contractDraft = null;
        SignableDocumentView? handoverDraft = null;

        try
        {
            if (isUnderage)
            {
                // For a minor the legal representative signs the parental consent
                // first; the framework contract and handover act stay as local
                // drafts until the consent is signed.
                consentDraft = await documents.CreateDraftAsync(
                    new CreateDraftSignableDocumentCommand(
                        user.Id,
                        DocumentKind.ParentalConsent,
                        $"parental-consent-{BuildParentalConsentNumber(rental.Id, rental.StartedAt)}.pdf",
                        consentContent!,
                        parentFullName,
                        parentPhone),
                    cancellationToken);

                if (consentDraft is null)
                {
                    return null;
                }

                var submittedConsent = await documents.SubmitAsync(
                    consentDraft.Document.Id,
                    ipAddress,
                    userAgent,
                    cancellationToken) ?? consentDraft;
                consentDraft = submittedConsent;
                rental.ParentalConsentDocumentId = submittedConsent.Document.Id;
                rental.ParentalConsentDocument = submittedConsent.Document;
            }

            SignableDocument contractDocument;
            if (previousContract is not null)
            {
                // A repeat rental reuses the framework contract the customer has
                // already signed; only the new handover act needs a signature.
                contractDocument = previousContract.Document;
            }
            else
            {
                contractDraft = await documents.CreateDraftAsync(
                    new CreateDraftSignableDocumentCommand(
                        user.Id,
                        DocumentKind.RentalContract,
                        $"framework-contract-{documentData.ContractNumber}.pdf",
                        frameworkContent!),
                    cancellationToken);

                if (contractDraft is null)
                {
                    if (consentDraft is not null)
                    {
                        await CleanupUnsavedConsentAsync(consentDraft.Document, cancellationToken);
                    }

                    return null;
                }

                if (isUnderage)
                {
                    contractDocument = contractDraft.Document;
                }
                else
                {
                    var submittedContract = await documents.SubmitAsync(
                        contractDraft.Document.Id,
                        ipAddress,
                        userAgent,
                        cancellationToken) ?? contractDraft;
                    contractDocument = submittedContract.Document;
                }
            }

            handoverDraft = await documents.CreateDraftAsync(
                new CreateDraftSignableDocumentCommand(
                    user.Id,
                    DocumentKind.HandoverAct,
                    $"handover-act-{documentData.HandoverActNumber}.pdf",
                    handoverContent),
                cancellationToken);

            if (handoverDraft is null)
            {
                if (needsContract && contractDraft is not null)
                {
                    await documents.DeleteDraftAsync(contractDraft.Document.Id, cancellationToken);
                }

                if (consentDraft is not null)
                {
                    await CleanupUnsavedConsentAsync(consentDraft.Document, cancellationToken);
                }

                return null;
            }

            var submittedHandover = isUnderage
                ? handoverDraft
                : await documents.SubmitAsync(
                    handoverDraft.Document.Id,
                    ipAddress,
                    userAgent,
                    cancellationToken) ?? handoverDraft;

            rental.ContractDocumentId = contractDocument.Id;
            rental.ContractDocument = contractDocument;
            rental.Acts.Add(new RentalAct
            {
                Id = Guid.NewGuid(),
                RentalId = rental.Id,
                ActType = ActType.Handover,
                DocumentId = submittedHandover.Document.Id,
                Document = submittedHandover.Document,
                CreatedAt = now
            });

            bike.Status = BikeStatus.Rented;

            await rentals.AddRentalAsync(rental, cancellationToken);
            await rentals.SaveChangesAsync(cancellationToken);

            return await ToViewAsync(rental, payment: null, cancellationToken);
        }
        catch
        {
            if (consentDraft is not null)
            {
                await CleanupUnsavedConsentAsync(consentDraft.Document, cancellationToken);
            }

            if (handoverDraft is not null)
            {
                await documents.DeleteDraftAsync(handoverDraft.Document.Id, cancellationToken);
            }

            if (needsContract && contractDraft is not null)
            {
                await documents.DeleteDraftAsync(contractDraft.Document.Id, cancellationToken);
            }

            throw;
        }
    }

    public async Task<IReadOnlyList<RentalDealView>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var list = await rentals.GetRentalsAsync(cancellationToken);
        var views = new List<RentalDealView>(list.Count);

        foreach (var rental in list)
        {
            var payment = await rentals.GetLatestPaymentAsync(rental.Id, cancellationToken);
            views.Add(await ToViewAsync(rental, payment, cancellationToken));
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
            views.Add(await ToViewAsync(rental, payment, cancellationToken));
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

        await SyncSigningDocumentsAsync(rental, cancellationToken);
        await ApplyReturnActStateAsync(rental, cancellationToken);
        await rentals.SaveChangesAsync(cancellationToken);

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);

        if (rental.Status == RentalStatus.Active)
        {
            if (payment is null &&
                GetReturnAct(rental) is null &&
                await ArePrimaryDocumentsSignedAsync(rental, cancellationToken))
            {
                payment = await CreateInitialPaymentAsync(rental, cancellationToken);
            }

            if (payment is { Status: PaymentStatus.Pending } &&
                !string.IsNullOrWhiteSpace(payment.ProviderTxId))
            {
                await RefreshPaymentStateAsync(rental, payment, cancellationToken);
            }

            var succeededPayment = payment is { Status: PaymentStatus.Succeeded }
                ? payment
                : await rentals.GetLatestSucceededPaymentAsync(id, cancellationToken);

            if (succeededPayment is { Status: PaymentStatus.Succeeded } &&
                !HasLinkedMethod(succeededPayment))
            {
                // Older successful payments (or a notification race) may have no
                // payment method linked yet. Try to recover the saved card/SBP account.
                _logger.LogInformation(
                    "Retrying payment method linking for succeeded payment {PaymentId} (providerPaymentId={ProviderPaymentId}).",
                    succeededPayment.Id,
                    succeededPayment.ProviderTxId);
                await AttachPaymentMethodAsync(
                    succeededPayment,
                    new TBankPaymentState(
                        succeededPayment.ProviderTxId ?? succeededPayment.Id.ToString("N"),
                        "CONFIRMED",
                        Confirmed: true,
                        Failed: false),
                    cancellationToken);
                await rentals.SaveChangesAsync(cancellationToken);
                payment = await rentals.GetLatestPaymentAsync(id, cancellationToken) ?? payment;
            }

            var today = GetBusinessToday();
            if (rental.Status == RentalStatus.Active &&
                rental.NextPaymentDue is { } due &&
                due <= today)
            {
                await TryProcessRenewalAsync(rental, due, cancellationToken);
                payment = await rentals.GetLatestPaymentAsync(id, cancellationToken) ?? payment;
            }
        }

        // Penalty payments are refreshed independently from the rental status so a
        // pending penalty can still be confirmed after the rental is finished.
        await RefreshPendingPenaltyPaymentsAsync(rental, cancellationToken);
        await ReconcilePenaltyPaymentsAsync(rental, cancellationToken);
        payment = await rentals.GetLatestPaymentAsync(id, cancellationToken) ?? payment;

        return await ToViewAsync(rental, payment, cancellationToken);
    }

    public async Task<RentalDealView?> CreatePenaltyPaymentAsync(
        Guid id,
        Guid? ownerUserId = null,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null ||
            (ownerUserId is { } ownerId && rental.UserId != ownerId))
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var payments = await rentals.GetPaymentsAsync(id, cancellationToken);
        var penalty = CalculatePenalty(rental, payments, GetBusinessToday());
        if (penalty is null ||
            penalty.OutstandingDays <= 0 ||
            penalty.OutstandingStart is not { } outstandingStart)
        {
            throw new RentalDealException(
                "penalty_not_due",
                "Задолженность по неустойке отсутствует.",
                409);
        }

        if (!penalty.IsFixed)
        {
            throw new RentalDealException(
                "penalty_not_fixed",
                "Сумма неустойки ещё не зафиксирована. Оплатить неустойку можно после оплаты следующего периода аренды или завершения аренды.",
                409);
        }

        var existingPending = payments
            .Where(payment =>
                payment.Kind == PaymentKind.Penalty &&
                payment.Status == PaymentStatus.Pending &&
                payment.PeriodStart == outstandingStart &&
                payment.PeriodEnd == penalty.PeriodEnd &&
                payment.AmountKop == penalty.OutstandingAmountKop)
            .OrderByDescending(payment => payment.CreatedAt)
            .FirstOrDefault();
        if (existingPending is not null &&
            !string.IsNullOrWhiteSpace(existingPending.ProviderTxId) &&
            !string.IsNullOrWhiteSpace(existingPending.PaymentUrl))
        {
            var latestDaily = await rentals.GetLatestPaymentAsync(id, cancellationToken);
            return await ToViewAsync(rental, latestDaily, cancellationToken);
        }

        var changed = false;
        foreach (var pending in payments.Where(payment =>
                     payment.Kind == PaymentKind.Penalty &&
                     payment.Status == PaymentStatus.Pending))
        {
            pending.Status = PaymentStatus.Failed;
            changed = true;
        }

        if (changed)
        {
            await rentals.SaveChangesAsync(cancellationToken);
        }

        var methodType = rental.PaymentMethodType;
        var contractNumber = (await ResolveFrameworkContractReferenceAsync(
            rental.ContractDocumentId,
            rental,
            cancellationToken)).Number;
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = rental.UserId,
            RentalId = rental.Id,
            MethodId = null,
            Method = null,
            MethodType = methodType,
            Kind = PaymentKind.Penalty,
            PeriodStart = outstandingStart,
            PeriodEnd = penalty.PeriodEnd,
            AmountKop = penalty.OutstandingAmountKop,
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };

        if (!await rentals.TryAddPaymentAsync(payment, cancellationToken))
        {
            var latestDaily = await rentals.GetLatestPaymentAsync(id, cancellationToken);
            return await ToViewAsync(rental, latestDaily, cancellationToken);
        }

        try
        {
            var session = await tbank.InitAsync(
                BuildInitRequest(
                    payment,
                    methodType,
                    $"Неустойка за просрочку возврата «{rental.Bike.Name}» по договору {contractNumber}.",
                    recurrent: false,
                    customerKey: null,
                    operationInitiatorType: methodType == PaymentMethodType.Card ? "0" : null),
                cancellationToken);

            payment.ProviderTxId = session.PaymentId;
            if (methodType == PaymentMethodType.Sbp)
            {
                await AttachSbpQrAsync(payment, cancellationToken);
            }
            else
            {
                payment.PaymentUrl = session.PaymentUrl;
            }

            await rentals.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await RemoveUnstartedPaymentAsync(payment);
            throw;
        }

        _logger.LogInformation(
            "Created late-return penalty payment {PaymentId} for rental {RentalId}: days={OutstandingDays}, amountKop={AmountKop}, methodType={MethodType}.",
            payment.Id,
            rental.Id,
            penalty.OutstandingDays,
            payment.AmountKop,
            methodType);

        var latest = await rentals.GetLatestPaymentAsync(id, cancellationToken);
        return await ToViewAsync(rental, latest, cancellationToken);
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
            // Development-only shortcut: emulate a successful payment and a saved
            // payment method so the recurring flow can be exercised locally.
            await MarkPaymentSucceededAsync(
                rental,
                payment,
                BuildSandboxConfirmedState(payment),
                cancellationToken);
        }

        return await ToViewAsync(rental, payment, cancellationToken);
    }

    public async Task<RentalDealView?> RetryPaymentAsync(
        Guid id,
        Guid? ownerUserId = null,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null ||
            (ownerUserId is { } ownerId && rental.UserId != ownerId))
        {
            return null;
        }

        if (rental.Status != RentalStatus.Active)
        {
            throw new RentalDealException(
                "rental_not_active",
                "Повторить оплату можно только для активной аренды.",
                409);
        }

        EnsureParentalConsentAvailable(rental, GetBusinessToday());

        var failedPayment = await rentals.GetLatestPaymentAsync(id, cancellationToken);
        if (failedPayment is null || failedPayment.Status != PaymentStatus.Failed)
        {
            throw new RentalDealException(
                "payment_not_failed",
                "Повторная оплата доступна только для платежа, который не прошёл.",
                409);
        }

        var isInitial = IsInitialPayment(rental, failedPayment);
        var methodType = rental.PaymentMethodType;
        var linkMethodOnNextPayment = rental.LinkMethodOnNextPayment;
        var requestBinding = isInitial || linkMethodOnNextPayment;
        var useFreshMethod = isInitial ||
            linkMethodOnNextPayment ||
            methodType != failedPayment.MethodType ||
            methodType == PaymentMethodType.Sbp;
        var periodStart = failedPayment.PeriodStart
            ?? (isInitial ? rental.StartDate : rental.NextPaymentDue ?? rental.StartDate);
        var periodEnd = failedPayment.PeriodEnd
            ?? periodStart.AddDays(Math.Max(1, rental.TermDays) - 1);
        var amountKop = failedPayment.AmountKop > 0
            ? failedPayment.AmountKop
            : CalculatePeriodAmount(rental);
        var contractNumber = (await ResolveFrameworkContractReferenceAsync(
            rental.ContractDocumentId,
            rental,
            cancellationToken)).Number;
        var now = clock.GetUtcNow();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = rental.UserId,
            RentalId = rental.Id,
            MethodId = useFreshMethod ? null : failedPayment.MethodId,
            Method = useFreshMethod ? null : failedPayment.Method,
            MethodType = methodType,
            Kind = PaymentKind.Daily,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            AmountKop = amountKop,
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };

        var description = isInitial
            ? $"Повторная оплата проката велосипеда «{rental.Bike.Name}» на {rental.TermDays} сут. по договору {contractNumber}."
            : $"Повторная оплата продления аренды «{rental.Bike.Name}» на {rental.TermDays} сут. по договору {contractNumber}.";

        if (!await rentals.TryAddPaymentAsync(payment, cancellationToken))
        {
            var existing = await rentals.GetPaymentForPeriodAsync(
                rental.Id,
                periodStart,
                cancellationToken);
            if (existing is not null)
            {
                return await ToViewAsync(rental, existing, cancellationToken);
            }

            throw new RentalDealException(
                "payment_conflict",
                "Платёж за этот период уже создан. Обновите сделку.",
                409);
        }

        try
        {
            var session = await tbank.InitAsync(
                BuildInitRequest(
                    payment,
                    methodType,
                    description,
                    recurrent: requestBinding,
                    customerKey: methodType == PaymentMethodType.Card && requestBinding
                        ? rental.UserId.ToString("N")
                        : null,
                    operationInitiatorType: methodType == PaymentMethodType.Card
                        ? (requestBinding ? "1" : "0")
                        : null),
                cancellationToken);

            payment.ProviderTxId = session.PaymentId;
            if (methodType == PaymentMethodType.Sbp)
            {
                await AttachSbpQrAsync(payment, cancellationToken);
            }
            else
            {
                payment.PaymentUrl = session.PaymentUrl;
            }

            if (linkMethodOnNextPayment)
            {
                rental.LinkMethodOnNextPayment = false;
            }

            await rentals.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await RemoveUnstartedPaymentAsync(payment);
            throw;
        }

        return await ToViewAsync(rental, payment, cancellationToken);
    }

    public async Task<RentalDealView?> UpdateNextPaymentSettingsAsync(
        Guid id,
        bool linkMethodOnNextPayment,
        PaymentMethodType? paymentMethod = null,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(id, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        if (rental.Status != RentalStatus.Active)
        {
            throw new RentalDealException(
                "rental_not_active",
                "Настроить следующую оплату можно только для активной аренды.",
                409);
        }

        if (paymentMethod is { } methodType)
        {
            rental.PaymentMethodType = methodType;
        }

        rental.LinkMethodOnNextPayment = linkMethodOnNextPayment;
        await rentals.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated next-payment settings for rental {RentalId}: paymentMethod={PaymentMethod}, linkMethodOnNextPayment={LinkMethodOnNextPayment}.",
            rental.Id,
            rental.PaymentMethodType,
            rental.LinkMethodOnNextPayment);

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);
        return await ToViewAsync(rental, payment, cancellationToken);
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
        return rental is null
            ? null
            : await ToViewAsync(rental, payment, cancellationToken);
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
            await MarkPaymentSucceededAsync(
                rental,
                payment,
                BuildSandboxConfirmedState(payment),
                cancellationToken);
        }

        return await ToViewAsync(rental, payment, cancellationToken);
    }

    public async Task<bool> ProcessPaymentNotificationAsync(
        TBankPaymentNotification notification,
        CancellationToken cancellationToken = default)
    {
        var notificationType = notification.NotificationType?.Trim().ToUpperInvariant();
        _logger.LogInformation(
            "Processing T-Bank notification: type={NotificationType}, status={Status}, orderId={OrderId}, paymentId={PaymentId}, hasRebillId={HasRebillId}, hasCardId={HasCardId}, hasPan={HasPan}, hasAccountToken={HasAccountToken}, hasRequestKey={HasRequestKey}.",
            notificationType,
            notification.Status,
            notification.OrderId,
            notification.PaymentId,
            !string.IsNullOrWhiteSpace(notification.RebillId),
            !string.IsNullOrWhiteSpace(notification.CardId),
            !string.IsNullOrWhiteSpace(notification.Pan),
            !string.IsNullOrWhiteSpace(notification.AccountToken),
            !string.IsNullOrWhiteSpace(notification.RequestKey));

        if (notificationType == "LINKACCOUNT")
        {
            return await ProcessSbpAccountLinkNotificationAsync(
                notification,
                cancellationToken);
        }

        if (!TryParseOrderId(notification.OrderId, out var paymentId))
        {
            if (!string.IsNullOrWhiteSpace(notification.RequestKey))
            {
                return await ProcessSbpAccountLinkNotificationAsync(
                    notification,
                    cancellationToken);
            }

            _logger.LogWarning(
                "T-Bank notification ignored: invalid OrderId {OrderId}.",
                notification.OrderId);
            return false;
        }

        var payment = await rentals.GetPaymentAsync(paymentId, cancellationToken);
        if (payment is null)
        {
            _logger.LogWarning(
                "T-Bank notification ignored: payment {PaymentId} not found (providerPaymentId={ProviderPaymentId}).",
                paymentId,
                notification.PaymentId);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(notification.PaymentId) &&
            !string.IsNullOrWhiteSpace(payment.ProviderTxId) &&
            !string.Equals(
                payment.ProviderTxId,
                notification.PaymentId,
                StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "T-Bank notification ignored: provider payment id mismatch for payment {PaymentId} (stored={StoredProviderPaymentId}, incoming={IncomingProviderPaymentId}).",
                paymentId,
                payment.ProviderTxId,
                notification.PaymentId);
            return false;
        }

        var rental = await rentals.GetRentalAsync(payment.RentalId, cancellationToken);
        if (rental is null)
        {
            _logger.LogWarning(
                "T-Bank notification ignored: rental {RentalId} not found for payment {PaymentId}.",
                payment.RentalId,
                paymentId);
            return false;
        }

        var status = notification.Status?.Trim().ToUpperInvariant();
        var failed = IsFailedProviderStatus(status);
        var state = new TBankPaymentState(
            notification.PaymentId ?? payment.ProviderTxId ?? payment.Id.ToString("N"),
            status ?? string.Empty,
            Confirmed: status == "CONFIRMED",
            Failed: failed,
            RebillId: notification.RebillId,
            CardMask: notification.Pan,
            CardBrand: notification.CardType,
            CardId: notification.CardId,
            AccountToken: notification.AccountToken,
            RequestKey: notification.RequestKey ?? payment.SbpRequestKey);

        if (status == "AUTHORIZED")
        {
            if (payment.Kind == PaymentKind.Penalty)
            {
                // Penalty collection is separate from recurring payments, so no
                // payment method is saved from a penalty authorization.
                _logger.LogInformation(
                    "T-Bank notification AUTHORIZED ignored for penalty payment {PaymentId}.",
                    payment.Id);
                return true;
            }

            if (payment.Status == PaymentStatus.Pending ||
                (payment.Status == PaymentStatus.Succeeded && !HasLinkedMethod(payment)))
            {
                await AttachPaymentMethodAsync(payment, state, cancellationToken);
                await rentals.SaveChangesAsync(cancellationToken);
            }
            else
            {
                _logger.LogInformation(
                    "T-Bank notification AUTHORIZED skipped for payment {PaymentId}: paymentStatus={PaymentStatus}, methodLinked={MethodLinked}.",
                    payment.Id,
                    payment.Status,
                    HasLinkedMethod(payment));
            }

            return true;
        }

        if (status == "CONFIRMED")
        {
            await MarkPaymentSucceededAsync(rental, payment, state, cancellationToken);
            return true;
        }

        if (failed && payment.Status == PaymentStatus.Pending)
        {
            await MarkPaymentFailedAsync(rental, payment, cancellationToken);
        }

        return true;
    }

    private async Task<bool> ProcessSbpAccountLinkNotificationAsync(
        TBankPaymentNotification notification,
        CancellationToken cancellationToken)
    {
        Payment? payment = null;
        if (!string.IsNullOrWhiteSpace(notification.RequestKey))
        {
            payment = await rentals.GetPaymentBySbpRequestKeyAsync(
                notification.RequestKey,
                cancellationToken);
        }

        if (payment is null &&
            TryParseOrderId(notification.OrderId, out var orderPaymentId))
        {
            payment = await rentals.GetPaymentAsync(orderPaymentId, cancellationToken);
        }

        if (payment is null)
        {
            _logger.LogWarning(
                "T-Bank SBP account-link notification ignored: payment not found (requestKey={HasRequestKey}, orderId={OrderId}).",
                !string.IsNullOrWhiteSpace(notification.RequestKey),
                notification.OrderId);
            return false;
        }

        var status = notification.Status?.Trim().ToUpperInvariant();
        if (!IsFailedProviderStatus(status) &&
            !string.IsNullOrWhiteSpace(notification.AccountToken))
        {
            await AttachSbpPaymentMethodAsync(
                payment,
                notification.AccountToken,
                cancellationToken);
            await rentals.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "T-Bank SBP account-link notification linked method for payment {PaymentId}.",
                payment.Id);
        }
        else
        {
            _logger.LogWarning(
                "T-Bank SBP account-link notification did not link a method for payment {PaymentId}: status={Status}, hasAccountToken={HasAccountToken}.",
                payment.Id,
                status,
                !string.IsNullOrWhiteSpace(notification.AccountToken));
        }

        return true;
    }

    public async Task<RentalDealView?> FinishAsync(
        FinishRentalDealCommand command,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        var rental = await rentals.GetRentalAsync(command.RentalId, cancellationToken);
        if (rental is null)
        {
            return null;
        }

        if (rental.Status != RentalStatus.Active)
        {
            throw new RentalDealException(
                "rental_not_active",
                "Завершить можно только активную аренду.",
                409);
        }

        EnsureParentalConsentAvailable(rental, GetBusinessToday());

        if (command.ActualReturnDate > GetBusinessToday())
        {
            throw new RentalDealException(
                "invalid_return_date",
                "Дата возврата не может быть в будущем.");
        }

        if (command.ActualReturnDate < rental.StartDate)
        {
            throw new RentalDealException(
                "invalid_return_date",
                "Дата возврата не может быть раньше даты начала аренды.");
        }

        var returnCondition = (command.ReturnCondition ?? string.Empty).Trim();
        if (returnCondition.Length == 0)
        {
            throw new RentalDealException(
                "return_condition_required",
                "Укажите состояние имущества при возврате.");
        }

        if (returnCondition.Length > MaxReturnTextLength)
        {
            throw new RentalDealException(
                "return_condition_too_long",
                $"Состояние имущества не должно превышать {MaxReturnTextLength} символов.");
        }

        var damageDescription = (command.DamageDescription ?? string.Empty).Trim();
        if (damageDescription.Length > MaxReturnTextLength)
        {
            throw new RentalDealException(
                "damage_description_too_long",
                $"Описание повреждений не должно превышать {MaxReturnTextLength} символов.");
        }

        if (GetReturnAct(rental) is not null)
        {
            throw new RentalDealException(
                "return_act_pending",
                "Акт возврата уже создан. Дождитесь подписания или обновите статус сделки.",
                409);
        }

        var passport = await passports.GetPassportDataAsync(rental.UserId, cancellationToken);
        var now = clock.GetUtcNow();
        var frameworkContract = await ResolveFrameworkContractReferenceAsync(
            rental.ContractDocumentId,
            rental,
            cancellationToken);
        var returnData = new ReturnActData(
            command.ActualReturnDate,
            command.ActualReturnTime,
            returnCondition,
            damageDescription);

        var documentData = BuildDocumentData(
            rental,
            rental.User,
            rental.Bike,
            passport,
            frameworkContract,
            returnData);
        var returnContent = await contractGenerator.RenderReturnActAsync(
            documentData,
            cancellationToken);

        var draft = await documents.CreateDraftAsync(
            new CreateDraftSignableDocumentCommand(
                rental.UserId,
                DocumentKind.ReturnAct,
                $"return-act-{documentData.ReturnActNumber}.pdf",
                returnContent),
            cancellationToken);

        if (draft is null)
        {
            return null;
        }

        SignableDocumentView submitted;
        try
        {
            submitted = await documents.SubmitAsync(
                draft.Document.Id,
                ipAddress,
                userAgent,
                cancellationToken) ?? draft;
        }
        catch
        {
            await documents.DeleteDraftAsync(draft.Document.Id, cancellationToken);
            throw;
        }

        var returnAct = new RentalAct
        {
            Id = Guid.NewGuid(),
            RentalId = rental.Id,
            ActType = ActType.Return,
            DocumentId = submitted.Document.Id,
            Document = submitted.Document,
            ActualReturnDate = command.ActualReturnDate,
            ActualReturnTime = command.ActualReturnTime,
            ReturnCondition = returnCondition,
            DamageDescription = damageDescription,
            CreatedAt = now
        };
        await rentals.AddRentalActAsync(returnAct, cancellationToken);
        rental.Acts.Add(returnAct);

        // The rental stays active, the bike stays reserved and recurring payments are
        // paused (see TryProcessRenewalAsync) until the client signs the return act.
        await rentals.SaveChangesAsync(cancellationToken);
        // The actual return date caps the penalty range, so a pending penalty
        // payment created for a longer overdue period is now stale.
        await ReconcilePenaltyPaymentsAsync(rental, cancellationToken);

        var payment = await rentals.GetLatestPaymentAsync(rental.Id, cancellationToken);
        return await ToViewAsync(rental, payment, cancellationToken);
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

        if (rental.Status == RentalStatus.Active && GetReturnAct(rental) is not null)
        {
            throw new RentalDealException(
                "return_act_in_progress",
                "Нельзя отменить аренду: акт возврата уже создан.",
                409);
        }

        var payment = await rentals.GetLatestPaymentAsync(id, cancellationToken);
        var succeededPayment = await rentals.GetLatestSucceededPaymentAsync(
            id,
            cancellationToken);

        // Cancellation is only allowed while the deal is unpaid. Re-check the
        // provider first: the scheduled poller may not have caught a confirmation
        // that happened moments ago.
        if (succeededPayment is null &&
            payment is { Status: PaymentStatus.Pending } &&
            !string.IsNullOrWhiteSpace(payment.ProviderTxId))
        {
            TBankPaymentState? state;
            try
            {
                state = await tbank.GetStateAsync(payment.ProviderTxId, cancellationToken);
            }
            catch (TBankException exception) when (IsTransactionNotFound(exception))
            {
                // The payment was created by another terminal/configuration and
                // cannot be confirmed by the current provider account.
                state = null;
            }

            if (state is { Confirmed: true })
            {
                await MarkPaymentSucceededAsync(rental, payment, state, cancellationToken);
                succeededPayment = payment;
            }
            else if (state is { Failed: true })
            {
                payment.Status = PaymentStatus.Failed;
                await rentals.SaveChangesAsync(cancellationToken);
            }
        }

        if (succeededPayment is not null ||
            payment is { Status: PaymentStatus.Succeeded })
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
            rental.NextPaymentDue = null;
            rental.Bike.Status = BikeStatus.Available;

            if (rental.ParentalConsentDocument is { Status: DocumentStatus.Pending } consent &&
                await documents.ExpirePendingAsync(
                    consent.Id,
                    "rental_cancelled",
                    cancellationToken))
            {
                consent.Status = DocumentStatus.Expired;
                consent.ExpiresAt ??= clock.GetUtcNow();
            }
        }

        if (payment is { Status: PaymentStatus.Pending })
        {
            payment.Status = PaymentStatus.Failed;
        }

        var allPayments = await rentals.GetPaymentsAsync(id, cancellationToken);
        foreach (var pendingPenalty in allPayments.Where(item =>
                     item.Kind == PaymentKind.Penalty &&
                     item.Status == PaymentStatus.Pending))
        {
            pendingPenalty.Status = PaymentStatus.Failed;
        }

        await rentals.SaveChangesAsync(cancellationToken);

        return await ToViewAsync(rental, payment, cancellationToken);
    }

    public async Task<RentalRefreshResult> RefreshPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var paymentIds = await rentals.GetRentalsWithPendingPaymentsAsync(
            PendingBatchSize,
            cancellationToken);
        var today = GetBusinessToday();
        var signingIds = await rentals.GetRentalIdsWithPendingSigningAsync(
            today,
            PendingBatchSize,
            cancellationToken);
        var ids = paymentIds
            .Concat(signingIds)
            .Distinct()
            .ToList();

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

    public async Task<RentalRefreshResult> ProcessDueRenewalsAsync(
        CancellationToken cancellationToken = default)
    {
        var today = GetBusinessToday();
        var ids = await rentals.GetDueRenewalRentalIdsAsync(
            today,
            PendingBatchSize,
            cancellationToken);

        var succeeded = 0;
        var failed = 0;

        foreach (var id in ids)
        {
            try
            {
                var rental = await rentals.GetRentalAsync(id, cancellationToken);
                if (rental is null ||
                    rental.Status != RentalStatus.Active ||
                    rental.NextPaymentDue is not { } due ||
                    due > today)
                {
                    continue;
                }

                var payment = await TryProcessRenewalAsync(
                    rental,
                    due,
                    cancellationToken);

                if (payment?.Status == PaymentStatus.Succeeded)
                {
                    succeeded++;
                }
                else if (payment?.Status == PaymentStatus.Failed)
                {
                    failed++;
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
            }
        }

        return new RentalRefreshResult(ids.Count, succeeded, failed);
    }

    private async Task SyncSigningDocumentsAsync(
        Rental rental,
        CancellationToken cancellationToken)
    {
        var allDocuments = new List<SignableDocument>();
        if (rental.ParentalConsentDocument is not null)
        {
            allDocuments.Add(rental.ParentalConsentDocument);
        }

        allDocuments.Add(rental.ContractDocument);
        allDocuments.AddRange(
            rental.Acts
                .Where(act => act.Document is not null)
                .Select(act => act.Document!));

        foreach (var document in allDocuments.DistinctBy(item => item.Id))
        {
            if (document.Status != DocumentStatus.Pending)
            {
                continue;
            }

            var refreshed = await documents.RefreshAsync(document.Id, cancellationToken);
            if (refreshed is not null)
            {
                ApplyDocumentState(document, refreshed.Document);
            }
        }

        // A minor's contract and handover act are staged as drafts at creation
        // time and are sent to the renter only after the parental consent is signed
        // (or the renter is no longer a minor, so consent is not required anymore).
        var today = GetBusinessToday();
        if (rental.ParentalConsentDocumentId is null ||
            rental.Status != RentalStatus.Active ||
            !IsParentalConsentSatisfied(rental, today))
        {
            return;
        }

        if (rental.ContractDocument.Status == DocumentStatus.Draft)
        {
            var submittedContract = await documents.SubmitAsync(
                rental.ContractDocument.Id,
                null,
                null,
                cancellationToken);
            if (submittedContract is not null)
            {
                ApplyDocumentState(rental.ContractDocument, submittedContract.Document);
            }
        }

        foreach (var act in rental.Acts.Where(act =>
                     act.ActType == ActType.Handover &&
                     act.Document is { Status: DocumentStatus.Draft }))
        {
            var submittedAct = await documents.SubmitAsync(
                act.Document!.Id,
                null,
                null,
                cancellationToken);
            if (submittedAct is not null)
            {
                ApplyDocumentState(act.Document!, submittedAct.Document);
            }
        }
    }

    private async Task ApplyReturnActStateAsync(
        Rental rental,
        CancellationToken cancellationToken)
    {
        var returnAct = GetReturnAct(rental);
        if (returnAct is null)
        {
            return;
        }

        var document = returnAct.Document;
        if (document?.Status == DocumentStatus.Signed)
        {
            if (rental.Status == RentalStatus.Active)
            {
                rental.Status = RentalStatus.Finished;
                rental.EndedAt = clock.GetUtcNow();
                rental.NextPaymentDue = null;
                rental.Bike.Status = BikeStatus.Available;
            }

            return;
        }

        var now = clock.GetUtcNow();
        var createdAt = document?.CreatedAt ?? returnAct.CreatedAt;
        var timeout = TimeSpan.FromMinutes(
            Math.Max(1, options.ReturnActSigningTimeoutMinutes));
        var isExpired = now - createdAt >= timeout;

        var shouldRemove =
            document is null ||
            document.Status is DocumentStatus.Cancelled
                or DocumentStatus.Expired
                or DocumentStatus.Draft ||
            (document.Status == DocumentStatus.Pending && isExpired);

        if (!shouldRemove)
        {
            return;
        }

        if (document is { Status: DocumentStatus.Pending })
        {
            await documents.ExpirePendingAsync(
                document.Id,
                "return_act_signing_timeout",
                cancellationToken);
        }

        rentals.RemoveRentalAct(returnAct);
        rental.Acts.Remove(returnAct);
    }

    private Task<bool> ArePrimaryDocumentsSignedAsync(
        Rental rental,
        CancellationToken cancellationToken)
    {
        if (!IsParentalConsentSatisfied(rental, GetBusinessToday()))
        {
            return Task.FromResult(false);
        }

        if (rental.ContractDocument?.Status != DocumentStatus.Signed)
        {
            return Task.FromResult(false);
        }

        var handoverDocument = GetHandoverAct(rental)?.Document;
        return Task.FromResult(
            handoverDocument is null || handoverDocument.Status == DocumentStatus.Signed);
    }

    private async Task<Payment?> CreateInitialPaymentAsync(
        Rental rental,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var periodStart = rental.StartDate;
        var periodEnd = periodStart.AddDays(rental.TermDays - 1);
        var amountKop = CalculatePeriodAmount(rental);
        var methodType = rental.PaymentMethodType;
        var contractNumber = (await ResolveFrameworkContractReferenceAsync(
            rental.ContractDocumentId,
            rental,
            cancellationToken)).Number;
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = rental.UserId,
            RentalId = rental.Id,
            MethodType = methodType,
            Kind = PaymentKind.Daily,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            AmountKop = amountKop,
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };

        if (!await rentals.TryAddPaymentAsync(payment, cancellationToken))
        {
            return await rentals.GetPaymentForPeriodAsync(
                rental.Id,
                periodStart,
                cancellationToken);
        }

        try
        {
            var session = await tbank.InitAsync(
                BuildInitRequest(
                    payment,
                    methodType,
                    $"Прокат велосипеда «{rental.Bike.Name}» на {rental.TermDays} сут. по договору {contractNumber}.",
                    recurrent: true,
                    customerKey: methodType == PaymentMethodType.Card
                        ? rental.UserId.ToString("N")
                        : null,
                    operationInitiatorType: methodType == PaymentMethodType.Card ? "1" : null),
                cancellationToken);

            payment.ProviderTxId = session.PaymentId;
            if (methodType == PaymentMethodType.Sbp)
            {
                await AttachSbpQrAsync(payment, cancellationToken);
            }
            else
            {
                payment.PaymentUrl = session.PaymentUrl;
            }

            await rentals.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await RemoveUnstartedPaymentAsync(payment);
            throw;
        }

        return payment;
    }

    private async Task RefreshPaymentStateAsync(
        Rental rental,
        Payment payment,
        CancellationToken cancellationToken)
    {
        TBankPaymentState? state;
        try
        {
            state = await tbank.GetStateAsync(payment.ProviderTxId!, cancellationToken);
        }
        catch (TBankException exception) when (IsTransactionNotFound(exception))
        {
            // A pending payment unknown to the current terminal cannot be
            // confirmed anymore. Mark it failed so the customer/admin can retry
            // the period with a fresh payment instead of getting a permanent 502.
            await MarkPaymentFailedAsync(rental, payment, cancellationToken);
            return;
        }

        if (state is null)
        {
            return;
        }

        if (state.Confirmed)
        {
            await MarkPaymentSucceededAsync(rental, payment, state, cancellationToken);
        }
        else if (state.Failed)
        {
            await MarkPaymentFailedAsync(rental, payment, cancellationToken);
        }
    }

    private static bool IsTransactionNotFound(TBankException exception)
    {
        if (!string.Equals(exception.ProviderErrorCode, "8", StringComparison.Ordinal))
        {
            return false;
        }

        var details = exception.ProviderDetails;
        if (!string.IsNullOrWhiteSpace(details))
        {
            return details.Contains("не найдена", StringComparison.OrdinalIgnoreCase);
        }

        return exception.Message.Contains(
            "Неверный статус транзакции",
            StringComparison.OrdinalIgnoreCase);
    }

    private async Task MarkPaymentSucceededAsync(
        Rental rental,
        Payment payment,
        TBankPaymentState state,
        CancellationToken cancellationToken)
    {
        payment.Status = PaymentStatus.Succeeded;
        payment.PaidAt ??= clock.GetUtcNow();

        if (payment.Kind == PaymentKind.Penalty)
        {
            // Paying a penalty neither renews the rental nor links a recurring
            // payment method.
            await rentals.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Penalty payment {PaymentId} marked succeeded (providerPaymentId={ProviderPaymentId}, amountKop={AmountKop}).",
                payment.Id,
                payment.ProviderTxId,
                payment.AmountKop);
            return;
        }

        await AttachPaymentMethodAsync(payment, state, cancellationToken);

        if (payment.PeriodEnd is { } periodEnd)
        {
            rental.NextPaymentDue = periodEnd.AddDays(1);
        }

        await rentals.SaveChangesAsync(cancellationToken);
        // A paid/extended rental period may reduce or clear accrued penalty days.
        await ReconcilePenaltyPaymentsAsync(rental, cancellationToken);

        _logger.LogInformation(
            "Payment {PaymentId} marked succeeded (providerPaymentId={ProviderPaymentId}, methodType={MethodType}, methodLinked={MethodLinked}, hasRebillId={HasRebillId}, hasAccountToken={HasAccountToken}).",
            payment.Id,
            payment.ProviderTxId,
            payment.MethodType,
            HasLinkedMethod(payment),
            !string.IsNullOrWhiteSpace(state.RebillId),
            !string.IsNullOrWhiteSpace(state.AccountToken));
    }

    private static bool HasLinkedMethod(Payment payment)
        => payment.MethodId is not null &&
           payment.Method is { Token: not null } &&
           !string.IsNullOrWhiteSpace(payment.Method.Token);

    private static bool IsFailedProviderStatus(string? status)
        => status is "REJECTED"
            or "CANCELED"
            or "CANCELLED"
            or "AUTH_FAIL"
            or "DEADLINE_EXPIRED";

    private static bool TryParseOrderId(string? orderId, out Guid paymentId)
    {
        if (string.IsNullOrWhiteSpace(orderId))
        {
            paymentId = Guid.Empty;
            return false;
        }

        var value = orderId.Trim();
        return Guid.TryParseExact(value, "N", out paymentId) ||
               Guid.TryParse(value, out paymentId);
    }

    private async Task AttachSbpQrAsync(
        Payment payment,
        CancellationToken cancellationToken)
    {
        var qr = await tbank.GetQrAsync(payment.ProviderTxId!, cancellationToken);
        payment.PaymentUrl = qr.Payload;
        payment.SbpRequestKey = qr.RequestKey;
    }

    private static TBankInitRequest BuildInitRequest(
        Payment payment,
        PaymentMethodType methodType,
        string description,
        bool recurrent,
        string? customerKey,
        string? operationInitiatorType)
    {
        var limitedDescription = LimitDescription(description);
        if (methodType == PaymentMethodType.Sbp)
        {
            return new TBankInitRequest(
                payment.Id,
                payment.AmountKop,
                limitedDescription,
                Recurrent: recurrent,
                Method: TBankPaymentMethod.Sbp);
        }

        return new TBankInitRequest(
            payment.Id,
            payment.AmountKop,
            limitedDescription,
            Recurrent: recurrent,
            CustomerKey: customerKey,
            OperationInitiatorType: operationInitiatorType,
            Method: TBankPaymentMethod.Card);
    }

    private static string LimitDescription(string value)
        => value.Length <= MaxProviderDescriptionLength
            ? value
            : $"{value[..(MaxProviderDescriptionLength - 1)]}…";

    private TBankPaymentState BuildSandboxConfirmedState(Payment payment)
    {
        if (payment.MethodType == PaymentMethodType.Sbp)
        {
            return new TBankPaymentState(
                payment.ProviderTxId ?? payment.Id.ToString("N"),
                "CONFIRMED",
                Confirmed: true,
                Failed: false,
                AccountToken: $"sandbox-sbp-{payment.Id:N}",
                RequestKey: payment.SbpRequestKey);
        }

        return new TBankPaymentState(
            payment.ProviderTxId ?? payment.Id.ToString("N"),
            "CONFIRMED",
            Confirmed: true,
            Failed: false,
            RebillId: $"sandbox-{payment.Id:N}",
            CardMask: "0000 **** **** 0000");
    }

    private async Task AttachPaymentMethodAsync(
        Payment payment,
        TBankPaymentState state,
        CancellationToken cancellationToken)
    {
        if (payment.Kind == PaymentKind.Penalty)
        {
            // Penalty collection must never save or replace recurring methods.
            return;
        }
        _logger.LogInformation(
            "Linking payment method for payment {PaymentId}: methodType={MethodType}, hasRebillId={HasRebillId}, hasCardId={HasCardId}, hasPan={HasPan}, hasAccountToken={HasAccountToken}, hasRequestKey={HasRequestKey}.",
            payment.Id,
            payment.MethodType,
            !string.IsNullOrWhiteSpace(state.RebillId),
            !string.IsNullOrWhiteSpace(state.CardId),
            !string.IsNullOrWhiteSpace(state.CardMask),
            !string.IsNullOrWhiteSpace(state.AccountToken),
            !string.IsNullOrWhiteSpace(state.RequestKey));

        if (payment.MethodType == PaymentMethodType.Sbp)
        {
            await AttachSbpMethodFromStateAsync(payment, state, cancellationToken);
            return;
        }

        if (payment.Method is { } current &&
            !string.IsNullOrWhiteSpace(current.Token) &&
            (string.IsNullOrWhiteSpace(state.RebillId) ||
             string.Equals(current.Token, state.RebillId, StringComparison.Ordinal)))
        {
            UpdateMethodDetails(current, state);
            payment.MethodId = current.Id;
            _logger.LogInformation(
                "Payment {PaymentId} already has card method {MethodId} linked.",
                payment.Id,
                current.Id);
            return;
        }

        var rebillId = state.RebillId;
        var cardMask = state.CardMask;
        var cardBrand = state.CardBrand;

        if (string.IsNullOrWhiteSpace(rebillId))
        {
            _logger.LogInformation(
                "No RebillId in provider state for payment {PaymentId}; querying saved cards for customer {CustomerKey}.",
                payment.Id,
                payment.UserId.ToString("N"));
            var card = await FindSavedCardAsync(payment, state, cancellationToken);
            if (card is null)
            {
                _logger.LogWarning(
                    "Payment {PaymentId} succeeded but no saved card could be matched; method is not linked yet.",
                    payment.Id);
                return;
            }

            rebillId = card.RebillId;
            cardMask ??= card.Pan;
            cardBrand ??= card.CardType;
        }

        if (string.IsNullOrWhiteSpace(rebillId))
        {
            _logger.LogWarning(
                "Payment {PaymentId} succeeded but RebillId is empty; method is not linked yet.",
                payment.Id);
            return;
        }

        var method = await rentals.GetPaymentMethodByTokenAsync(
            payment.UserId,
            PaymentProvider,
            rebillId,
            cancellationToken);

        if (method is null)
        {
            method = new PaymentMethod
            {
                Id = Guid.NewGuid(),
                UserId = payment.UserId,
                Provider = PaymentProvider,
                MethodType = PaymentMethodType.Card,
                Token = rebillId,
                CardMask = cardMask,
                CardBrand = cardBrand,
                IsDefault = true,
                CreatedAt = clock.GetUtcNow()
            };
            await rentals.AddPaymentMethodAsync(method, cancellationToken);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(cardMask))
            {
                method.CardMask = cardMask;
            }

            if (!string.IsNullOrWhiteSpace(cardBrand))
            {
                method.CardBrand = cardBrand;
            }
        }

        payment.MethodId = method.Id;
        payment.Method = method;
        _logger.LogInformation(
            "Linked card method {MethodId} to payment {PaymentId} (cardBrand={CardBrand}, hasCardMask={HasCardMask}).",
            method.Id,
            payment.Id,
            cardBrand,
            !string.IsNullOrWhiteSpace(cardMask));
    }

    private async Task AttachSbpMethodFromStateAsync(
        Payment payment,
        TBankPaymentState state,
        CancellationToken cancellationToken)
    {
        var token = state.AccountToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            var requestKey = !string.IsNullOrWhiteSpace(state.RequestKey)
                ? state.RequestKey
                : payment.SbpRequestKey;
            if (!string.IsNullOrWhiteSpace(requestKey))
            {
                try
                {
                    var link = await tbank.GetAddAccountQrStateAsync(
                        requestKey,
                        cancellationToken);
                    if (link is { Active: true } &&
                        !string.IsNullOrWhiteSpace(link.AccountToken))
                    {
                        token = link.AccountToken;
                    }
                    else
                    {
                        _logger.LogWarning(
                            "T-Bank SBP account link is not active for payment {PaymentId}: status={Status}, hasAccountToken={HasAccountToken}.",
                            payment.Id,
                            link?.Status,
                            !string.IsNullOrWhiteSpace(link?.AccountToken));
                    }
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // A temporary provider failure must not prevent recording the
                    // confirmed payment; the poller retries linking on later ticks.
                    _logger.LogWarning(
                        exception,
                        "T-Bank GetAddAccountQrState failed while linking payment {PaymentId}; will retry.",
                        payment.Id);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogWarning(
                "Payment {PaymentId} has no SBP AccountToken; method is not linked yet.",
                payment.Id);
            return;
        }

        await AttachSbpPaymentMethodAsync(payment, token, cancellationToken);
        _logger.LogInformation(
            "Linked SBP method {MethodId} to payment {PaymentId}.",
            payment.MethodId,
            payment.Id);
    }

    private async Task AttachSbpPaymentMethodAsync(
        Payment payment,
        string accountToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(accountToken) ||
            payment.Kind == PaymentKind.Penalty)
        {
            return;
        }

        if (payment.Method is { MethodType: PaymentMethodType.Sbp } current &&
            string.Equals(current.Token, accountToken, StringComparison.Ordinal))
        {
            payment.MethodId = current.Id;
            payment.MethodType = PaymentMethodType.Sbp;
            return;
        }

        var method = await rentals.GetPaymentMethodByTokenAsync(
            payment.UserId,
            PaymentProvider,
            accountToken,
            cancellationToken);

        if (method is null)
        {
            method = new PaymentMethod
            {
                Id = Guid.NewGuid(),
                UserId = payment.UserId,
                Provider = PaymentProvider,
                MethodType = PaymentMethodType.Sbp,
                Token = accountToken,
                IsDefault = true,
                CreatedAt = clock.GetUtcNow()
            };
            await rentals.AddPaymentMethodAsync(method, cancellationToken);
        }
        else
        {
            method.MethodType = PaymentMethodType.Sbp;
        }

        payment.MethodId = method.Id;
        payment.Method = method;
        payment.MethodType = PaymentMethodType.Sbp;
    }

    private static void UpdateMethodDetails(PaymentMethod method, TBankPaymentState state)
    {
        if (!string.IsNullOrWhiteSpace(state.CardMask))
        {
            method.CardMask = state.CardMask;
        }

        if (!string.IsNullOrWhiteSpace(state.CardBrand))
        {
            method.CardBrand = state.CardBrand;
        }
    }

    private async Task<TBankCard?> FindSavedCardAsync(
        Payment payment,
        TBankPaymentState state,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<TBankCard> cards;
        try
        {
            cards = await tbank.GetCardsAsync(
                payment.UserId.ToString("N"),
                cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // A temporary provider failure must not prevent recording the
            // confirmed payment; the poller retries linking on later ticks.
            _logger.LogWarning(
                exception,
                "T-Bank GetCardList failed while linking payment {PaymentId}; will retry.",
                payment.Id);
            return null;
        }

        var active = cards
            .Where(card =>
                !string.IsNullOrWhiteSpace(card.RebillId) &&
                (string.IsNullOrWhiteSpace(card.Status) ||
                 string.Equals(card.Status.Trim(), "A", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        _logger.LogInformation(
            "T-Bank GetCardList for payment {PaymentId}: totalCards={TotalCards}, activeCards={ActiveCards}, statuses={Statuses}.",
            payment.Id,
            cards.Count,
            active.Count,
            string.Join(",", cards.Select(card => card.Status ?? "<null>")));

        if (active.Count == 0)
        {
            _logger.LogWarning(
                "No active saved cards with RebillId found for payment {PaymentId}.",
                payment.Id);
            return null;
        }

        if (!string.IsNullOrWhiteSpace(state.CardId))
        {
            var byId = active.FirstOrDefault(card =>
                string.Equals(card.CardId, state.CardId, StringComparison.Ordinal));
            if (byId is not null)
            {
                _logger.LogInformation(
                    "Matched saved card {CardId} for payment {PaymentId} by CardId.",
                    byId.CardId,
                    payment.Id);
                return byId;
            }
        }

        if (!string.IsNullOrWhiteSpace(state.CardMask))
        {
            var normalizedMask = NormalizeCardMask(state.CardMask);
            var byMask = active.FirstOrDefault(card =>
                !string.IsNullOrWhiteSpace(card.Pan) &&
                string.Equals(
                    NormalizeCardMask(card.Pan),
                    normalizedMask,
                    StringComparison.OrdinalIgnoreCase));
            if (byMask is not null)
            {
                _logger.LogInformation(
                    "Matched saved card {CardId} for payment {PaymentId} by card mask.",
                    byMask.CardId,
                    payment.Id);
                return byMask;
            }
        }

        if (active.Count == 1)
        {
            _logger.LogInformation(
                "Matched the only active saved card {CardId} for payment {PaymentId}.",
                active[0].CardId,
                payment.Id);
            return active[0];
        }

        // If the same card was bound several times, any of its tokens works.
        var distinctPans = active
            .Select(card => NormalizeCardMask(card.Pan))
            .Where(pan => !string.IsNullOrWhiteSpace(pan))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (distinctPans.Count == 1)
        {
            _logger.LogInformation(
                "Matched saved card {CardId} for payment {PaymentId}: all active cards share one card mask.",
                active[0].CardId,
                payment.Id);
            return active[0];
        }

        _logger.LogWarning(
            "Could not choose a saved card for payment {PaymentId}: activeCards={ActiveCards}, distinctCardMasks={DistinctCardMasks}.",
            payment.Id,
            active.Count,
            distinctPans.Count);
        return null;
    }

    private static string NormalizeCardMask(string? value)
        => (value ?? string.Empty).Replace(" ", string.Empty).Trim();

    private async Task MarkPaymentFailedAsync(
        Rental rental,
        Payment payment,
        CancellationToken cancellationToken)
    {
        payment.Status = PaymentStatus.Failed;

        // A failed payment keeps the rental active and the bike reserved so the
        // customer can retry the same period with a fresh payment link. The
        // administrator can still cancel the unpaid deal explicitly. A failed
        // penalty payment likewise leaves the accrued penalty payable.
        await rentals.SaveChangesAsync(cancellationToken);
    }

    private async Task RefreshPendingPenaltyPaymentsAsync(
        Rental rental,
        CancellationToken cancellationToken)
    {
        var payments = await rentals.GetPaymentsAsync(rental.Id, cancellationToken);
        var pending = payments
            .Where(payment =>
                payment.Kind == PaymentKind.Penalty &&
                payment.Status == PaymentStatus.Pending &&
                !string.IsNullOrWhiteSpace(payment.ProviderTxId))
            .ToList();

        foreach (var payment in pending)
        {
            await RefreshPaymentStateAsync(rental, payment, cancellationToken);
        }
    }

    private async Task ReconcilePenaltyPaymentsAsync(
        Rental rental,
        CancellationToken cancellationToken)
    {
        var payments = await rentals.GetPaymentsAsync(rental.Id, cancellationToken);
        var penalty = CalculatePenalty(rental, payments, GetBusinessToday());
        var stale = payments
            .Where(payment =>
                payment.Kind == PaymentKind.Penalty &&
                payment.Status == PaymentStatus.Pending)
            .Where(payment =>
                penalty is null ||
                !penalty.IsFixed ||
                penalty.OutstandingDays <= 0 ||
                penalty.OutstandingStart is not { } outstandingStart ||
                payment.PeriodStart != outstandingStart ||
                payment.PeriodEnd != penalty.PeriodEnd ||
                payment.AmountKop != penalty.OutstandingAmountKop)
            .ToList();

        if (stale.Count == 0)
        {
            return;
        }

        foreach (var payment in stale)
        {
            payment.Status = PaymentStatus.Failed;
        }

        await rentals.SaveChangesAsync(cancellationToken);
    }

    private PenaltyCalculation? CalculatePenalty(
        Rental rental,
        IReadOnlyList<Payment> payments,
        DateOnly today)
    {
        if (rental.Status == RentalStatus.Cancelled)
        {
            return null;
        }

        var succeededDaily = payments
            .Where(payment =>
                payment.Kind == PaymentKind.Daily &&
                payment.Status == PaymentStatus.Succeeded &&
                payment.PeriodStart is not null &&
                payment.PeriodEnd is not null)
            .OrderBy(payment => payment.PeriodStart)
            .ThenBy(payment => payment.PeriodEnd)
            .ThenBy(payment => payment.PaidAt ?? payment.CreatedAt)
            .ToList();
        if (succeededDaily.Count == 0)
        {
            return null;
        }

        var fixedIntervals = new List<PenaltyInterval>();
        DateOnly? coveredUntil = null;
        foreach (var payment in succeededDaily)
        {
            var periodStart = payment.PeriodStart!.Value;
            var periodEnd = payment.PeriodEnd!.Value;
            if (periodEnd < periodStart)
            {
                continue;
            }

            if (coveredUntil is null)
            {
                coveredUntil = periodEnd;
                continue;
            }

            if (periodStart <= coveredUntil.Value)
            {
                if (periodEnd > coveredUntil.Value)
                {
                    coveredUntil = periodEnd;
                }

                continue;
            }

            var dueStart = coveredUntil.Value.AddDays(1);
            var paidOn = payment.PaidAt is { } paidAt
                ? DateOnly.FromDateTime(GetBusinessTime(paidAt).DateTime)
                : DateOnly.FromDateTime(GetBusinessTime(payment.CreatedAt).DateTime);
            var lateEnd = paidOn.AddDays(-1);
            if (lateEnd >= dueStart)
            {
                fixedIntervals.Add(new PenaltyInterval(dueStart, lateEnd));
            }

            coveredUntil = periodEnd;
        }

        PenaltyInterval? openInterval = null;
        if (coveredUntil is { } paidThrough)
        {
            var firstUnpaid = paidThrough.AddDays(1);
            if (rental.Status == RentalStatus.Finished)
            {
                var returnAct = GetReturnAct(rental);
                DateOnly returnDate;
                if (returnAct?.ActualReturnDate is { } actualReturnDate)
                {
                    returnDate = actualReturnDate;
                }
                else if (rental.EndedAt is { } endedAt)
                {
                    returnDate = DateOnly.FromDateTime(GetBusinessTime(endedAt).DateTime);
                }
                else
                {
                    returnDate = today;
                }

                if (returnDate > today)
                {
                    returnDate = today;
                }

                if (returnDate >= firstUnpaid)
                {
                    fixedIntervals.Add(new PenaltyInterval(firstUnpaid, returnDate));
                }
            }
            else if (rental.Status == RentalStatus.Active)
            {
                var returnAct = GetReturnAct(rental);
                var end = returnAct?.ActualReturnDate ?? today;
                if (end > today)
                {
                    end = today;
                }

                if (end >= firstUnpaid)
                {
                    openInterval = new PenaltyInterval(firstUnpaid, end);
                }
            }
        }

        var intervals = fixedIntervals.ToList();
        if (openInterval is { } open)
        {
            intervals.Add(open);
        }

        var merged = MergeIntervals(intervals);
        if (merged.Count == 0)
        {
            return null;
        }

        var accruedDays = merged.Sum(interval => interval.Days);
        long succeededPenaltyAmount = 0;
        Payment? latestSucceededPenalty = null;
        foreach (var payment in payments.Where(payment =>
                     payment.Kind == PaymentKind.Penalty &&
                     payment.Status == PaymentStatus.Succeeded))
        {
            succeededPenaltyAmount += Math.Max(0, payment.AmountKop);
            if (latestSucceededPenalty is null ||
                (payment.PaidAt ?? payment.CreatedAt) >=
                (latestSucceededPenalty.PaidAt ?? latestSucceededPenalty.CreatedAt))
            {
                latestSucceededPenalty = payment;
            }
        }

        var paidDays = (int)Math.Min(
            accruedDays,
            succeededPenaltyAmount / LateReturnPenaltyPerDayKop);
        var outstandingDays = Math.Max(0, accruedDays - paidDays);
        DateOnly? outstandingStart = null;
        if (outstandingDays > 0)
        {
            var skip = paidDays;
            foreach (var interval in merged)
            {
                if (skip >= interval.Days)
                {
                    skip -= interval.Days;
                    continue;
                }

                outstandingStart = interval.Start.AddDays(skip);
                break;
            }
        }

        return new PenaltyCalculation(
            merged[0].Start,
            merged[^1].End,
            accruedDays,
            paidDays,
            outstandingDays,
            outstandingStart,
            checked(accruedDays * LateReturnPenaltyPerDayKop),
            checked(paidDays * LateReturnPenaltyPerDayKop),
            checked(outstandingDays * LateReturnPenaltyPerDayKop),
            openInterval is null,
            latestSucceededPenalty);
    }

    private static List<PenaltyInterval> MergeIntervals(
        IEnumerable<PenaltyInterval> intervals)
    {
        var merged = new List<PenaltyInterval>();
        foreach (var interval in intervals
                     .Where(item => item.End >= item.Start)
                     .OrderBy(item => item.Start)
                     .ThenBy(item => item.End))
        {
            if (merged.Count == 0)
            {
                merged.Add(interval);
                continue;
            }

            var last = merged[^1];
            if (interval.Start <= last.End.AddDays(1))
            {
                if (interval.End > last.End)
                {
                    merged[^1] = new PenaltyInterval(last.Start, interval.End);
                }
            }
            else
            {
                merged.Add(interval);
            }
        }

        return merged;
    }

    private RentalPenaltyView? BuildPenaltyView(
        Rental rental,
        IReadOnlyList<Payment> payments,
        DateOnly today)
    {
        var penalty = CalculatePenalty(rental, payments, today);
        if (penalty is null)
        {
            return null;
        }

        Payment? relevant = null;
        string status;
        if (penalty.OutstandingDays > 0)
        {
            if (!penalty.IsFixed)
            {
                status = "accruing";
            }
            else
            {
                var matching = payments
                    .Where(payment =>
                        payment.Kind == PaymentKind.Penalty &&
                        payment.PeriodStart == penalty.OutstandingStart &&
                        payment.PeriodEnd == penalty.PeriodEnd &&
                        payment.AmountKop == penalty.OutstandingAmountKop)
                    .OrderByDescending(payment => payment.CreatedAt)
                    .ToList();
                var pending = matching.FirstOrDefault(payment =>
                    payment.Status == PaymentStatus.Pending);
                if (pending is not null)
                {
                    relevant = pending;
                    status = "pending";
                }
                else
                {
                    var failed = matching.FirstOrDefault(payment =>
                        payment.Status == PaymentStatus.Failed);
                    if (failed is not null)
                    {
                        relevant = failed;
                        status = "failed";
                    }
                    else
                    {
                        status = "none";
                    }
                }
            }
        }
        else
        {
            relevant = penalty.LatestSucceededPayment;
            status = "succeeded";
        }

        var paymentUrl = relevant is { Status: PaymentStatus.Pending }
            ? relevant.PaymentUrl
            : null;
        var paymentMethod = (relevant?.MethodType ?? rental.PaymentMethodType)
            .ToString()
            .ToLowerInvariant();

        return new RentalPenaltyView(
            penalty.AccruedDays,
            penalty.PaidDays,
            penalty.OutstandingDays,
            penalty.AccruedAmountKop,
            penalty.PaidAmountKop,
            penalty.OutstandingAmountKop,
            penalty.PeriodStart,
            penalty.PeriodEnd,
            relevant?.Id,
            status,
            paymentMethod,
            paymentUrl,
            string.IsNullOrWhiteSpace(paymentUrl)
                ? null
                : qrCodes.CreatePngDataUrl(paymentUrl),
            relevant?.PaidAt,
            penalty.IsFixed);
    }

    private async Task<Payment?> TryProcessRenewalAsync(
        Rental rental,
        DateOnly due,
        CancellationToken cancellationToken)
    {
        if (rental.Status != RentalStatus.Active ||
            rental.NextPaymentDue is not { } nextDue ||
            nextDue > due)
        {
            return null;
        }

        // A pending return act pauses recurring charges until it is signed (rental is
        // finalized) or expires and is removed.
        if (GetReturnAct(rental) is not null)
        {
            return null;
        }

        if (!IsParentalConsentSatisfied(rental, GetBusinessToday()))
        {
            return null;
        }

        if (!await ArePrimaryDocumentsSignedAsync(rental, cancellationToken))
        {
            return null;
        }

        var existing = await rentals.GetPaymentForPeriodAsync(
            rental.Id,
            due,
            cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var latestSucceeded = await rentals.GetLatestSucceededPaymentAsync(
            rental.Id,
            cancellationToken);
        var method = latestSucceeded?.Method;
        if (method is null || string.IsNullOrWhiteSpace(method.Token))
        {
            // No saved card/SBP account (for example, the terminal does not
            // support SBP autopayments or binding failed). Issue a regular
            // payment link/QR for the due period instead of leaving the rental
            // unpaid with no way to renew it.
            return await CreateRenewalPaymentAsync(rental, due, cancellationToken);
        }

        return await ChargeRenewalAsync(rental, due, method, cancellationToken);
    }

    private async Task<Payment?> CreateRenewalPaymentAsync(
        Rental rental,
        DateOnly due,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var methodType = rental.PaymentMethodType;
        var linkMethodOnNextPayment = rental.LinkMethodOnNextPayment;
        var contractNumber = (await ResolveFrameworkContractReferenceAsync(
            rental.ContractDocumentId,
            rental,
            cancellationToken)).Number;
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = rental.UserId,
            RentalId = rental.Id,
            MethodId = null,
            Method = null,
            MethodType = methodType,
            Kind = PaymentKind.Daily,
            PeriodStart = due,
            PeriodEnd = due.AddDays(rental.TermDays - 1),
            AmountKop = CalculatePeriodAmount(rental),
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };

        if (!await rentals.TryAddPaymentAsync(payment, cancellationToken))
        {
            return await rentals.GetPaymentForPeriodAsync(
                rental.Id,
                due,
                cancellationToken);
        }

        try
        {
            var session = await tbank.InitAsync(
                BuildInitRequest(
                    payment,
                    methodType,
                    $"Продление аренды «{rental.Bike.Name}» на {rental.TermDays} сут. по договору {contractNumber}.",
                    recurrent: linkMethodOnNextPayment,
                    customerKey: methodType == PaymentMethodType.Card && linkMethodOnNextPayment
                        ? rental.UserId.ToString("N")
                        : null,
                    operationInitiatorType: methodType == PaymentMethodType.Card
                        ? (linkMethodOnNextPayment ? "1" : "0")
                        : null),
                cancellationToken);

            payment.ProviderTxId = session.PaymentId;
            if (methodType == PaymentMethodType.Sbp)
            {
                await AttachSbpQrAsync(payment, cancellationToken);
            }
            else
            {
                payment.PaymentUrl = session.PaymentUrl;
            }

            if (linkMethodOnNextPayment)
            {
                rental.LinkMethodOnNextPayment = false;
            }

            await rentals.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await MarkUnchargedRenewalFailedAsync(payment);
            throw;
        }
        catch (Exception)
        {
            await MarkUnchargedRenewalFailedAsync(payment);
            return payment;
        }

        return payment;
    }

    private async Task<Payment?> ChargeRenewalAsync(
        Rental rental,
        DateOnly due,
        PaymentMethod method,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var methodType = method.MethodType;
        var contractNumber = (await ResolveFrameworkContractReferenceAsync(
            rental.ContractDocumentId,
            rental,
            cancellationToken)).Number;
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            UserId = rental.UserId,
            RentalId = rental.Id,
            MethodId = method.Id,
            Method = method,
            MethodType = methodType,
            Kind = PaymentKind.Daily,
            PeriodStart = due,
            PeriodEnd = due.AddDays(rental.TermDays - 1),
            AmountKop = CalculatePeriodAmount(rental),
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };

        // Persist the pending attempt before calling the bank and claim the
        // rental period with the unique active-payment index. A concurrent
        // refresh or poller will then reuse this attempt instead of charging again.
        if (!await rentals.TryAddPaymentAsync(payment, cancellationToken))
        {
            return await rentals.GetPaymentForPeriodAsync(
                rental.Id,
                due,
                cancellationToken);
        }

        try
        {
            var session = await tbank.InitAsync(
                BuildInitRequest(
                    payment,
                    methodType,
                    $"Продление аренды «{rental.Bike.Name}» на {rental.TermDays} сут. по договору {contractNumber}.",
                    recurrent: false,
                    customerKey: null,
                    operationInitiatorType: methodType == PaymentMethodType.Card ? "R" : null),
                cancellationToken);

            // Save the provider payment id before Charge: if the charge request
            // times out or the process is interrupted, GetState can still verify
            // whether money was actually taken.
            payment.ProviderTxId = session.PaymentId;
            await rentals.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // No Charge was sent yet, so the attempt can be closed as failed.
            await MarkUnchargedRenewalFailedAsync(payment);
            throw;
        }
        catch (Exception)
        {
            await MarkUnchargedRenewalFailedAsync(payment);
            return payment;
        }

        TBankPaymentState? state;
        try
        {
            state = methodType == PaymentMethodType.Sbp
                ? await tbank.ChargeQrAsync(
                    new TBankChargeQrRequest(payment.ProviderTxId!, method.Token),
                    cancellationToken)
                : await tbank.ChargeAsync(
                    new TBankChargeRequest(payment.ProviderTxId!, method.Token),
                    cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The charge was already sent; keep the pending payment with its
            // PaymentId so the poller can resolve the outcome via GetState.
            throw;
        }
        catch (Exception)
        {
            // Ambiguous outcome (timeout, network error, non-2xx): never mark
            // the payment failed blindly. Ask the provider for the real state.
            state = await TryGetRenewalStateAsync(payment, cancellationToken);
            if (state is null)
            {
                return payment;
            }
        }

        await ApplyRenewalChargeStateAsync(
            rental,
            payment,
            state,
            cancellationToken);
        return payment;
    }

    private async Task<TBankPaymentState?> TryGetRenewalStateAsync(
        Payment payment,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(payment.ProviderTxId))
        {
            return null;
        }

        try
        {
            return await tbank.GetStateAsync(payment.ProviderTxId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task ApplyRenewalChargeStateAsync(
        Rental rental,
        Payment payment,
        TBankPaymentState state,
        CancellationToken cancellationToken)
    {
        if (state.Confirmed)
        {
            payment.Status = PaymentStatus.Succeeded;
            payment.PaidAt ??= clock.GetUtcNow();
            if (payment.PeriodEnd is { } periodEnd)
            {
                rental.NextPaymentDue = periodEnd.AddDays(1);
            }
        }
        else if (state.Failed)
        {
            payment.Status = PaymentStatus.Failed;
        }

        await rentals.SaveChangesAsync(cancellationToken);
        if (state.Confirmed)
        {
            await ReconcilePenaltyPaymentsAsync(rental, cancellationToken);
        }
    }

    private async Task MarkUnchargedRenewalFailedAsync(Payment payment)
    {
        payment.Status = PaymentStatus.Failed;
        try
        {
            await rentals.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            // Preserve the original provider/request error.
        }
    }

    private async Task RemoveUnstartedPaymentAsync(Payment payment)
    {
        try
        {
            rentals.RemovePayment(payment);
            await rentals.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            // Preserve the original provider/request error.
        }
    }

    private RentalDocumentData BuildDocumentData(
        Rental rental,
        User user,
        Bike bike,
        PassportData? passport,
        FrameworkContractReference frameworkContract,
        ReturnActData? returnAct = null)
    {
        var periodStart = rental.StartDate;
        var periodEnd = periodStart.AddDays(rental.TermDays - 1);
        var rentalDocumentNumber = BuildContractNumber(rental.Id, rental.StartedAt);
        var batteries = rental.Batteries
            .OrderBy(battery => battery.Brand, StringComparer.OrdinalIgnoreCase)
            .ThenBy(battery => battery.Name, StringComparer.OrdinalIgnoreCase)
            .Select(battery => new ContractBatteryData(
                battery.Brand,
                battery.Name,
                battery.CompatibleModels,
                battery.DailyPriceKop,
                battery.ValueKop,
                battery.LossPenaltyKop,
                battery.Number,
                battery.Type))
            .ToList();

        ParentalConsentData? parentalConsent = null;
        if (rental.ParentFullName is not null &&
            rental.ParentPhone is not null &&
            rental.ParentalConsentValidUntil is { } consentValidUntil)
        {
            parentalConsent = new ParentalConsentData(
                BuildParentalConsentNumber(rental.Id, rental.StartedAt),
                DateOnly.FromDateTime(GetBusinessTime(rental.StartedAt).DateTime),
                rental.ParentFullName,
                rental.ParentPhone,
                consentValidUntil);
        }

        return new RentalDocumentData(
            ContractNumber: frameworkContract.Number,
            HandoverActNumber: BuildHandoverActNumber(rentalDocumentNumber),
            ReturnActNumber: BuildReturnActNumber(rentalDocumentNumber),
            ContractDate: frameworkContract.Date,
            RentalId: rental.Id,
            CustomerId: user.Id,
            CustomerFullName: BuildFullName(user),
            CustomerPhone: user.Phone,
            CustomerEmail: user.Email,
            CustomerBirthDate: user.BirthDate,
            PassportSeries: passport?.Series,
            PassportNumber: passport?.Number,
            PassportIssuedBy: passport?.IssuedBy,
            PassportIssueDate: passport?.IssueDate,
            PassportRegistration: passport?.RegistrationAddress,
            CustomerActualAddress: passport?.ActualAddress ?? passport?.RegistrationAddress,
            PeriodStart: periodStart,
            PeriodEnd: periodEnd,
            Days: rental.TermDays,
            BikeName: bike.Name,
            BikeInventoryNo: bike.InventoryNo,
            BikeSerialNo: bike.SerialNo,
            DailyPriceKop: rental.DailyPriceKop,
            TotalKop: CalculatePeriodAmount(rental),
            DepositKop: rental.DepositKop,
            BikeValueKop: bike.ValueKop,
            BikeLossPenaltyKop: bike.LossPenaltyKop,
            Charger: bike.Charger,
            ChargerValueKop: bike.ChargerValueKop,
            Batteries: batteries,
            Requisites: new ContractRequisites(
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
                options.MaterialLiabilityYearKop),
            Return: returnAct,
            ParentalConsent: parentalConsent);
    }

    private async Task<RentalDealView> ToViewAsync(
        Rental rental,
        Payment? payment,
        CancellationToken cancellationToken)
    {
        var contractDocument = rental.ContractDocument;
        var handoverDocument = GetHandoverAct(rental)?.Document;
        var returnAct = GetReturnAct(rental);
        var returnDocument = returnAct?.Document;
        var periodStart = payment?.PeriodStart ?? rental.StartDate;
        var periodEnd = payment?.PeriodEnd
            ?? rental.StartDate.AddDays(Math.Max(1, rental.TermDays) - 1);
        var succeededPayment = payment is { Status: PaymentStatus.Succeeded }
            ? payment
            : await rentals.GetLatestSucceededPaymentAsync(rental.Id, cancellationToken);
        var linkedMethod = succeededPayment?.Method;
        // T-Bank GetState returns a saved method token but may omit details
        // (card mask, bank name), so a token means autopayment is linked.
        var cardLinked = linkedMethod is not null &&
            !string.IsNullOrWhiteSpace(linkedMethod.Token);
        var cardMask = linkedMethod?.CardMask;
        var paymentMethod = (linkedMethod?.MethodType ?? rental.PaymentMethodType)
            .ToString()
            .ToLowerInvariant();
        var rentalPeriodStart = rental.StartDate;
        var rentalPeriodEnd = succeededPayment?.PeriodEnd ?? periodEnd;
        var paymentUrl = payment is { Status: PaymentStatus.Pending }
            ? payment.PaymentUrl
            : null;
        var batteries = rental.Batteries
            .OrderBy(battery => battery.Brand, StringComparer.OrdinalIgnoreCase)
            .ThenBy(battery => battery.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var allPayments = await rentals.GetPaymentsAsync(rental.Id, cancellationToken);
        var today = GetBusinessToday();
        var penalty = BuildPenaltyView(rental, allPayments, today);
        var consentDocument = rental.ParentalConsentDocument;
        var consentRequired = IsParentalConsentRequired(rental, today);

        return new RentalDealView(
            rental.Id,
            rental.UserId,
            BuildFullName(rental.User),
            rental.User.Phone,
            rental.BikeId,
            rental.Bike.Name,
            rental.Bike.InventoryNo,
            periodStart,
            periodEnd,
            rentalPeriodStart,
            rentalPeriodEnd,
            rental.TermDays,
            rental.DailyPriceKop,
            payment?.AmountKop ?? CalculatePeriodAmount(rental),
            rental.DepositKop,
            rental.StartedAt,
            rental.Status.ToString().ToLowerInvariant(),
            payment?.Id ?? Guid.Empty,
            payment?.Status.ToString().ToLowerInvariant() ?? "missing",
            paymentMethod,
            paymentUrl,
            string.IsNullOrWhiteSpace(paymentUrl)
                ? null
                : qrCodes.CreatePngDataUrl(paymentUrl),
            cardMask,
            cardLinked,
            rental.LinkMethodOnNextPayment,
            rental.NextPaymentDue,
            contractDocument?.Id ?? Guid.Empty,
            contractDocument?.Status.ToString().ToLowerInvariant() ?? "missing",
            contractDocument?.Status == DocumentStatus.Signed,
            handoverDocument?.Id,
            handoverDocument?.Status.ToString().ToLowerInvariant(),
            handoverDocument?.Status == DocumentStatus.Signed,
            consentDocument?.Id ?? rental.ParentalConsentDocumentId,
            consentDocument?.Status.ToString().ToLowerInvariant(),
            consentDocument?.Status == DocumentStatus.Signed,
            consentRequired,
            rental.ParentalConsentValidUntil,
            rental.ParentFullName,
            returnDocument?.Id,
            returnDocument?.Status.ToString().ToLowerInvariant(),
            returnDocument?.Status == DocumentStatus.Signed,
            returnAct?.ActualReturnDate,
            returnAct?.ActualReturnTime,
            returnAct?.ReturnCondition,
            returnAct?.DamageDescription,
            batteries
                .Select(battery => new RentalBatteryView(
                    battery.BatteryId,
                    battery.Brand,
                    battery.Name,
                    battery.Number,
                    battery.Type,
                    battery.CompatibleModels,
                    battery.DailyPriceKop,
                    battery.ValueKop,
                    battery.LossPenaltyKop))
                .ToList(),
            batteries.Sum(battery => battery.DailyPriceKop),
            penalty);
    }

    private static RentalAct? GetHandoverAct(Rental rental)
        => rental.Acts.FirstOrDefault(act => act.ActType == ActType.Handover);

    private static RentalAct? GetReturnAct(Rental rental)
        => rental.Acts.FirstOrDefault(act => act.ActType == ActType.Return);

    private static void ApplyDocumentState(
        SignableDocument target,
        SignableDocument source)
    {
        target.Status = source.Status;
        target.ExternalDocId = source.ExternalDocId;
        target.SignedAt = source.SignedAt;
        target.FileKey = source.FileKey;
        target.ContentHash = source.ContentHash;
    }

    private static bool IsInitialPayment(Rental rental, Payment payment)
        => payment.PeriodStart is not null && payment.PeriodStart == rental.StartDate;

    private static int CalculatePeriodAmount(Rental rental)
        => checked(
            (rental.DailyPriceKop +
             rental.Batteries.Sum(battery => battery.DailyPriceKop)) *
            Math.Max(1, rental.TermDays));

    private string BuildContractNumber(Guid rentalId, DateTimeOffset now)
        => $"ДП-{GetBusinessTime(now):yyyyMMdd}-{rentalId.ToString("N")[..8].ToUpperInvariant()}";

    private string BuildParentalConsentNumber(Guid rentalId, DateTimeOffset now)
        => $"СОГ-{GetBusinessTime(now):yyyyMMdd}-{rentalId.ToString("N")[..8].ToUpperInvariant()}";

    private FrameworkContractReference BuildFrameworkContractReference(Rental rental)
        => new(
            BuildContractNumber(rental.Id, rental.StartedAt),
            DateOnly.FromDateTime(GetBusinessTime(rental.StartedAt).DateTime));

    private async Task<FrameworkContractReference> ResolveFrameworkContractReferenceAsync(
        Guid contractDocumentId,
        Rental fallbackRental,
        CancellationToken cancellationToken)
    {
        if (contractDocumentId == Guid.Empty)
        {
            return BuildFrameworkContractReference(fallbackRental);
        }

        var sourceRental = await rentals.GetFirstRentalByContractDocumentAsync(
            contractDocumentId,
            cancellationToken);
        return BuildFrameworkContractReference(sourceRental ?? fallbackRental);
    }

    private DateOnly GetBusinessToday()
        => DateOnly.FromDateTime(GetBusinessTime(clock.GetUtcNow()).DateTime);

    private DateTimeOffset GetBusinessTime(DateTimeOffset value)
        => value.ToOffset(TimeSpan.FromMinutes(options.TimeZoneOffsetMinutes));

    private static string BuildHandoverActNumber(string contractNumber)
        => $"{contractNumber}/АП";

    private static string BuildReturnActNumber(string contractNumber)
        => $"{contractNumber}/АС";

    private static string BuildFullName(User user)
        => string.Join(
            " ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

    private static bool IsRenterUnderage(User user, DateOnly today)
        => user.BirthDate is { } birthDate && today < birthDate.AddYears(18);

    private static bool IsParentalConsentRequired(Rental rental, DateOnly today)
        => rental.ParentalConsentDocumentId is not null &&
           (rental.ParentalConsentValidUntil is not { } validUntil || today < validUntil);

    private static bool IsParentalConsentSatisfied(Rental rental, DateOnly today)
    {
        if (!IsParentalConsentRequired(rental, today))
        {
            return true;
        }

        return rental.ParentalConsentDocument is { Status: DocumentStatus.Signed };
    }

    private static void EnsureParentalConsentAvailable(Rental rental, DateOnly today)
    {
        if (IsParentalConsentSatisfied(rental, today))
        {
            return;
        }

        throw new RentalDealException(
            "parental_consent_required",
            "Для несовершеннолетнего арендатора требуется действующее согласие законного представителя.",
            409);
    }

    private async Task CleanupUnsavedConsentAsync(
        SignableDocument consent,
        CancellationToken cancellationToken)
    {
        if (consent.Status == DocumentStatus.Draft)
        {
            await documents.DeleteDraftAsync(consent.Id, cancellationToken);
            return;
        }

        if (consent.Status == DocumentStatus.Pending &&
            await documents.ExpirePendingAsync(
                consent.Id,
                "rental_creation_failed",
                cancellationToken))
        {
            consent.Status = DocumentStatus.Expired;
            consent.ExpiresAt ??= clock.GetUtcNow();
        }
    }

    private static string ValidateParentFullName(string? rawFullName)
    {
        var parts = (rawFullName ?? string.Empty)
            .Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            throw new RentalDealException(
                "parent_full_name_required",
                "Укажите ФИО законного представителя несовершеннолетнего арендатора.");
        }

        var fullName = string.Join(' ', parts);
        if (fullName.Length > 255)
        {
            throw new RentalDealException(
                "parent_full_name_too_long",
                "ФИО законного представителя не должно превышать 255 символов.");
        }

        if (parts.Length < 2)
        {
            throw new RentalDealException(
                "invalid_parent_full_name",
                "Укажите фамилию и имя законного представителя.");
        }

        return fullName;
    }

    private static string NormalizeParentPhone(string? rawPhone)
    {
        try
        {
            return PhoneNumber.Normalize(rawPhone);
        }
        catch (AuthException)
        {
            throw new RentalDealException(
                "invalid_parent_phone",
                "Укажите корректный номер телефона законного представителя в формате +7XXXXXXXXXX.");
        }
    }

    private sealed record FrameworkContractReference(string Number, DateOnly Date);

    private sealed record PenaltyInterval(DateOnly Start, DateOnly End)
    {
        public int Days => End.DayNumber - Start.DayNumber + 1;
    }

    private sealed record PenaltyCalculation(
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        int AccruedDays,
        int PaidDays,
        int OutstandingDays,
        DateOnly? OutstandingStart,
        int AccruedAmountKop,
        int PaidAmountKop,
        int OutstandingAmountKop,
        bool IsFixed,
        Payment? LatestSucceededPayment);
}
