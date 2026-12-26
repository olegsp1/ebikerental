using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Documents;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.UnitTests;

public sealed class DocumentSigningServiceTests
{
    [Fact]
    public async Task CreateAsync_SendsDocumentAndPersistsMetadata()
    {
        var user = CreateUser();
        var repository = new FakeDocumentRepository();
        repository.Users.Add(user);
        var storage = new FakeDocumentStorage();
        var podpislon = new FakePodpislonClient();
        var service = new DocumentSigningService(repository, storage, podpislon, TimeProvider.System);

        var result = await service.CreateAsync(new CreateSignableDocumentCommand(
            user.Id,
            DocumentKind.RentalContract,
            "contract.pdf",
            "application/pdf",
            new MemoryStream([1, 2, 3]),
            "127.0.0.1",
            "unit-test"));

        Assert.NotNull(result);
        Assert.Equal(DocumentStatus.Pending, result!.Document.Status);
        Assert.Equal("123", result.Document.ExternalDocId);
        Assert.Equal(64, result.Document.ContentHash.Length);
        Assert.Single(repository.Documents);
        Assert.Contains(repository.LegalDocuments, document => document.DocType == LegalDocumentType.Offer);
        Assert.Contains(repository.LegalDocuments, document => document.DocType == LegalDocumentType.PepAgreement);
        Assert.Single(repository.Acceptances);
        Assert.Contains(repository.Events, signingEvent => signingEvent.Event == "sent");
        Assert.Single(storage.Saved);
        Assert.NotNull(podpislon.LastRequest);
        Assert.Equal(user.Phone, podpislon.LastRequest!.PhoneNumber);
        Assert.Equal("contract.pdf", podpislon.LastRequest.FileName);
    }

    [Fact]
    public async Task CreateAsync_ReturnsNullForUnknownUser()
    {
        var service = new DocumentSigningService(
            new FakeDocumentRepository(),
            new FakeDocumentStorage(),
            new FakePodpislonClient(),
            TimeProvider.System);

        var result = await service.CreateAsync(new CreateSignableDocumentCommand(
            Guid.NewGuid(),
            DocumentKind.RentalContract,
            "contract.pdf",
            "application/pdf",
            new MemoryStream([1, 2, 3]),
            null,
            null));

        Assert.Null(result);
    }

    [Fact]
    public async Task RefreshAsync_StoresSignedFileAndSignature()
    {
        var user = CreateUser();
        var repository = new FakeDocumentRepository();
        repository.Users.Add(user);

        var pepAgreement = CreatePepAgreement();
        repository.LegalDocuments.Add(pepAgreement);
        repository.Acceptances.Add(new UserAcceptance
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            DocumentId = pepAgreement.Id,
            AcceptedAt = DateTimeOffset.UtcNow
        });

        var document = CreateDocument(user, pepAgreement);
        repository.Documents.Add(document);

        var storage = new FakeDocumentStorage();
        var podpislon = new FakePodpislonClient
        {
            State = new PodpislonDocumentState("123", "30", null, "{\"id\":123}"),
            File = new PodpislonSignedFile("application/pdf", [9, 9, 9])
        };

        var service = new DocumentSigningService(repository, storage, podpislon, TimeProvider.System);

        var result = await service.RefreshAsync(document.Id);

