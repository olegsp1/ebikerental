using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

    public Task AddRentalActAsync(
        RentalAct act,
        CancellationToken cancellationToken = default)
        => db.RentalActs.AddAsync(act, cancellationToken).AsTask();

    public void RemoveRentalAct(RentalAct act)
        => db.RentalActs.Remove(act);

    public Task AddPaymentAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
        => db.Payments.AddAsync(payment, cancellationToken).AsTask();

    public async Task<bool> TryAddPaymentAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        await db.Payments.AddAsync(payment, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            db.Entry(payment).State = EntityState.Detached;
            return false;
        }
    }

    public void RemovePayment(Payment payment)
        => db.Payments.Remove(payment);

    public Task AddPaymentMethodAsync(
        PaymentMethod paymentMethod,
        CancellationToken cancellationToken = default)
        => db.PaymentMethods.AddAsync(paymentMethod, cancellationToken).AsTask();

    public Task<PaymentMethod?> GetPaymentMethodByTokenAsync(
        Guid userId,
        string provider,
        string token,
        CancellationToken cancellationToken = default)
        => db.PaymentMethods.FirstOrDefaultAsync(
            method =>
                method.UserId == userId &&
                method.Provider == provider &&
                method.Token == token,
            cancellationToken);

    public Task<Rental?> GetRentalAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.Rentals
            .Include(rental => rental.User)
            .Include(rental => rental.Bike)
            .Include(rental => rental.ContractDocument)
            .Include(rental => rental.ParentalConsentDocument)
            .Include(rental => rental.Batteries)
            .Include(rental => rental.Acts)
                .ThenInclude(act => act.Document)
            .FirstOrDefaultAsync(rental => rental.Id == id, cancellationToken);

    public Task<Rental?> GetFirstRentalByContractDocumentAsync(
        Guid contractDocumentId,
        CancellationToken cancellationToken = default)
        => db.Rentals
            .AsNoTracking()
            .Where(rental => rental.ContractDocumentId == contractDocumentId)
            .OrderBy(rental => rental.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Rental>> GetRentalsAsync(
        CancellationToken cancellationToken = default)
        => await db.Rentals
            .AsNoTracking()
            .Include(rental => rental.User)
            .Include(rental => rental.Bike)
            .Include(rental => rental.ContractDocument)
            .Include(rental => rental.ParentalConsentDocument)
            .Include(rental => rental.Batteries)
            .Include(rental => rental.Acts)
                .ThenInclude(act => act.Document)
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
            .Include(rental => rental.ParentalConsentDocument)
            .Include(rental => rental.Batteries)
            .Include(rental => rental.Acts)
                .ThenInclude(act => act.Document)
            .Where(rental => rental.UserId == userId)
            .OrderByDescending(rental => rental.StartedAt)
            .ToListAsync(cancellationToken);

    public Task<Payment?> GetPaymentAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
        => db.Payments
            .Include(payment => payment.Method)
            .FirstOrDefaultAsync(payment => payment.Id == paymentId, cancellationToken);

    public Task<Payment?> GetPaymentBySbpRequestKeyAsync(
        string requestKey,
        CancellationToken cancellationToken = default)
        => db.Payments
            .Include(payment => payment.Method)
            .FirstOrDefaultAsync(
                payment => payment.SbpRequestKey == requestKey,
                cancellationToken);

    public Task<Payment?> GetLatestPaymentAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default)
        => db.Payments
            .Include(payment => payment.Method)
            .Where(payment =>
                payment.RentalId == rentalId &&
                payment.Kind == PaymentKind.Daily)
            .OrderByDescending(payment => payment.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Payment>> GetPaymentsAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default)
        => await db.Payments
            .Include(payment => payment.Method)
            .Where(payment => payment.RentalId == rentalId)
            .OrderBy(payment => payment.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<Payment?> GetPaymentForPeriodAsync(
        Guid rentalId,
        DateOnly periodStart,
        CancellationToken cancellationToken = default)
        => db.Payments
            .Include(payment => payment.Method)
            .Where(payment =>
                payment.RentalId == rentalId &&
                payment.Kind == PaymentKind.Daily &&
                payment.PeriodStart == periodStart)
            .OrderByDescending(payment => payment.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Payment?> GetLatestSucceededPaymentAsync(
        Guid rentalId,
        CancellationToken cancellationToken = default)
        => db.Payments
            .Include(payment => payment.Method)
            .Where(payment =>
                payment.RentalId == rentalId &&
                payment.Kind == PaymentKind.Daily &&
                payment.Status == PaymentStatus.Succeeded)
            .OrderByDescending(payment => payment.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetRentalsWithPendingPaymentsAsync(
        int limit,
        CancellationToken cancellationToken = default)
        => await db.Payments
            .AsNoTracking()
            .Where(payment =>
                (payment.Status == PaymentStatus.Pending &&
                 payment.ProviderTxId != null) ||
                (payment.Kind == PaymentKind.Daily &&
                 payment.Status == PaymentStatus.Succeeded &&
                 payment.MethodId == null &&
                 payment.Rental.Status == RentalStatus.Active))
            .OrderBy(payment => payment.CreatedAt)
            .Select(payment => payment.RentalId)
            .Distinct()
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetRentalIdsWithPendingSigningAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default)
        => await db.Rentals
            .AsNoTracking()
            .Where(rental =>
                rental.ContractDocument.Status == DocumentStatus.Pending ||
                (rental.Status == RentalStatus.Active &&
                 rental.ParentalConsentDocument != null &&
                 rental.ParentalConsentDocument.Status == DocumentStatus.Pending) ||
                (rental.Status == RentalStatus.Active &&
                 rental.ParentalConsentDocument != null &&
                 (rental.ParentalConsentDocument.Status == DocumentStatus.Signed ||
                  (rental.ParentalConsentValidUntil != null &&
                   rental.ParentalConsentValidUntil <= today)) &&
                 (rental.ContractDocument.Status == DocumentStatus.Draft ||
                  rental.Acts.Any(act =>
                      act.ActType == ActType.Handover &&
                      act.Document != null &&
                      act.Document.Status == DocumentStatus.Draft))) ||
                rental.Acts.Any(act =>
                    act.Document != null &&
                    (act.Document.Status == DocumentStatus.Pending ||
                     (act.ActType == ActType.Return &&
                      act.Document.Status != DocumentStatus.Signed))) ||
                (rental.Status == RentalStatus.Active &&
                 rental.NextPaymentDue == null &&
                 rental.ContractDocument.Status == DocumentStatus.Signed &&
                 rental.Acts.Any(act =>
                     act.ActType == ActType.Handover &&
                     act.Document != null &&
                     act.Document.Status == DocumentStatus.Signed)))
            .OrderBy(rental => rental.StartedAt)
            .Select(rental => rental.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetDueRenewalRentalIdsAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default)
        => await db.Rentals
            .AsNoTracking()
            .Where(rental =>
                rental.Status == RentalStatus.Active &&
                rental.NextPaymentDue != null &&
                rental.NextPaymentDue <= today &&
                !rental.Acts.Any(act => act.ActType == ActType.Return) &&
                rental.ContractDocument.Status == DocumentStatus.Signed &&
                (rental.ParentalConsentDocumentId == null ||
                 (rental.ParentalConsentValidUntil != null &&
                  rental.ParentalConsentValidUntil <= today) ||
                 (rental.ParentalConsentDocument != null &&
                  rental.ParentalConsentDocument.Status == DocumentStatus.Signed)) &&
                rental.Acts.Any(act =>
                    act.ActType == ActType.Handover &&
                    act.Document != null &&
                    act.Document.Status == DocumentStatus.Signed))
            .OrderBy(rental => rental.NextPaymentDue)
            .Select(rental => rental.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
