using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Abstractions;

public interface IRentalRepository
{
    Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<Bike?> GetBikeAsync(Guid bikeId, CancellationToken cancellationToken = default);

    Task<bool> HasActiveRentalForBikeAsync(
        Guid bikeId,
        CancellationToken cancellationToken = default);

    Task AddRentalAsync(Rental rental, CancellationToken cancellationToken = default);

    Task AddRentalActAsync(RentalAct act, CancellationToken cancellationToken = default);

    void RemoveRentalAct(RentalAct act);

    Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a payment and saves it immediately. Returns <c>false</c> when an
    /// active (<c>pending</c>/<c>succeeded</c>) payment for the same rental
    /// period already exists (enforced by a unique partial index).
    /// </summary>
    Task<bool> TryAddPaymentAsync(Payment payment, CancellationToken cancellationToken = default);

    void RemovePayment(Payment payment);

    Task AddPaymentMethodAsync(
        PaymentMethod paymentMethod,
        CancellationToken cancellationToken = default);

    Task<PaymentMethod?> GetPaymentMethodByTokenAsync(
        Guid userId,
        string provider,
        string token,
        CancellationToken cancellationToken = default);

    Task<Rental?> GetRentalAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Rental?> GetFirstRentalByContractDocumentAsync(
        Guid contractDocumentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Rental>> GetRentalsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Rental>> GetRentalsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetPaymentAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetPaymentBySbpRequestKeyAsync(
        string requestKey,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetLatestPaymentAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> GetPaymentsAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetPaymentForPeriodAsync(
        Guid rentalId,
        DateOnly periodStart,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetLatestSucceededPaymentAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetRentalsWithPendingPaymentsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetRentalIdsWithPendingSigningAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetDueRenewalRentalIdsAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
