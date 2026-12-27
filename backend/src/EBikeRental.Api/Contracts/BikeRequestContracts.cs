using EBikeRental.Application.BikeRequests;

namespace EBikeRental.Api.Contracts;

public sealed record CreateBikeRequestRequest(Guid BikeId, int Days);

public sealed record BikeRequestResponse(
    Guid Id,
    Guid UserId,
    string UserFullName,
    string UserPhone,
    Guid BikeId,
    string BikeName,
    string BikeInventoryNo,
    int BikeDailyPriceKop,
    int Days,
    DateTimeOffset CreatedAt)
{
    public static BikeRequestResponse FromModel(BikeRequestView view) => new(
        view.Id,
        view.UserId,
        view.UserFullName,
        view.UserPhone,
        view.BikeId,
        view.BikeName,
        view.BikeInventoryNo,
        view.BikeDailyPriceKop,
        view.Days,
        view.CreatedAt);
}
