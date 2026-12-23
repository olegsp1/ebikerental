using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class Bike
{
    public Guid Id { get; set; }
    public Guid ModelId { get; set; }
    public BikeModel? Model { get; set; }
    public string Name { get; set; } = string.Empty;
    public string InventoryNo { get; set; } = string.Empty;
    public string? SerialNo { get; set; }

    public decimal? WheelSizeIn { get; set; }
    public string? Brakes { get; set; }
    public string? Drive { get; set; }
    public short? MaxSpeedKmh { get; set; }
    public string? Battery { get; set; }
    public string? BatteryCells { get; set; }
    public decimal? FullChargeHours { get; set; }
    public short? RangeTwoBatteriesKm { get; set; }
    public decimal? WeightWithoutBatteryKg { get; set; }
    public decimal? WeightWithBatteryKg { get; set; }
    public short? MaxLoadKg { get; set; }
    public string? IngressProtection { get; set; }
    public string? StandType { get; set; }
    public string? Charger { get; set; }
    public int ChargerValueKop { get; set; }

    /// <summary>
    /// Estimated value printed in the handover act.
    /// </summary>
    public int ValueKop { get; set; }

    /// <summary>
    /// Penalty printed in the subscription page when the bike is lost.
    /// </summary>
    public int LossPenaltyKop { get; set; }

    // Public product-card data required by the acquiring bank in a terminal application.
    public string? Description { get; set; }
    public string? CountryOfOrigin { get; set; }
    public string? WarrantyInfo { get; set; }
    public string? ServiceLife { get; set; }
    public string? SafetyRules { get; set; }

    public int DailyPriceKop { get; set; }
    public int? DailyPriceWithoutDiscountKop { get; set; }
    public int DepositKop { get; set; }
    public BikeStatus Status { get; set; } = BikeStatus.Available;
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<BikePhoto> Photos { get; } = [];
}
