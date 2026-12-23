using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Bikes;

public sealed record CreateBikeCommand
{
    public Guid ModelId { get; init; }
    public required string Name { get; init; }
    public required string InventoryNo { get; init; }
    public string? SerialNo { get; init; }

    public decimal? WheelSizeIn { get; init; }
    public string? Brakes { get; init; }
    public string? Drive { get; init; }
    public short? MaxSpeedKmh { get; init; }
    public string? Battery { get; init; }
    public string? BatteryCells { get; init; }
    public decimal? FullChargeHours { get; init; }
    public short? RangeTwoBatteriesKm { get; init; }
    public decimal? WeightWithoutBatteryKg { get; init; }
    public decimal? WeightWithBatteryKg { get; init; }
    public short? MaxLoadKg { get; init; }
    public string? IngressProtection { get; init; }
    public string? StandType { get; init; }
    public string? Charger { get; init; }
    public int ChargerValueKop { get; init; }
    public int ValueKop { get; init; }
    public int LossPenaltyKop { get; init; }

    public string? Description { get; init; }
    public string? CountryOfOrigin { get; init; }
    public string? WarrantyInfo { get; init; }
    public string? ServiceLife { get; init; }
    public string? SafetyRules { get; init; }

    public required int DailyPriceKop { get; init; }
    public int? DailyPriceWithoutDiscountKop { get; init; }
    public int DepositKop { get; init; }
    public BikeStatus Status { get; init; } = BikeStatus.Available;
}
