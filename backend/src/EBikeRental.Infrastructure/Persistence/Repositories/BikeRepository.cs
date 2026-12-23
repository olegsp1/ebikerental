using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class BikeRepository(AppDbContext db) : IBikeRepository
{
    public async Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default)
        => await WithPhotos(db.Bikes.AsNoTracking())
            .Where(x => x.Status == BikeStatus.Available)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default)
        => await WithPhotos(db.Bikes.AsNoTracking())
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

    public Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => WithPhotos(db.Bikes.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Bike?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
        => WithPhotos(db.Bikes)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task AddAsync(Bike bike, CancellationToken cancellationToken = default)
    {
        db.Bikes.Add(bike);
        return Task.CompletedTask;
    }

    public void Remove(Bike bike) => db.Bikes.Remove(bike);

    public Task<bool> HasRentalsAsync(Guid bikeId, CancellationToken cancellationToken = default)
        => db.Rentals.AnyAsync(rental => rental.BikeId == bikeId, cancellationToken);

    public Task<BikePhoto?> GetPhotoAsync(
        Guid bikeId,
        Guid photoId,
        CancellationToken cancellationToken = default)
        => db.BikePhotos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.BikeId == bikeId && x.Id == photoId, cancellationToken);

    public Task AddPhotoAsync(BikePhoto photo, CancellationToken cancellationToken = default)
    {
        db.BikePhotos.Add(photo);
        return Task.CompletedTask;
    }

    public void RemovePhoto(BikePhoto photo) => db.BikePhotos.Remove(photo);

    public async Task<short> GetNextPhotoSortOrderAsync(
        Guid bikeId,
        CancellationToken cancellationToken = default)
    {
        var maxSortOrder = await db.BikePhotos
            .Where(x => x.BikeId == bikeId)
            .Select(x => (short?)x.SortOrder)
            .MaxAsync(cancellationToken);

        return (short)((maxSortOrder ?? -1) + 1);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);

    private static IQueryable<Bike> WithPhotos(IQueryable<Bike> query)
        => query
            .Include(x => x.Model)
            .Include(x => x.Photos.OrderBy(photo => photo.SortOrder));
}
