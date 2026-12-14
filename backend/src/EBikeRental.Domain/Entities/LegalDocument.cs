using EBikeRental.Domain.Enums;

namespace EBikeRental.Domain.Entities;

public sealed class LegalDocument
{
    public Guid Id { get; set; }
    public LegalDocumentType DocType { get; set; }
    public string Version { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public DateTimeOffset PublishedAt { get; set; }
}
