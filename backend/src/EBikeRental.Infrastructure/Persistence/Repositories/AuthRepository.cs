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

    public Task<PhoneLoginCode?> GetActiveCodeAsync(
        string phone,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
        => db.PhoneLoginCodes
            .Where(x => x.Phone == phone && x.ConsumedAt == null && x.ExpiresAt > now)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task InvalidateActiveCodesAsync(
        string phone,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
        => await db.PhoneLoginCodes
            .Where(x => x.Phone == phone && x.ConsumedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.ConsumedAt, now),
                cancellationToken);

    public Task AddPhoneCodeAsync(
        PhoneLoginCode code,
        CancellationToken cancellationToken = default)
    {
        db.PhoneLoginCodes.Add(code);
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
