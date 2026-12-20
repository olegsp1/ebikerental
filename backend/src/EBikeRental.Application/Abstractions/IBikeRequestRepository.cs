using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Abstractions;

public interface IBikeRequestRepository
{
    Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<Bike?> GetBikeAsync(Guid bikeId, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Guid userId,
        Guid bikeId,
        CancellationToken cancellationToken = default);

    Task<BikeRequest?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task AddAsync(BikeRequest request, CancellationToken cancellationToken = default);

    void Remove(BikeRequest request);

    Task<IReadOnlyList<BikeRequest>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
