using EBikeRental.Domain.Entities;

namespace EBikeRental.Api.Contracts;

public sealed record AdminAccountResponse(
    Guid Id,
    string Login,
    string Role,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt)
{
    public static AdminAccountResponse FromEntity(AdminAccount admin)
        => new(
            admin.Id,
            admin.Login,
            admin.Role.ToString().ToLowerInvariant(),
            admin.Status.ToString().ToLowerInvariant(),
            admin.CreatedAt,
            admin.LastLoginAt);
}
