using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Auth;

public interface IAuthRepository
{
    Task<User?> FindUserByPhoneAsync(string phone, CancellationToken cancellationToken = default);
    Task<User?> FindUserByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<AdminAccount?> FindAdminByLoginAsync(string login, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminAccount>> GetAdminsAsync(CancellationToken cancellationToken = default);
    Task<PhoneCallVerification?> GetPhoneCallVerificationAsync(
        Guid id,
        CancellationToken cancellationToken = default);
    Task InvalidateActivePhoneCallVerificationsAsync(
        string phone,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
    Task AddPhoneCallVerificationAsync(
        PhoneCallVerification verification,
        CancellationToken cancellationToken = default);
    Task AddUserAsync(User user, CancellationToken cancellationToken = default);
    Task AddAdminAsync(AdminAccount admin, CancellationToken cancellationToken = default);
    Task<LegalDocument?> FindLegalDocumentAsync(
        LegalDocumentType type,
        string version,
        CancellationToken cancellationToken = default);
    Task AddLegalDocumentAsync(
        LegalDocument document,
        CancellationToken cancellationToken = default);
    Task AddAcceptanceAsync(
        UserAcceptance acceptance,
        CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
