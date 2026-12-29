using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Documents;

public interface IDocumentSigningService
{
    Task<IReadOnlyList<UserOption>> SearchUsersAsync(
        string? search,
        CancellationToken cancellationToken = default);

    Task<SignableDocumentView?> CreateAsync(
        CreateSignableDocumentCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a document without sending it to the provider yet.
    /// </summary>
    Task<SignableDocumentView?> CreateDraftAsync(
        CreateDraftSignableDocumentCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the file of a draft that has not been sent to the provider yet.
    /// </summary>
    Task<SignableDocumentView?> ReplaceDraftAsync(
        Guid documentId,
        byte[] content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an existing draft to the signing provider.
    /// </summary>
    Task<SignableDocumentView?> SubmitAsync(
        Guid documentId,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a draft that was never sent to the provider.
    /// </summary>
    Task<bool> DeleteDraftAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a pending document as expired (for example, when the signing window ends).
    /// </summary>
    Task<bool> ExpirePendingAsync(
        Guid documentId,
        string reason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Signed documents and unsigned documents created less than a day ago.
    /// </summary>
    Task<IReadOnlyList<SignableDocumentView>> GetVisibleAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Unsigned documents created more than a day ago.
    /// </summary>
    Task<IReadOnlyList<SignableDocumentView>> GetHiddenAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Documents visible to the customer in their account: everything except drafts.
    /// </summary>
    Task<IReadOnlyList<SignableDocumentView>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the most recently signed document of the given kind for a user,
    /// for example a framework rental contract that can be reused for a repeat rental.
    /// </summary>
    Task<SignableDocumentView?> GetLatestSignedDocumentAsync(
        Guid userId,
        DocumentKind kind,
        CancellationToken cancellationToken = default);

    Task<SignableDocumentView?> RefreshAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<DocumentFileContent?> OpenFileAsync(
        Guid id,
        bool signed,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the signed PDF of a document only when it belongs to the given customer.
    /// </summary>
    Task<DocumentFileContent?> OpenSignedFileForUserAsync(
        Guid userId,
        Guid documentId,
        CancellationToken cancellationToken = default);
}
