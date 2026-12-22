using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class BatteryRepository(AppDbContext db) : IBatteryRepository
{
    public async Task<IReadOnlyList<Battery>> GetAllAsync(
        CancellationToken cancellationToken = default)
        => await db.Batteries
            .AsNoTracking()
            .OrderBy(battery => battery.Brand)
            .ThenBy(battery => battery.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Battery>> GetActiveAsync(
        CancellationToken cancellationToken = default)
        => await db.Batteries
            .AsNoTracking()
            .Where(battery => battery.IsActive)
            .OrderBy(battery => battery.Brand)
            .ThenBy(battery => battery.Name)
            .ToListAsync(cancellationToken);

    public Task<Battery?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => db.Batteries
            .AsNoTracking()
            .FirstOrDefaultAsync(battery => battery.Id == id, cancellationToken);

    public Task<Battery?> GetByIdForUpdateAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.Batteries
            .FirstOrDefaultAsync(battery => battery.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Battery>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.Batteries
            .AsNoTracking()
            .Where(battery => ids.Contains(battery.Id))
            .ToListAsync(cancellationToken);
    }

    public Task AddAsync(Battery battery, CancellationToken cancellationToken = default)
    {
        db.Batteries.Add(battery);
        return Task.CompletedTask;
    }

    public void Remove(Battery battery) => db.Batteries.Remove(battery);

    public Task<bool> HasRentalsAsync(Guid batteryId, CancellationToken cancellationToken = default)
        => db.RentalBatteries.AnyAsync(
            item => item.BatteryId == batteryId,
            cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