        Assert.NotNull(result);
        Assert.Equal(DocumentStatus.Signed, result!.Document.Status);
        Assert.True(result.HasSignature);
        Assert.Single(repository.Signatures);
        Assert.Equal(64, repository.Signatures[0].SignedHash.Length);
        Assert.Contains(repository.Events, signingEvent => signingEvent.Event == "signed");
        Assert.Single(storage.Saved);
    }

    [Fact]
    public async Task RefreshAsync_KeepsPendingWhenSignedFileIsUnavailable()
    {
        var user = CreateUser();
        var repository = new FakeDocumentRepository();
        repository.Users.Add(user);

        var pepAgreement = CreatePepAgreement();
        repository.LegalDocuments.Add(pepAgreement);
        repository.Acceptances.Add(new UserAcceptance
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            DocumentId = pepAgreement.Id,
            AcceptedAt = DateTimeOffset.UtcNow
        });

        var document = CreateDocument(user, pepAgreement);
        repository.Documents.Add(document);

        var service = new DocumentSigningService(
            repository,
            new FakeDocumentStorage(),
            new FakePodpislonClient
            {
                State = new PodpislonDocumentState("123", "30", null, "{\"id\":123}"),
                File = null
            },
            TimeProvider.System);

        var result = await service.RefreshAsync(document.Id);

        Assert.NotNull(result);
        Assert.Equal(DocumentStatus.Pending, result!.Document.Status);
        Assert.False(result.HasSignature);
        Assert.Contains(
            repository.Events,
            signingEvent => signingEvent.Event == "signed_file_unavailable");
    }

    [Fact]
    public async Task GetVisibleAndHidden_SplitUnsignedDocumentsOlderThanADay()
    {
        var user = CreateUser();
        var template = CreatePepAgreement();
        var repository = new FakeDocumentRepository();
        repository.Users.Add(user);
        repository.LegalDocuments.Add(template);

        var now = DateTimeOffset.UtcNow;

        var recentPending = CreateDocument(user, template);
        recentPending.CreatedAt = now.AddHours(-2);

        var oldPending = CreateDocument(user, template);
        oldPending.CreatedAt = now.AddHours(-30);

        var oldSigned = CreateDocument(user, template);
        oldSigned.Status = DocumentStatus.Signed;
        oldSigned.CreatedAt = now.AddDays(-3);

        var oldDraft = CreateDocument(user, template);
        oldDraft.Status = DocumentStatus.Draft;
        oldDraft.CreatedAt = now.AddDays(-2);

        repository.Documents.AddRange([recentPending, oldPending, oldSigned, oldDraft]);

        var service = new DocumentSigningService(
            repository,
            new FakeDocumentStorage(),
            new FakePodpislonClient(),
            TimeProvider.System);

        var visible = await service.GetVisibleAsync();
        var hidden = await service.GetHiddenAsync();

        Assert.Contains(visible, view => view.Document.Id == recentPending.Id);
        Assert.Contains(visible, view => view.Document.Id == oldSigned.Id);
        Assert.True(visible.Single(view => view.Document.Id == oldSigned.Id).HasSignature);
        Assert.DoesNotContain(visible, view => view.Document.Id == oldPending.Id);
        Assert.DoesNotContain(visible, view => view.Document.Id == oldDraft.Id);

        Assert.Contains(hidden, view => view.Document.Id == oldPending.Id);
        Assert.Contains(hidden, view => view.Document.Id == oldDraft.Id);
        Assert.DoesNotContain(hidden, view => view.Document.Id == recentPending.Id);
        Assert.DoesNotContain(hidden, view => view.Document.Id == oldSigned.Id);
    }

    private static User CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        Phone = "+79990000000",
        FirstName = "Иван",
        LastName = "Иванов",
        Status = UserStatus.Active,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static LegalDocument CreatePepAgreement() => new()
    {
        Id = Guid.NewGuid(),
        DocType = LegalDocumentType.PepAgreement,
        Version = "1.0",
        ContentHash = new string('b', 64),
        PublishedAt = DateTimeOffset.UtcNow
    };

    private static SignableDocument CreateDocument(User user, LegalDocument template) => new()
    {
        Id = Guid.NewGuid(),
        UserId = user.Id,
        User = user,
        TemplateId = template.Id,
        Kind = DocumentKind.RentalContract,
        FileKey = "original.pdf",
        ContentHash = new string('a', 64),
        Provider = "podpislon",
        ExternalDocId = "123",
        Status = DocumentStatus.Pending,
        CreatedAt = DateTimeOffset.UtcNow
    };

    private sealed class FakeDocumentRepository : IDocumentRepository
    {
        public List<User> Users { get; } = [];
        public List<LegalDocument> LegalDocuments { get; } = [];
        public List<UserAcceptance> Acceptances { get; } = [];
        public List<SignableDocument> Documents { get; } = [];
        public List<DocumentSignature> Signatures { get; } = [];
        public List<SigningEvent> Events { get; } = [];

        public Task<IReadOnlyList<User>> SearchUsersAsync(
            string? search,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<User>>(Users);

        public Task<User?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(user => user.Id == userId));

        public Task<LegalDocument?> FindLegalDocumentAsync(
            LegalDocumentType type,
            string version,
            CancellationToken cancellationToken = default)
            => Task.FromResult(LegalDocuments.FirstOrDefault(
                document => document.DocType == type && document.Version == version));

        public Task AddLegalDocumentAsync(
            LegalDocument document,
            CancellationToken cancellationToken = default)
        {
            LegalDocuments.Add(document);
            return Task.CompletedTask;
        }

        public Task<UserAcceptance?> GetActiveAcceptanceAsync(
            Guid userId,
            Guid legalDocumentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Acceptances.FirstOrDefault(acceptance =>
                acceptance.UserId == userId &&
                acceptance.DocumentId == legalDocumentId &&
                acceptance.RevokedAt is null));

        public Task AddAcceptanceAsync(
            UserAcceptance acceptance,
            CancellationToken cancellationToken = default)
        {
            Acceptances.Add(acceptance);
            return Task.CompletedTask;
        }

        public Task AddDocumentAsync(
            SignableDocument document,
            CancellationToken cancellationToken = default)
        {
            Documents.Add(document);
            return Task.CompletedTask;
        }

        public Task<SignableDocument?> GetDocumentAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Documents.FirstOrDefault(document => document.Id == id));

        public Task<IReadOnlyList<SignableDocument>> GetDocumentsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SignableDocument>>(Documents);

        public Task<SignableDocument?> GetLatestSignedDocumentAsync(
            Guid userId,
            DocumentKind kind,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Documents
                .Where(document =>
                    document.UserId == userId &&
                    document.Kind == kind &&
                    document.Status == DocumentStatus.Signed)
                .OrderByDescending(document => document.SignedAt ?? document.CreatedAt)
                .FirstOrDefault());

        public Task<DocumentSignature?> GetSignatureAsync(
            Guid documentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Signatures.FirstOrDefault(
                signature => signature.DocumentId == documentId));

        public Task AddSignatureAsync(
            DocumentSignature signature,
            CancellationToken cancellationToken = default)
        {
            Signatures.Add(signature);
            return Task.CompletedTask;
        }

        public Task AddSigningEventAsync(
            SigningEvent signingEvent,
            CancellationToken cancellationToken = default)
        {
            Events.Add(signingEvent);
            return Task.CompletedTask;
        }

        public void RemoveDocument(SignableDocument document)
            => Documents.Remove(document);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeDocumentStorage : IDocumentStorage
    {
        public List<(string Key, byte[] Content, string ContentType)> Saved { get; } = [];
        private readonly Dictionary<string, byte[]> files = [];

        public async Task<string> SaveAsync(
            Stream content,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            await using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            var bytes = buffer.ToArray();
            var key = $"file-{Saved.Count}.pdf";
            Saved.Add((key, bytes, contentType));
            files[key] = bytes;
            return key;
        }

        public Task<Stream?> OpenReadAsync(
            string fileKey,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(
                files.TryGetValue(fileKey, out var content)
                    ? new MemoryStream(content)
                    : null);

        public Task DeleteAsync(string fileKey, CancellationToken cancellationToken = default)
        {
            files.Remove(fileKey);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePodpislonClient : IPodpislonClient
    {
        public PodpislonSigningRequest? LastRequest { get; private set; }
        public PodpislonDocumentState? State { get; set; }
        public PodpislonSignedFile? File { get; set; }

        public Task<PodpislonSigningRequestResult> RequestSigningAsync(
            PodpislonSigningRequest request,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(new PodpislonSigningRequestResult(
                "123",
                "pending",
                "https://podpislon.test/sign/123"));
        }

        public Task<PodpislonDocumentState?> GetDocumentAsync(
            string externalDocumentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(State);

        public Task<PodpislonSignedFile?> GetDocumentFileAsync(
            string externalDocumentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(File);
    }
}
