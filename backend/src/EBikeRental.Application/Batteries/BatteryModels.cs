namespace EBikeRental.Application.Batteries;

public sealed record BatteryCommand(
    string Brand,
    string Name,
    string CompatibleModels,
    int DailyPriceKop,
    int ValueKop,
    int LossPenaltyKop = 0,
    bool IsActive = true,
    string Number = "",
    string Type = "");

public enum BatteryDeleteResult
{
    Deleted,
    NotFound,
    HasRentals
}
