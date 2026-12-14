using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Auth;

public interface IAuthRepository
{
    Task<User?> FindUserByPhoneAsync(string phone, CancellationToken cancellationToken = default);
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
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
