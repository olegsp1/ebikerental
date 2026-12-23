using EBikeRental.Application.Bikes;
using EBikeRental.Domain.Entities;

namespace EBikeRental.Api.Contracts;

public sealed record SaveBikeModelRequest(string? Name)
{
    public BikeModelCommand ToCommand() => new(Name ?? string.Empty);
}

public sealed record BikeModelResponse(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt)
{
    public static BikeModelResponse FromEntity(BikeModel model) => new(
        model.Id,
        model.Name,
        model.CreatedAt);
}
