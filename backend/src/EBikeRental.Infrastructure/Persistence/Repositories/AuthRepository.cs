using EBikeRental.Application.Auth;
using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class AuthRepository(AppDbContext db) : IAuthRepository
{
    public Task<User?> FindUserByPhoneAsync(
        string phone,
        CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(x => x.Phone == phone, cancellationToken);

    public Task<AdminAccount?> FindAdminByLoginAsync(
        string login,
        CancellationToken cancellationToken = default)
        => db.AdminAccounts.FirstOrDefaultAsync(x => x.Login == login, cancellationToken);

    public async Task<IReadOnlyList<AdminAccount>> GetAdminsAsync(
        CancellationToken cancellationToken = default)
        => await db.AdminAccounts
            .AsNoTracking()
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<PhoneCallVerification?> GetPhoneCallVerificationAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.PhoneCallVerifications.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task InvalidateActivePhoneCallVerificationsAsync(
        string phone,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
        => await db.PhoneCallVerifications
            .Where(x => x.Phone == phone && x.ConsumedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.ConsumedAt, now),
                cancellationToken);

    public Task AddPhoneCallVerificationAsync(
        PhoneCallVerification verification,
        CancellationToken cancellationToken = default)
    {
        db.PhoneCallVerifications.Add(verification);
        return Task.CompletedTask;
    }

    public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
    {
        db.Users.Add(user);
        return Task.CompletedTask;
    }

    public Task AddAdminAsync(AdminAccount admin, CancellationToken cancellationToken = default)
    {
        db.AdminAccounts.Add(admin);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
