using EBikeRental.Application.Batteries;
using EBikeRental.Domain.Entities;

namespace EBikeRental.Api.Contracts;

public sealed record SaveBatteryRequest(
    string? Brand,
    string? Name,
    string? CompatibleModels,
    int DailyPriceKop,
    int ValueKop,
    int LossPenaltyKop = 0,
    bool IsActive = true)
{
    public BatteryCommand ToCommand() => new(
        Brand ?? string.Empty,
        Name ?? string.Empty,
        CompatibleModels ?? string.Empty,
        DailyPriceKop,
        ValueKop,
        LossPenaltyKop,
        IsActive);
}

public sealed record BatteryResponse(
    Guid Id,
    string Brand,
    string Name,
    string CompatibleModels,
    int DailyPriceKop,
    int ValueKop,
    int LossPenaltyKop,
    bool IsActive,
    DateTimeOffset CreatedAt)
{
    public static BatteryResponse FromEntity(Battery battery) => new(
        battery.Id,
        battery.Brand,
        battery.Name,
        battery.CompatibleModels,
        battery.DailyPriceKop,
        battery.ValueKop,
        battery.LossPenaltyKop,
        battery.IsActive,
        battery.CreatedAt);
}
