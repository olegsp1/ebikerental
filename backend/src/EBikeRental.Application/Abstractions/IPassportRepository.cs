using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Abstractions;

public interface IPassportRepository
{
    Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserSensitive?> GetSensitiveAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddSensitiveAsync(
        UserSensitive sensitive,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
