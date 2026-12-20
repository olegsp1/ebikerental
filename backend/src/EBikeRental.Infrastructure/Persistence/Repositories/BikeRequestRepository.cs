using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class BikeRequestRepository(AppDbContext db) : IBikeRequestRepository
{
    public Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<Bike?> GetBikeAsync(Guid bikeId, CancellationToken cancellationToken = default)
        => db.Bikes.FirstOrDefaultAsync(bike => bike.Id == bikeId, cancellationToken);

    public Task<bool> ExistsAsync(
        Guid userId,
        Guid bikeId,
        CancellationToken cancellationToken = default)
        => db.BikeRequests.AnyAsync(
            request => request.UserId == userId && request.BikeId == bikeId,
            cancellationToken);

    public Task<BikeRequest?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.BikeRequests.FirstOrDefaultAsync(
            request => request.Id == id,
            cancellationToken);

    public Task AddAsync(BikeRequest request, CancellationToken cancellationToken = default)
        => db.BikeRequests.AddAsync(request, cancellationToken).AsTask();

    public void Remove(BikeRequest request) => db.BikeRequests.Remove(request);

    public async Task<IReadOnlyList<BikeRequest>> GetAllAsync(
        CancellationToken cancellationToken = default)
        => await db.BikeRequests
            .AsNoTracking()
            .Include(request => request.User)
            .Include(request => request.Bike)
            .OrderByDescending(request => request.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
