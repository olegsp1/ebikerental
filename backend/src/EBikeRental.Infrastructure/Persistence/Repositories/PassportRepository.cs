using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class PassportRepository(AppDbContext db) : IPassportRepository
{
    public Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<UserSensitive?> GetSensitiveAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => db.UserSensitives.FirstOrDefaultAsync(
            sensitive => sensitive.UserId == userId,
            cancellationToken);

    public Task AddSensitiveAsync(
        UserSensitive sensitive,
        CancellationToken cancellationToken = default)
        => db.UserSensitives.AddAsync(sensitive, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
