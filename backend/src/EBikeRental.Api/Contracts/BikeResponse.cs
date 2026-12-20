using System.Text.Json;
using EBikeRental.Domain.Entities;

namespace EBikeRental.Api.Contracts;

public sealed record BikeResponse(
    Guid Id,
    string Name,
    string InventoryNo,
    string? SerialNo,
    decimal? WheelSizeIn,
    string? Brakes,
    string? Drive,
    short? MaxSpeedKmh,
    string? Battery,
    string? BatteryCells,
    decimal? FullChargeHours,
    short? RangeTwoBatteriesKm,
    decimal? WeightWithoutBatteryKg,
    decimal? WeightWithBatteryKg,
    short? MaxLoadKg,
    string? IngressProtection,
    string? StandType,
    string? Description,
    string? CountryOfOrigin,
    string? WarrantyInfo,
    string? ServiceLife,
    string? SafetyRules,
    int DailyPriceKop,
    int? DailyPriceWithoutDiscountKop,
    int DepositKop,
    string Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<BikePhotoResponse> Photos)
{
    public static BikeResponse FromEntity(Bike bike) => new(
        bike.Id,
        bike.Name,
        bike.InventoryNo,
        bike.SerialNo,
        bike.WheelSizeIn,
        bike.Brakes,
        bike.Drive,
        bike.MaxSpeedKmh,
        bike.Battery,
        bike.BatteryCells,
        bike.FullChargeHours,
        bike.RangeTwoBatteriesKm,
        bike.WeightWithoutBatteryKg,
        bike.WeightWithBatteryKg,
        bike.MaxLoadKg,
        bike.IngressProtection,
        bike.StandType,
        bike.Description,
        bike.CountryOfOrigin,
        bike.WarrantyInfo,
        bike.ServiceLife,
        bike.SafetyRules,
        bike.DailyPriceKop,
        bike.DailyPriceWithoutDiscountKop,
        bike.DepositKop,
        JsonNamingPolicy.SnakeCaseLower.ConvertName(bike.Status.ToString()),
        bike.CreatedAt,
        bike.Photos
            .OrderBy(photo => photo.SortOrder)
            .Select(photo => BikePhotoResponse.FromEntity(photo, bike.Id))
            .ToList());
}
