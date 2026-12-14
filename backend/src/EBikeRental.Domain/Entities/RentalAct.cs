using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class RentalAct
{
    public Guid Id { get; set; }
    public Guid RentalId { get; set; }
    public ActType ActType { get; set; }
    public Guid? DocumentId { get; set; }
    public string? Checklist { get; set; }
    public string[]? PhotoKeys { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Rental Rental { get; set; } = null!;
    public SignableDocument? Document { get; set; }
}
