namespace EBikeRental.Application.Abstractions;

/// <summary>
/// Boundary for the external PEP signing provider (podpislon.ru).
/// </summary>
public interface IPodpislonClient
{
    Task<PodpislonSigningRequestResult> RequestSigningAsync(
        PodpislonSigningRequest request,
        CancellationToken cancellationToken = default);

    Task<PodpislonDocumentState?> GetDocumentAsync(
        string externalDocumentId,
        CancellationToken cancellationToken = default);

    Task<PodpislonSignedFile?> GetDocumentFileAsync(
        string externalDocumentId,
        CancellationToken cancellationToken = default);

    Task<PodpislonAccountInfo> GetAccountInfoAsync(
        CancellationToken cancellationToken = default);
}

public sealed record PodpislonSigningRequest(
    Guid DocumentId,
    string FileName,
    byte[] FileContent,
    string PhoneNumber,
    string FirstName,
    string LastName,
    string? MiddleName);

public sealed record PodpislonSigningRequestResult(
    string ExternalDocumentId,
    string Status,
    string? SigningLink);

public sealed record PodpislonDocumentState(
    string ExternalDocumentId,
    string Status,
    DateTimeOffset? SignedAt,
    string? ProviderPayload);

public sealed record PodpislonSignedFile(
    string ContentType,
    byte[] Content);

public sealed record PodpislonAccountInfo(
    string? CompanyName,
    string? Inn,
    string? Kpp,
    string? SigningsBalance);

public sealed class PodpislonException(string message, Exception? innerException = null)
    : Exception(message, innerException);
