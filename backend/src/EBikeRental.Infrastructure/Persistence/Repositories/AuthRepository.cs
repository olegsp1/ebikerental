using EBikeRental.Application.Auth;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class AuthRepository(AppDbContext db) : IAuthRepository
{
    public Task<User?> FindUserByPhoneAsync(
        string phone,
        CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(x => x.Phone == phone, cancellationToken);

    public Task<User?> FindUserByEmailAsync(
        string email,
        CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(
            x => x.Email != null && x.Email.ToLower() == email,
            cancellationToken);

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

    public Task<LegalDocument?> FindLegalDocumentAsync(
        LegalDocumentType type,
        string version,
        CancellationToken cancellationToken = default)
        => db.LegalDocuments.FirstOrDefaultAsync(
            document => document.DocType == type && document.Version == version,
            cancellationToken);

    public Task AddLegalDocumentAsync(
        LegalDocument document,
        CancellationToken cancellationToken = default)
        => db.LegalDocuments.AddAsync(document, cancellationToken).AsTask();

    public Task AddAcceptanceAsync(
        UserAcceptance acceptance,
        CancellationToken cancellationToken = default)
        => db.UserAcceptances.AddAsync(acceptance, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
