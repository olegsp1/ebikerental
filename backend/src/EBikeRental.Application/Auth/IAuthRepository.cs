using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Auth;

public interface IAuthRepository
{
    Task<User?> FindUserByPhoneAsync(string phone, CancellationToken cancellationToken = default);
    Task<AdminAccount?> FindAdminByLoginAsync(string login, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminAccount>> GetAdminsAsync(CancellationToken cancellationToken = default);
    Task<PhoneLoginCode?> GetActiveCodeAsync(
        string phone,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
    Task InvalidateActiveCodesAsync(
        string phone,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
    Task AddPhoneCodeAsync(PhoneLoginCode code, CancellationToken cancellationToken = default);
    Task AddUserAsync(User user, CancellationToken cancellationToken = default);
    Task AddAdminAsync(AdminAccount admin, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
