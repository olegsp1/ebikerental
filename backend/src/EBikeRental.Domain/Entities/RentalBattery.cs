namespace EBikeRental.Domain.Entities;

/// <summary>
/// Snapshot of a battery selected for a rental deal. Prices and labels are
/// copied at deal creation so later catalogue edits never rewrite history.
/// </summary>
public sealed class RentalBattery
{
    public Guid RentalId { get; set; }
    public Guid BatteryId { get; set; }
    public string Brand { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string CompatibleModels { get; set; } = string.Empty;
    public int DailyPriceKop { get; set; }
    public int ValueKop { get; set; }
    public int LossPenaltyKop { get; set; }

    public Rental Rental { get; set; } = null!;
    public Battery Battery { get; set; } = null!;
}
