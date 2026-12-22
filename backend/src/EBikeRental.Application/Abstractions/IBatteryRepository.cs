using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Abstractions;

public interface IBatteryRepository
{
    Task<IReadOnlyList<Battery>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Battery>> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<Battery?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Battery?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Battery>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
    Task AddAsync(Battery battery, CancellationToken cancellationToken = default);
    void Remove(Battery battery);
    Task<bool> HasRentalsAsync(Guid batteryId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
