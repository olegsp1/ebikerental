namespace EBikeRental.Application.Abstractions;

public interface IDocumentStorage
{
    Task<string> SaveAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(
        string fileKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string fileKey,
        CancellationToken cancellationToken = default);
}
