using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Abstractions;

public interface IBikeModelRepository
{
    Task<IReadOnlyList<BikeModel>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<BikeModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<BikeModel?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(BikeModel model, CancellationToken cancellationToken = default);
    void Remove(BikeModel model);
    Task<bool> HasBikesAsync(Guid modelId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
