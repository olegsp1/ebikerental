namespace EBikeRental.Domain.Entities;

public sealed class Battery
{
    public Guid Id { get; set; }
    public string Brand { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Inventory or serial number of the physical battery.
    /// </summary>
    public string Number { get; set; } = string.Empty;

    /// <summary>
    /// Battery type or chemistry (e.g. "Li-ion", "LiFePO4").
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Bike models this battery fits, as free text (e.g. "Elvira City 26, Format Alpha").
    /// </summary>
    public string CompatibleModels { get; set; } = string.Empty;

    /// <summary>
    /// Daily rental surcharge for selecting this battery.
    /// </summary>
    public int DailyPriceKop { get; set; }

    /// <summary>
    /// Replacement value shown in the handover act.
    /// </summary>
    public int ValueKop { get; set; }

    /// <summary>
    /// Penalty printed in the subscription page when the battery is lost.
    /// </summary>
    public int LossPenaltyKop { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}
