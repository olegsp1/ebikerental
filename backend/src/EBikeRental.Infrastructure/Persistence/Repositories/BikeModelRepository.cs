using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class BikeModelRepository(AppDbContext db) : IBikeModelRepository
{
    public async Task<IReadOnlyList<BikeModel>> GetAllAsync(
        CancellationToken cancellationToken = default)
        => await db.BikeModels
            .AsNoTracking()
            .OrderBy(model => model.Name)
            .ThenBy(model => model.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<BikeModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => db.BikeModels
            .AsNoTracking()
            .FirstOrDefaultAsync(model => model.Id == id, cancellationToken);

    public Task<BikeModel?> GetByIdForUpdateAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.BikeModels
            .FirstOrDefaultAsync(model => model.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
        => db.BikeModels.AnyAsync(model => model.Id == id, cancellationToken);

    public Task AddAsync(BikeModel model, CancellationToken cancellationToken = default)
    {
        db.BikeModels.Add(model);
        return Task.CompletedTask;
    }

    public void Remove(BikeModel model) => db.BikeModels.Remove(model);

    public Task<bool> HasBikesAsync(Guid modelId, CancellationToken cancellationToken = default)
        => db.Bikes.AnyAsync(bike => bike.ModelId == modelId, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
