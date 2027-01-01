using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Documents;

public sealed class DocumentSigningService(
    IDocumentRepository documents,
    IDocumentStorage storage,
    IPodpislonClient podpislon,
    TimeProvider clock) : IDocumentSigningService
{
    private const string DocumentTemplateVersion = "1.0";
    private const string PepAgreementVersion = "1.0";
    private const long MaxDocumentBytes = 20 * 1024 * 1024;

    /// <summary>
    /// Unsigned documents older than this window are hidden from the main admin list and
    /// shown on the separate hidden-documents page.
    /// </summary>
    private static readonly TimeSpan UnsignedVisibilityWindow = TimeSpan.FromHours(24);

    public async Task<IReadOnlyList<UserOption>> SearchUsersAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        var users = await documents.SearchUsersAsync(search, 50, cancellationToken);

        return users
            .Select(user => new UserOption(
                user.Id,
                user.Phone,
                BuildFullName(user),
                user.Email))
            .ToList();
    }

    public async Task<SignableDocumentView?> CreateAsync(
        CreateSignableDocumentCommand command,
        CancellationToken cancellationToken = default)
    {
        var user = await documents.GetUserAsync(command.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        var content = await ReadAllAsync(command.Content, cancellationToken);
        if (content.Length == 0)
        {
            throw new ArgumentException("Document file is empty.", nameof(command));
        }

        if (content.Length > MaxDocumentBytes)
        {
            throw new ArgumentException("Document must be 20 MB or smaller.", nameof(command));
        }

        var (signerFullName, signerPhone) = NormalizeSigner(
            command.SignerFullName,
            command.SignerPhone);

        var contentHash = Sha256Hex(content);
        var fileKey = await storage.SaveAsync(
            new MemoryStream(content, writable: false),
            "application/pdf",
            cancellationToken);

        try
        {
            var template = await EnsureLegalDocumentAsync(
                LegalDocumentType.Offer,
                DocumentTemplateVersion,
                cancellationToken);

            var now = clock.GetUtcNow();
            var document = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TemplateId = template.Id,
                Kind = command.Kind,
                FileKey = fileKey,
                ContentHash = contentHash,
                Provider = "podpislon",
                SignerFullName = signerFullName,
                SignerPhone = signerPhone,
                Status = DocumentStatus.Draft,
                CreatedAt = now
            };

            await documents.AddDocumentAsync(document, cancellationToken);
            await documents.SaveChangesAsync(cancellationToken);

            try
            {
                var result = await podpislon.RequestSigningAsync(
                    BuildSigningRequest(document, user, command.FileName, content),
                    cancellationToken);

                if (!HasExternalSigner(document))
                {
                    var pepAgreement = await EnsureLegalDocumentAsync(
                        LegalDocumentType.PepAgreement,
                        PepAgreementVersion,
                        cancellationToken);

                    var acceptance = await documents.GetActiveAcceptanceAsync(
                        user.Id,
                        pepAgreement.Id,
                        cancellationToken);
                    if (acceptance is null)
                    {
                        acceptance = CreateAcceptance(
                            user.Id,
                            pepAgreement.Id,
                            command.IpAddress,
                            command.UserAgent);
                        await documents.AddAcceptanceAsync(acceptance, cancellationToken);
                    }
                }

                document.ExternalDocId = result.ExternalDocumentId;
                document.Status = DocumentStatus.Pending;

                await documents.AddSigningEventAsync(
                    CreateEvent(
                        document.Id,
                        "sent",
                        new
                        {
                            provider = "podpislon",
                            externalDocId = result.ExternalDocumentId,
                            signingLink = result.SigningLink
                        }),
                    cancellationToken);

                await documents.SaveChangesAsync(cancellationToken);

                return new SignableDocumentView(document, user, HasSignature: false);
            }
            catch
            {
                documents.RemoveDocument(document);
                await documents.SaveChangesAsync(cancellationToken);
                throw;
            }
        }
        catch
        {
            await storage.DeleteAsync(fileKey, cancellationToken);
            throw;
        }
    }

    public async Task<SignableDocumentView?> CreateDraftAsync(
        CreateDraftSignableDocumentCommand command,
        CancellationToken cancellationToken = default)
    {
        var user = await documents.GetUserAsync(command.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        if (command.Content.Length == 0)
        {
            throw new ArgumentException("Document file is empty.", nameof(command));
        }

        if (command.Content.Length > MaxDocumentBytes)
        {
            throw new ArgumentException("Document must be 20 MB or smaller.", nameof(command));
        }

        var (signerFullName, signerPhone) = NormalizeSigner(
            command.SignerFullName,
            command.SignerPhone);

        var fileKey = await storage.SaveAsync(
            new MemoryStream(command.Content, writable: false),
            "application/pdf",
            cancellationToken);

        try
        {
            var template = await EnsureLegalDocumentAsync(
                LegalDocumentType.Offer,
                DocumentTemplateVersion,
                cancellationToken);

            var document = new SignableDocument
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TemplateId = template.Id,
                Kind = command.Kind,
                FileKey = fileKey,
                ContentHash = Sha256Hex(command.Content),
                Provider = "podpislon",
                SignerFullName = signerFullName,
                SignerPhone = signerPhone,
                Status = DocumentStatus.Draft,
                CreatedAt = clock.GetUtcNow()
            };

            await documents.AddDocumentAsync(document, cancellationToken);
            await documents.SaveChangesAsync(cancellationToken);

            return new SignableDocumentView(document, user, HasSignature: false);
        }
        catch
        {
            await storage.DeleteAsync(fileKey, cancellationToken);
            throw;
        }
    }

    public async Task<SignableDocumentView?> ReplaceDraftAsync(
        Guid documentId,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(documentId, cancellationToken);
        if (document is null)
        {
            return null;
        }

        if (document.Status != DocumentStatus.Draft)
        {
            throw new InvalidOperationException(
                "Only a draft document can be replaced before signing.");
        }

        if (content.Length == 0)
        {
            throw new ArgumentException("Document file is empty.", nameof(content));
        }

        if (content.Length > MaxDocumentBytes)
        {
            throw new ArgumentException("Document must be 20 MB or smaller.", nameof(content));
        }

        var newFileKey = await storage.SaveAsync(
            new MemoryStream(content, writable: false),
            "application/pdf",
            cancellationToken);

        var oldFileKey = document.FileKey;
        var oldContentHash = document.ContentHash;

        document.FileKey = newFileKey;
        document.ContentHash = Sha256Hex(content);

        try
        {
            await documents.AddSigningEventAsync(
                CreateEvent(
                    document.Id,
                    "edited",
                    new { contentHash = document.ContentHash, size = content.Length }),
                cancellationToken);

            await documents.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            document.FileKey = oldFileKey;
            document.ContentHash = oldContentHash;
            await storage.DeleteAsync(newFileKey, cancellationToken);
            throw;
        }

        await storage.DeleteAsync(oldFileKey, cancellationToken);

        return new SignableDocumentView(document, document.User, HasSignature: false);
    }

    public async Task<SignableDocumentView?> SubmitAsync(
        Guid documentId,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(documentId, cancellationToken);
        if (document is null)
        {
            return null;
        }

        var signature = await documents.GetSignatureAsync(document.Id, cancellationToken);
        if (document.Status != DocumentStatus.Draft)
        {
            return new SignableDocumentView(document, document.User, signature is not null);
        }

        var user = document.User
            ?? await documents.GetUserAsync(document.UserId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        await using var stored = await storage.OpenReadAsync(document.FileKey, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Document file '{document.FileKey}' is missing from storage.");

        var content = await ReadAllAsync(stored, cancellationToken);

        var result = await podpislon.RequestSigningAsync(
            BuildSigningRequest(
                document,
                user,
                $"{DocumentKinds.ToApiValue(document.Kind)}-{document.Id}.pdf",
                content),
            cancellationToken);

        if (!HasExternalSigner(document))
        {
            // The legal representative signs outside the customer's account, so
            // the renter's PEP acceptance is not recorded for their signature.
            var pepAgreement = await EnsureLegalDocumentAsync(
                LegalDocumentType.PepAgreement,
                PepAgreementVersion,
                cancellationToken);

            var acceptance = await documents.GetActiveAcceptanceAsync(
                user.Id,
                pepAgreement.Id,
                cancellationToken);
            if (acceptance is null)
            {
                acceptance = CreateAcceptance(user.Id, pepAgreement.Id, ipAddress, userAgent);
                await documents.AddAcceptanceAsync(acceptance, cancellationToken);
            }
        }

        document.ExternalDocId = result.ExternalDocumentId;
        document.Status = DocumentStatus.Pending;

        await documents.AddSigningEventAsync(
            CreateEvent(
                document.Id,
                "sent",
                new
                {
                    provider = "podpislon",
                    externalDocId = result.ExternalDocumentId,
                    signingLink = result.SigningLink
                }),
            cancellationToken);

        await documents.SaveChangesAsync(cancellationToken);

        return new SignableDocumentView(document, user, HasSignature: false);
    }

    public async Task<bool> DeleteDraftAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(documentId, cancellationToken);
        if (document is null || document.Status != DocumentStatus.Draft)
        {
            return false;
        }

        var fileKey = document.FileKey;
        documents.RemoveDocument(document);
        await documents.SaveChangesAsync(cancellationToken);
        await storage.DeleteAsync(fileKey, cancellationToken);

        return true;
    }

    public async Task<bool> ExpirePendingAsync(
        Guid documentId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(documentId, cancellationToken);
        if (document is null)
        {
            return false;
        }

        if (document.Status == DocumentStatus.Expired)
        {
            return true;
        }

        if (document.Status != DocumentStatus.Pending)
        {
            return false;
        }

        document.Status = DocumentStatus.Expired;
        document.ExpiresAt ??= clock.GetUtcNow();
        await documents.AddSigningEventAsync(
            CreateEvent(
                document.Id,
                "expired",
                new { reason }),
            cancellationToken);
        await documents.SaveChangesAsync(cancellationToken);

        return true;
    }

    public Task<IReadOnlyList<SignableDocumentView>> GetVisibleAsync(
        CancellationToken cancellationToken = default)
        => GetByVisibilityAsync(hidden: false, cancellationToken);

    public Task<IReadOnlyList<SignableDocumentView>> GetHiddenAsync(
        CancellationToken cancellationToken = default)
        => GetByVisibilityAsync(hidden: true, cancellationToken);

    public async Task<IReadOnlyList<SignableDocumentView>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var list = await documents.GetDocumentsForUserAsync(userId, cancellationToken);
        return list
            .Where(document => document.Status != DocumentStatus.Draft)
            .Select(document => new SignableDocumentView(
                document,
                document.User,
                document.Status == DocumentStatus.Signed))
            .ToList();
    }

    public async Task<SignableDocumentView?> GetLatestSignedDocumentAsync(
        Guid userId,
        DocumentKind kind,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetLatestSignedDocumentAsync(
            userId,
            kind,
            cancellationToken);
        return document is null
            ? null
            : new SignableDocumentView(document, document.User, HasSignature: true);
    }

    private async Task<IReadOnlyList<SignableDocumentView>> GetByVisibilityAsync(
        bool hidden,
        CancellationToken cancellationToken)
    {
        var list = await documents.GetDocumentsAsync(cancellationToken);
        var cutoff = clock.GetUtcNow() - UnsignedVisibilityWindow;

        return list
            .Where(document => IsHidden(document, cutoff) == hidden)
            .Select(document => new SignableDocumentView(
                document,
                document.User,
                document.Status == DocumentStatus.Signed))
            .ToList();
    }

    private static bool IsHidden(SignableDocument document, DateTimeOffset cutoff)
        => document.Status != DocumentStatus.Signed && document.CreatedAt < cutoff;

    public async Task<SignableDocumentView?> RefreshAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(id, cancellationToken);
        if (document is null)
        {
            return null;
        }

        var signature = await documents.GetSignatureAsync(id, cancellationToken);

        if (document.Status is DocumentStatus.Signed or DocumentStatus.Cancelled or DocumentStatus.Expired)
        {
            return new SignableDocumentView(document, document.User, signature is not null);
        }

        if (string.IsNullOrWhiteSpace(document.ExternalDocId))
        {
            return new SignableDocumentView(document, document.User, signature is not null);
        }

        var state = await podpislon.GetDocumentAsync(document.ExternalDocId, cancellationToken);
        if (state is null)
        {
            return new SignableDocumentView(document, document.User, signature is not null);
        }

        if (state.Status == "30")
        {
            if (signature is null)
            {
                signature = await EnsureSignatureAsync(document, state, cancellationToken);
                if (signature is null)
                {
                    await documents.AddSigningEventAsync(
                        CreateEvent(
                            document.Id,
                            "signed_file_unavailable",
                            new { providerStatus = state.Status }),
                        cancellationToken);
                    await documents.SaveChangesAsync(cancellationToken);

                    return new SignableDocumentView(document, document.User, HasSignature: false);
                }
            }

            if (document.Status != DocumentStatus.Signed)
            {
                document.Status = DocumentStatus.Signed;
                document.SignedAt = state.SignedAt ?? clock.GetUtcNow();

                await documents.AddSigningEventAsync(
                    CreateEvent(
                        document.Id,
                        "signed",
                        new { providerStatus = state.Status, signedAt = document.SignedAt }),
                    cancellationToken);

                await documents.SaveChangesAsync(cancellationToken);
            }

            return new SignableDocumentView(document, document.User, HasSignature: true);
        }

        var mappedStatus = MapProviderStatus(state.Status);
        if (mappedStatus != document.Status)
        {
            document.Status = mappedStatus;

            await documents.AddSigningEventAsync(
                CreateEvent(
                    document.Id,
                    mappedStatus == DocumentStatus.Cancelled ? "cancelled" : "status_changed",
                    new { providerStatus = state.Status }),
                cancellationToken);

            await documents.SaveChangesAsync(cancellationToken);
        }

        return new SignableDocumentView(document, document.User, signature is not null);
    }

    public async Task<DocumentFileContent?> OpenFileAsync(
        Guid id,
        bool signed,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(id, cancellationToken);
        return document is null
            ? null
            : await OpenFileCoreAsync(document, signed, cancellationToken);
    }

    public async Task<DocumentFileContent?> OpenSignedFileForUserAsync(
        Guid userId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentAsync(documentId, cancellationToken);
        if (document is null || document.UserId != userId)
        {
            return null;
        }

        return await OpenFileCoreAsync(document, signed: true, cancellationToken);
    }

    private async Task<DocumentFileContent?> OpenFileCoreAsync(
        SignableDocument document,
        bool signed,
        CancellationToken cancellationToken)
    {
        var id = document.Id;
        string fileKey;
        if (signed)
        {
            var signature = await documents.GetSignatureAsync(id, cancellationToken);
            if (signature is null)
            {
                return null;
            }

            fileKey = signature.SignedFileKey;
        }
        else
        {
            fileKey = document.FileKey;
        }

        var content = await storage.OpenReadAsync(fileKey, cancellationToken);
        if (content is null)
        {
            return null;
        }

        var fileName = $"{DocumentKinds.ToApiValue(document.Kind)}-{document.Id}"
            + (signed ? "-signed.pdf" : ".pdf");

        return new DocumentFileContent(content, "application/pdf", fileName);
    }

    private async Task<DocumentSignature?> EnsureSignatureAsync(
        SignableDocument document,
        PodpislonDocumentState state,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(document.ExternalDocId))
        {
            return null;
        }

        var signedFile = await podpislon.GetDocumentFileAsync(
            document.ExternalDocId,
            cancellationToken);
        if (signedFile is null)
        {
            return null;
        }

        var signedFileKey = await storage.SaveAsync(
            new MemoryStream(signedFile.Content, writable: false),
            "application/pdf",
            cancellationToken);

        UserAcceptance? acceptance = null;
        if (!HasExternalSigner(document))
        {
            var pepAgreement = await EnsureLegalDocumentAsync(
                LegalDocumentType.PepAgreement,
                PepAgreementVersion,
                cancellationToken);

            acceptance = await documents.GetActiveAcceptanceAsync(
                document.UserId,
                pepAgreement.Id,
                cancellationToken);
            if (acceptance is null)
            {
                acceptance = CreateAcceptance(document.UserId, pepAgreement.Id, null, null);
                await documents.AddAcceptanceAsync(acceptance, cancellationToken);
            }
        }

        var signedAt = state.SignedAt ?? clock.GetUtcNow();
        var signature = new DocumentSignature
        {
            Id = Guid.NewGuid(),
            DocumentId = document.Id,
            UserId = document.UserId,
            SignatureType = "pep",
            PepAgreementAcceptanceId = acceptance?.Id,
            SignerFullName = document.SignerFullName,
            PhoneAtSigning = HasExternalSigner(document)
                ? document.SignerPhone!
                : document.User?.Phone ?? string.Empty,
            SignedAt = signedAt,
            OriginalHash = document.ContentHash,
            SignedHash = Sha256Hex(signedFile.Content),
            SignedFileKey = signedFileKey,
            ProtocolFileKey = null,
            ProviderProof = state.ProviderPayload,
            IpAddress = null,
            UserAgent = null,
            CreatedAt = clock.GetUtcNow()
        };

        await documents.AddSignatureAsync(signature, cancellationToken);

        return signature;
    }

    private async Task<LegalDocument> EnsureLegalDocumentAsync(
        LegalDocumentType type,
        string version,
        CancellationToken cancellationToken)
    {
        var existing = await documents.FindLegalDocumentAsync(type, version, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var document = new LegalDocument
        {
            Id = Guid.NewGuid(),
            DocType = type,
            Version = version,
            ContentHash = Sha256Hex($"{type}:{version}:uploaded-document"),
            PublishedAt = clock.GetUtcNow()
        };

        await documents.AddLegalDocumentAsync(document, cancellationToken);

        return document;
    }

    private UserAcceptance CreateAcceptance(
        Guid userId,
        Guid legalDocumentId,
        string? ipAddress,
        string? userAgent)
    {
        IPAddress? ip = null;
        if (!string.IsNullOrWhiteSpace(ipAddress) && IPAddress.TryParse(ipAddress, out var parsed))
        {
            ip = parsed;
        }

        return new UserAcceptance
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DocumentId = legalDocumentId,
            AcceptedAt = clock.GetUtcNow(),
            IpAddress = ip,
            UserAgent = userAgent
        };
    }

    private SigningEvent CreateEvent(Guid documentId, string name, object details) => new()
    {
        DocumentId = documentId,
        Event = name,
        Details = JsonSerializer.Serialize(details),
        At = clock.GetUtcNow()
    };

    private static async Task<byte[]> ReadAllAsync(Stream source, CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static string Sha256Hex(byte[] content)
        => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static string Sha256Hex(string content)
        => Sha256Hex(Encoding.UTF8.GetBytes(content));

    private static bool HasExternalSigner(SignableDocument document)
        => !string.IsNullOrWhiteSpace(document.SignerFullName) &&
           !string.IsNullOrWhiteSpace(document.SignerPhone);

    private static (string? FullName, string? Phone) NormalizeSigner(
        string? signerFullName,
        string? signerPhone)
    {
        var fullName = string.IsNullOrWhiteSpace(signerFullName)
            ? null
            : signerFullName.Trim();
        var phone = string.IsNullOrWhiteSpace(signerPhone)
            ? null
            : signerPhone.Trim();

        if ((fullName is null) != (phone is null))
        {
            throw new ArgumentException(
                "Signer full name and phone must be provided together.");
        }

        if (fullName is not null)
        {
            if (fullName.Length > 255 || phone!.Length > 20)
            {
                throw new ArgumentException("Signer data is too long.");
            }

            _ = SplitFullName(fullName);
        }

        return (fullName, phone);
    }

    private static PodpislonSigningRequest BuildSigningRequest(
        SignableDocument document,
        User user,
        string fileName,
        byte[] content)
    {
        if (HasExternalSigner(document))
        {
            var (firstName, lastName, middleName) = SplitFullName(document.SignerFullName!);
            return new PodpislonSigningRequest(
                document.Id,
                fileName,
                content,
                document.SignerPhone!,
                firstName,
                lastName,
                middleName);
        }

        return new PodpislonSigningRequest(
            document.Id,
            fileName,
            content,
            user.Phone,
            user.FirstName,
            user.LastName,
            user.MiddleName);
    }

    private static (string FirstName, string LastName, string? MiddleName) SplitFullName(
        string fullName)
    {
        var parts = fullName
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            throw new ArgumentException(
                "Signer full name must contain at least last name and first name.");
        }

        var middleName = parts.Length > 2
            ? string.Join(" ", parts.Skip(2))
            : null;
        return (parts[1], parts[0], middleName);
    }

    private static string BuildFullName(User user)
        => string.Join(
            " ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

    private static DocumentStatus MapProviderStatus(string status) => status switch
    {
        "40" => DocumentStatus.Cancelled,
        _ => DocumentStatus.Pending
    };
}
