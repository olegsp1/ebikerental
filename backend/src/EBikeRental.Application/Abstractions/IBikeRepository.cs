using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Abstractions;

public interface IBikeRepository
{
    Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Bike?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Bike bike, CancellationToken cancellationToken = default);
    void Remove(Bike bike);
    Task<bool> HasRentalsAsync(Guid bikeId, CancellationToken cancellationToken = default);

    Task<BikePhoto?> GetPhotoAsync(
        Guid bikeId,
        Guid photoId,
        CancellationToken cancellationToken = default);

    Task AddPhotoAsync(BikePhoto photo, CancellationToken cancellationToken = default);
    void RemovePhoto(BikePhoto photo);
    Task<short> GetNextPhotoSortOrderAsync(Guid bikeId, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
