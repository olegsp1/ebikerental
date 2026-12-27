using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.BikeRequests;

public sealed class BikeRequestException(string code, string message, int statusCode = 400)
    : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed record CreateBikeRequestCommand(Guid UserId, Guid BikeId, int Days);

public sealed record BikeRequestView(
    Guid Id,
    Guid UserId,
    string UserFullName,
    string UserPhone,
    Guid BikeId,
    string BikeName,
    string BikeInventoryNo,
    int BikeDailyPriceKop,
    int Days,
    DateTimeOffset CreatedAt);

public interface IBikeRequestService
{
    Task<BikeRequestView?> CreateAsync(
        CreateBikeRequestCommand command,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BikeRequestView>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}

public sealed class BikeRequestService(
    IBikeRequestRepository requests,
    TimeProvider clock) : IBikeRequestService
{
    public async Task<BikeRequestView?> CreateAsync(
        CreateBikeRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.Days is < 1 or > 365)
        {
            throw new BikeRequestException(
                "invalid_days",
                "Количество дней аренды должно быть от 1 до 365.",
                400);
        }

        var user = await requests.GetUserAsync(command.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        var bike = await requests.GetBikeAsync(command.BikeId, cancellationToken);
        if (bike is null)
        {
            return null;
        }

        if (await requests.ExistsAsync(user.Id, bike.Id, cancellationToken))
        {
            throw new BikeRequestException(
                "already_exists",
                "Заявка на этот велосипед уже подана.",
                409);
        }

        var request = new BikeRequest
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            BikeId = bike.Id,
            Days = command.Days,
            CreatedAt = clock.GetUtcNow()
        };

        await requests.AddAsync(request, cancellationToken);
        await requests.SaveChangesAsync(cancellationToken);

        return ToView(request, user, bike);
    }

    public async Task<IReadOnlyList<BikeRequestView>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await requests.GetAllAsync(cancellationToken);
        return items
            .Select(item => ToView(item, item.User, item.Bike))
            .ToList();
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var request = await requests.GetByIdAsync(id, cancellationToken);
        if (request is null)
        {
            return false;
        }

        requests.Remove(request);
        await requests.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static BikeRequestView ToView(BikeRequest request, User user, Bike bike)
        => new(
            request.Id,
            user.Id,
            BuildFullName(user),
            user.Phone,
            bike.Id,
            bike.Name,
            bike.InventoryNo,
            bike.DailyPriceKop,
            request.Days,
            request.CreatedAt);

    private static string BuildFullName(User user)
        => string.Join(
            " ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
}
