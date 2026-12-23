using EBikeRental.Application.Bikes;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Api.Contracts;

public sealed record CreateBikeRequest(
    Guid ModelId,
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
    string? Charger,
    int ChargerValueKop,
    int ValueKop,
    int LossPenaltyKop,
    string? Description,
    string? CountryOfOrigin,
    string? WarrantyInfo,
    string? ServiceLife,
    string? SafetyRules,
    int DailyPriceKop,
    int? DailyPriceWithoutDiscountKop,
    int DepositKop,
    string? Status)
{
    public CreateBikeCommand ToCommand() => new()
    {
        ModelId = ModelId,
        Name = Name,
        InventoryNo = InventoryNo,
        SerialNo = SerialNo,
        WheelSizeIn = WheelSizeIn,
        Brakes = Brakes,
        Drive = Drive,
        MaxSpeedKmh = MaxSpeedKmh,
        Battery = Battery,
        BatteryCells = BatteryCells,
        FullChargeHours = FullChargeHours,
        RangeTwoBatteriesKm = RangeTwoBatteriesKm,
        WeightWithoutBatteryKg = WeightWithoutBatteryKg,
        WeightWithBatteryKg = WeightWithBatteryKg,
        MaxLoadKg = MaxLoadKg,
        IngressProtection = IngressProtection,
        StandType = StandType,
        Charger = Charger,
        ChargerValueKop = ChargerValueKop,
        ValueKop = ValueKop,
        LossPenaltyKop = LossPenaltyKop,
        Description = Description,
        CountryOfOrigin = CountryOfOrigin,
        WarrantyInfo = WarrantyInfo,
        ServiceLife = ServiceLife,
        SafetyRules = SafetyRules,
        DailyPriceKop = DailyPriceKop,
        DailyPriceWithoutDiscountKop = DailyPriceWithoutDiscountKop,
        DepositKop = DepositKop,
        Status = ParseStatus(Status)
    };

    private static BikeStatus ParseStatus(string? value)
        => Enum.TryParse<BikeStatus>(value, ignoreCase: true, out var status) && Enum.IsDefined(status)
            ? status
            : BikeStatus.Available;
}
