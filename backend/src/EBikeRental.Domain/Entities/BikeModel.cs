namespace EBikeRental.Domain.Entities;

/// <summary>
/// A catalog folder (model group) created separately from bikes. Bikes are
/// assigned to a folder explicitly instead of being merged by name.
/// </summary>
public sealed class BikeModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Bike> Bikes { get; } = [];
}
