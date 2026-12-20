namespace EBikeRental.Domain.Entities;

public sealed class BikeRequest
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid BikeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
    public Bike Bike { get; set; } = null!;
}
