using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Abstractions;

public interface IDocumentRepository
{
    Task<IReadOnlyList<User>> SearchUsersAsync(
        string? search,
        int limit,
        CancellationToken cancellationToken = default);

    Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<LegalDocument?> FindLegalDocumentAsync(
        LegalDocumentType type,
        string version,
        CancellationToken cancellationToken = default);

    Task AddLegalDocumentAsync(
        LegalDocument document,
        CancellationToken cancellationToken = default);

    Task<UserAcceptance?> GetActiveAcceptanceAsync(
        Guid userId,
        Guid legalDocumentId,
        CancellationToken cancellationToken = default);

    Task AddAcceptanceAsync(
        UserAcceptance acceptance,
        CancellationToken cancellationToken = default);

    Task AddDocumentAsync(
        SignableDocument document,
        CancellationToken cancellationToken = default);

    Task<SignableDocument?> GetDocumentAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SignableDocument>> GetDocumentsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SignableDocument>> GetDocumentsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SignableDocument?> GetLatestSignedDocumentAsync(
        Guid userId,
        DocumentKind kind,
        CancellationToken cancellationToken = default);

    Task<DocumentSignature?> GetSignatureAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task AddSignatureAsync(
        DocumentSignature signature,
        CancellationToken cancellationToken = default);

    Task AddSigningEventAsync(
        SigningEvent signingEvent,
        CancellationToken cancellationToken = default);

    void RemoveDocument(SignableDocument document);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
