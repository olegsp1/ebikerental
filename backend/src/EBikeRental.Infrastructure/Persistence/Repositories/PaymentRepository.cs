using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository(AppDbContext db) : IPaymentRepository
{
    public async Task<IReadOnlyList<Payment>> GetAllAsync(
        CancellationToken cancellationToken = default)
        => await WithDetails()
            .AsNoTracking()
            .OrderByDescending(payment => payment.CreatedAt)
            .ThenByDescending(payment => payment.Id)
            .ToListAsync(cancellationToken);

    public Task<Payment?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => WithDetails().FirstOrDefaultAsync(payment => payment.Id == id, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);

    private IQueryable<Payment> WithDetails()
        => db.Payments
            .Include(payment => payment.User)
            .Include(payment => payment.Method)
            .Include(payment => payment.Rental)
                .ThenInclude(rental => rental.User)
            .Include(payment => payment.Rental)
                .ThenInclude(rental => rental.Bike)
            .Include(payment => payment.Rental)
                .ThenInclude(rental => rental.Batteries);
}
