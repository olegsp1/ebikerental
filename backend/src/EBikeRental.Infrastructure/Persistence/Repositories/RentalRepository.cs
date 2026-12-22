using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class RentalRepository(AppDbContext db) : IRentalRepository
{
    public Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<Bike?> GetBikeAsync(Guid bikeId, CancellationToken cancellationToken = default)
        => db.Bikes.FirstOrDefaultAsync(bike => bike.Id == bikeId, cancellationToken);

    public Task<bool> HasActiveRentalForBikeAsync(
        Guid bikeId,
        CancellationToken cancellationToken = default)
        => db.Rentals.AnyAsync(
            rental => rental.BikeId == bikeId && rental.Status == RentalStatus.Active,
            cancellationToken);

    public Task AddRentalAsync(
        Rental rental,
        CancellationToken cancellationToken = default)
        => db.Rentals.AddAsync(rental, cancellationToken).AsTask();

    public Task AddPaymentAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
        => db.Payments.AddAsync(payment, cancellationToken).AsTask();

    public Task<Rental?> GetRentalAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.Rentals
            .Include(rental => rental.User)
            .Include(rental => rental.Bike)
            .Include(rental => rental.ContractDocument)
            .Include(rental => rental.Batteries)
            .FirstOrDefaultAsync(rental => rental.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Rental>> GetRentalsAsync(
        CancellationToken cancellationToken = default)
        => await db.Rentals
            .AsNoTracking()
            .Include(rental => rental.User)
            .Include(rental => rental.Bike)
            .Include(rental => rental.ContractDocument)
            .Include(rental => rental.Batteries)
            .OrderByDescending(rental => rental.StartedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Rental>> GetRentalsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => await db.Rentals
            .AsNoTracking()
            .Include(rental => rental.User)
            .Include(rental => rental.Bike)
            .Include(rental => rental.ContractDocument)
            .Include(rental => rental.Batteries)
            .Where(rental => rental.UserId == userId)
            .OrderByDescending(rental => rental.StartedAt)
            .ToListAsync(cancellationToken);

    public Task<Payment?> GetPaymentAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
        => db.Payments.FirstOrDefaultAsync(payment => payment.Id == paymentId, cancellationToken);

    public Task<Payment?> GetLatestPaymentAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default)
        => db.Payments
            .Where(payment => payment.RentalId == rentalId)
            .OrderByDescending(payment => payment.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetRentalsWithPendingPaymentsAsync(
        int limit,
        CancellationToken cancellationToken = default)
        => await db.Payments
            .AsNoTracking()
            .Where(payment =>
                payment.Status == PaymentStatus.Pending &&
                payment.ProviderTxId != null)
            .OrderBy(payment => payment.CreatedAt)
            .Select(payment => payment.RentalId)
            .Distinct()
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
