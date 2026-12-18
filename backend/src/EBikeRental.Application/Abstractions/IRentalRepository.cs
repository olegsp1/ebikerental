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

    Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default);

    Task<Rental?> GetRentalAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Rental>> GetRentalsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Rental>> GetRentalsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetPaymentAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetLatestPaymentAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetRentalsWithPendingPaymentsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
