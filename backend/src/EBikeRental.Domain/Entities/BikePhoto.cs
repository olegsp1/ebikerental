namespace EBikeRental.Domain.Entities;

public sealed class BikePhoto
{
    public Guid Id { get; set; }
    public Guid BikeId { get; set; }
    public string FileKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public short SortOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Bike? Bike { get; set; }
}
