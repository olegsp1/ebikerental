namespace EBikeRental.Domain.Entities;

public sealed class Incident
{
    public Guid Id { get; set; }
    public Guid RentalId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int PenaltyKop { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Rental Rental { get; set; } = null!;
}
