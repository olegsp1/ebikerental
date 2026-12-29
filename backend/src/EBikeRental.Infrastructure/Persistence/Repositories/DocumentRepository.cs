using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence.Repositories;

public sealed class DocumentRepository(AppDbContext db) : IDocumentRepository
{
    public async Task<IReadOnlyList<User>> SearchUsersAsync(
        string? search,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var query = db.Users
            .AsNoTracking()
            .Where(user => user.Status == UserStatus.Active);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(user =>
                user.Phone.Contains(term) ||
                user.LastName.Contains(term) ||
                user.FirstName.Contains(term) ||
                (user.Email != null && user.Email.Contains(term)));
        }

        return await query
            .OrderBy(user => user.LastName)
            .ThenBy(user => user.FirstName)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<LegalDocument?> FindLegalDocumentAsync(
        LegalDocumentType type,
        string version,
        CancellationToken cancellationToken = default)
        => db.LegalDocuments.FirstOrDefaultAsync(
            document => document.DocType == type && document.Version == version,
            cancellationToken);

    public Task AddLegalDocumentAsync(
        LegalDocument document,
        CancellationToken cancellationToken = default)
        => db.LegalDocuments.AddAsync(document, cancellationToken).AsTask();

    public Task<UserAcceptance?> GetActiveAcceptanceAsync(
        Guid userId,
        Guid legalDocumentId,
        CancellationToken cancellationToken = default)
        => db.UserAcceptances
            .Where(acceptance =>
                acceptance.UserId == userId &&
                acceptance.DocumentId == legalDocumentId &&
                acceptance.RevokedAt == null)
            .OrderByDescending(acceptance => acceptance.AcceptedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddAcceptanceAsync(
        UserAcceptance acceptance,
        CancellationToken cancellationToken = default)
        => db.UserAcceptances.AddAsync(acceptance, cancellationToken).AsTask();

    public Task AddDocumentAsync(
        SignableDocument document,
        CancellationToken cancellationToken = default)
        => db.SignableDocuments.AddAsync(document, cancellationToken).AsTask();

    public Task<SignableDocument?> GetDocumentAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => db.SignableDocuments
            .Include(document => document.User)
            .FirstOrDefaultAsync(document => document.Id == id, cancellationToken);

    public async Task<IReadOnlyList<SignableDocument>> GetDocumentsAsync(
        CancellationToken cancellationToken = default)
        => await db.SignableDocuments
            .AsNoTracking()
            .Include(document => document.User)
            .OrderByDescending(document => document.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SignableDocument>> GetDocumentsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => await db.SignableDocuments
            .AsNoTracking()
            .Include(document => document.User)
            .Where(document => document.UserId == userId)
            .OrderByDescending(document => document.SignedAt ?? document.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<SignableDocument?> GetLatestSignedDocumentAsync(
        Guid userId,
        DocumentKind kind,
        CancellationToken cancellationToken = default)
        => db.SignableDocuments
            .Include(document => document.User)
            .Where(document =>
                document.UserId == userId &&
                document.Kind == kind &&
                document.Status == DocumentStatus.Signed)
            .OrderByDescending(document => document.SignedAt ?? document.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<DocumentSignature?> GetSignatureAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
        => db.DocumentSignatures.FirstOrDefaultAsync(
            signature => signature.DocumentId == documentId,
            cancellationToken);

    public Task AddSignatureAsync(
        DocumentSignature signature,
        CancellationToken cancellationToken = default)
        => db.DocumentSignatures.AddAsync(signature, cancellationToken).AsTask();

    public Task AddSigningEventAsync(
        SigningEvent signingEvent,
        CancellationToken cancellationToken = default)
        => db.SigningEvents.AddAsync(signingEvent, cancellationToken).AsTask();

    public void RemoveDocument(SignableDocument document)
        => db.SignableDocuments.Remove(document);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => db.SaveChangesAsync(cancellationToken);
}
