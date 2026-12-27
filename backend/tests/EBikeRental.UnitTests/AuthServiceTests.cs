using EBikeRental.Application.Auth;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Auth;

namespace EBikeRental.UnitTests;

public sealed class AuthServiceTests
{
    [Fact]
    public void Pbkdf2PasswordHasher_HashAndVerify()
    {
        var hasher = new Pbkdf2PasswordHasher();

        var hash = hasher.Hash("secret123");

        Assert.NotEqual("secret123", hash);
        Assert.True(hasher.Verify("secret123", hash));
        Assert.False(hasher.Verify("secret124", hash));
    }

    [Fact]
    public async Task PhoneAuth_CallConfirmed_RequiresRegistrationForNewPhone()
    {
        var repository = new FakeAuthRepository();
        var verifier = new FakeCallVerifier();
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            verifier,
            new PhoneAuthOptions { CallTtlMinutes = 5 },
            TimeProvider.System);

        var started = await service.StartCallVerificationAsync("8 900 000-00-00", "127.0.0.1");

        Assert.Equal("+79000000000", started.CallPhone);
        Assert.Equal("+79000000000", verifier.LastPhone);
        Assert.Equal("127.0.0.1", verifier.LastIpAddress);
        var stored = Assert.Single(repository.Calls);
        Assert.Equal("+79000000000", stored.Phone);
        Assert.Equal("check-1", stored.ProviderCheckId);
        Assert.Null(stored.ConfirmedAt);

        var pending = await service.GetCallVerificationAsync(stored.Id);
        Assert.Equal(PhoneVerificationStatus.Pending, pending.Status);
        Assert.Null(pending.Session);
        Assert.Null(pending.RegistrationToken);

        verifier.State = PhoneCallState.Confirmed;
        var verified = await service.GetCallVerificationAsync(stored.Id);

        Assert.Equal(PhoneVerificationStatus.RegistrationRequired, verified.Status);
        Assert.Null(verified.Session);
        Assert.Equal("reg:+79000000000", verified.RegistrationToken);
        Assert.NotNull(stored.ConsumedAt);

        var session = await service.RegisterAsync(
            verified.RegistrationToken,
            new CustomerProfile(
                "  Иванов ",
                " Пётр ",
                null,
                "  Ivanov@Example.COM ",
                PrivacyPolicyAccepted: true,
                PersonalDataConsentAccepted: true));

        Assert.Equal("customer-token", session.AccessToken);
        Assert.Equal("customer", session.Role);
        var user = Assert.Single(repository.Users);
        Assert.Equal("+79000000000", user.Phone);
        Assert.Equal("ivanov@example.com", user.Email);
        Assert.Equal("Иванов", user.LastName);
        Assert.Equal("Пётр", user.FirstName);
        Assert.Null(user.BirthDate);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(2, repository.LegalDocuments.Count);
        Assert.Contains(repository.LegalDocuments, d => d.DocType == LegalDocumentType.PrivacyPolicy);
        Assert.Contains(repository.LegalDocuments, d => d.DocType == LegalDocumentType.PdConsent);
        Assert.Equal(2, repository.Acceptances.Count);
        Assert.All(repository.Acceptances, acceptance =>
        {
            Assert.Equal(user.Id, acceptance.UserId);
            Assert.Contains(repository.LegalDocuments, d => d.Id == acceptance.DocumentId);
        });

        var consumed = await Assert.ThrowsAsync<AuthException>(
            () => service.GetCallVerificationAsync(stored.Id));
        Assert.Equal(404, consumed.StatusCode);
    }

    [Fact]
    public async Task PhoneAuth_Registration_RequiresAllConsents()
    {
        var repository = new FakeAuthRepository();
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);

        var exception = await Assert.ThrowsAsync<AuthException>(() =>
            service.RegisterAsync(
                "reg:+79000000000",
                new CustomerProfile(
                    "Иванов",
                    "Пётр",
                    null,
                    "ivanov@example.com",
                    PrivacyPolicyAccepted: true,
                    PersonalDataConsentAccepted: false)));

        Assert.Equal("consent_required", exception.Code);
        Assert.Equal(400, exception.StatusCode);
        Assert.Empty(repository.Users);
        Assert.Empty(repository.Acceptances);
    }

    [Fact]
    public async Task PhoneAuth_Registration_RejectsNonLetterNames()
    {
        var repository = new FakeAuthRepository();
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);
        var validProfile = new CustomerProfile(
            "Иванов",
            "Пётр",
            "Иванович",
            "ivanov@example.com",
            PrivacyPolicyAccepted: true,
            PersonalDataConsentAccepted: true);

        foreach (var invalidProfile in new[]
        {
            validProfile with { LastName = "Иванов1" },
            validProfile with { FirstName = "Пётр!" },
            validProfile with { MiddleName = "Иван ович" },
            validProfile with { MiddleName = "Иванович-" }
        })
        {
            var exception = await Assert.ThrowsAsync<AuthException>(() =>
                service.RegisterAsync("reg:+79000000000", invalidProfile));
            Assert.Equal("invalid_profile", exception.Code);
            Assert.Equal(400, exception.StatusCode);
        }

        Assert.Empty(repository.Users);
        Assert.Empty(repository.Acceptances);

        var latin = await service.RegisterAsync(
            "reg:+79000000000",
            validProfile with
            {
                LastName = "Ivanov",
                FirstName = "Petr",
                MiddleName = "Ivanovich"
            });
        Assert.Equal("customer-token", latin.AccessToken);
        Assert.Single(repository.Users);
    }

    [Fact]
    public async Task PhoneAuth_Registration_RejectsInvalidEmailAndAllowsSharedEmail()
    {
        var repository = new FakeAuthRepository();
        repository.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Phone = "+79001111111",
            Email = "taken@example.com",
            LastName = "Петров",
            FirstName = "Иван",
            BirthDate = new DateOnly(1985, 1, 1),
            Status = UserStatus.Active
        });
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);
        var validProfile = new CustomerProfile(
            "Иванов",
            "Пётр",
            null,
            "not-an-email",
            PrivacyPolicyAccepted: true,
            PersonalDataConsentAccepted: true);

        var invalid = await Assert.ThrowsAsync<AuthException>(() =>
            service.RegisterAsync("reg:+79000000000", validProfile));
        Assert.Equal("invalid_email", invalid.Code);

        var shared = await service.RegisterAsync(
            "reg:+79000000000",
            validProfile with { Email = "TAKEN@example.com" });
        Assert.Equal("customer-token", shared.AccessToken);
        Assert.Equal(2, repository.Users.Count);
        var registered = Assert.Single(
            repository.Users,
            user => user.Phone == "+79000000000");
        Assert.Equal("taken@example.com", registered.Email);
        Assert.Equal(2, repository.Acceptances.Count);
        Assert.All(
            repository.Acceptances,
            acceptance => Assert.Equal(registered.Id, acceptance.UserId));
    }

    [Fact]
    public async Task PhoneAuth_RegisteredPhone_GetsCustomerToken()
    {
        var repository = new FakeAuthRepository();
        repository.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Phone = "+79000000000",
            LastName = "Иванов",
            FirstName = "Пётр",
            BirthDate = new DateOnly(1990, 5, 12),
            Status = UserStatus.Active
        });

        var verifier = new FakeCallVerifier { State = PhoneCallState.Confirmed };
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            verifier,
            new PhoneAuthOptions { CallTtlMinutes = 5 },
            TimeProvider.System);

        var started = await service.StartCallVerificationAsync("+79000000000");
        var verified = await service.GetCallVerificationAsync(started.VerificationId);

        Assert.Equal(PhoneVerificationStatus.Authenticated, verified.Status);
        Assert.NotNull(verified.Session);
        Assert.Equal("customer-token", verified.Session!.AccessToken);
        Assert.Null(verified.RegistrationToken);
    }

    [Fact]
    public async Task PhoneAuth_ProviderRejectsCall_ExpiresVerification()
    {
        var repository = new FakeAuthRepository();
        var verifier = new FakeCallVerifier { State = PhoneCallState.Expired };
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            verifier,
            new PhoneAuthOptions { CallTtlMinutes = 5 },
            TimeProvider.System);

        var started = await service.StartCallVerificationAsync("+79000000000");
        var expired = await service.GetCallVerificationAsync(started.VerificationId);

        Assert.Equal(PhoneVerificationStatus.Expired, expired.Status);
        Assert.Null(expired.Session);
        Assert.Null(expired.RegistrationToken);
        Assert.NotNull(Assert.Single(repository.Calls).ConsumedAt);
    }

    [Fact]
    public async Task PhoneAuth_UnknownVerification_IsNotFound()
    {
        var service = new PhoneAuthService(
            new FakeAuthRepository(),
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);

        var exception = await Assert.ThrowsAsync<AuthException>(
            () => service.GetCallVerificationAsync(Guid.NewGuid()));
        Assert.Equal("verification_not_found", exception.Code);
        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task PhoneAuth_StartCall_RejectsInvalidPhone()
    {
        var service = new PhoneAuthService(
            new FakeAuthRepository(),
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);

        var exception = await Assert.ThrowsAsync<AuthException>(
            () => service.StartCallVerificationAsync("+1 555 000-00-00"));
        Assert.Equal("invalid_phone", exception.Code);
    }

    [Fact]
    public async Task AdminAuth_CreateAdminAndLogsIn()
    {
        var repository = new FakeAuthRepository();
        var service = new AdminAuthService(
            repository,
            new Pbkdf2PasswordHasher(),
            new FakeTokenIssuer(),
            TimeProvider.System);

        var created = await service.CreateAdminAsync(
            " Manager ",
            "secret123",
            AdminRole.Manager);

        Assert.Equal("manager", created.Login);
        Assert.Equal(AdminRole.Manager, created.Role);
        Assert.NotEqual("secret123", created.PasswordHash);
        var admin = Assert.Single(repository.Admins);
        Assert.Same(created, admin);

        var loggedIn = await service.LoginAsync("MANAGER", "secret123");
        Assert.Equal("admin-token", loggedIn.AccessToken);
        Assert.Equal("admin", loggedIn.Role);
        Assert.Equal("manager", loggedIn.AdminRole);
        Assert.NotNull(admin.LastLoginAt);

        var failed = await Assert.ThrowsAsync<AuthException>(
            () => service.LoginAsync("manager", "wrong-password"));
        Assert.Equal(401, failed.StatusCode);
        Assert.Equal("invalid_credentials", failed.Code);
    }

    [Fact]
    public async Task AdminAuth_CreateAdmin_RejectsDuplicateLogin()
    {
        var repository = new FakeAuthRepository();
        var service = new AdminAuthService(
            repository,
            new Pbkdf2PasswordHasher(),
            new FakeTokenIssuer(),
            TimeProvider.System);

        await service.CreateAdminAsync("admin", "secret123", AdminRole.Manager);

        var duplicate = await Assert.ThrowsAsync<AuthException>(
            () => service.CreateAdminAsync("ADMIN", "secret123", AdminRole.Manager));
        Assert.Equal("login_taken", duplicate.Code);
        Assert.Equal(409, duplicate.StatusCode);
    }

    [Fact]
    public async Task AdminAuth_ListsAdmins()
    {
        var repository = new FakeAuthRepository();
        var service = new AdminAuthService(
            repository,
            new Pbkdf2PasswordHasher(),
            new FakeTokenIssuer(),
            TimeProvider.System);

        await service.CreateAdminAsync("first", "secret123", AdminRole.Admin);
        await service.CreateAdminAsync("second", "secret123", AdminRole.Manager);

        var admins = await service.ListAdminsAsync();

        Assert.Equal(2, admins.Count);
        Assert.Contains(admins, admin => admin.Role == AdminRole.Admin);
        Assert.Contains(admins, admin => admin.Role == AdminRole.Manager);
    }

    [Fact]
    public async Task AdminAuth_Bootstrap_CreatesMainAdminOnlyWhenEmpty()
    {
        var repository = new FakeAuthRepository();
        var service = new AdminAuthService(
            repository,
            new Pbkdf2PasswordHasher(),
            new FakeTokenIssuer(),
            TimeProvider.System);

        var created = await service.EnsureMainAdminAsync(" Root ", "secret123");

        Assert.NotNull(created);
        Assert.Equal("root", created!.Login);
        Assert.Equal(AdminRole.Admin, created.Role);

        var skipped = await service.EnsureMainAdminAsync("other", "secret123");
        Assert.Null(skipped);
        Assert.Single(repository.Admins);
    }

    [Fact]
    public async Task UpdateEmail_NormalizesAndPersistsNewEmail()
    {
        var repository = new FakeAuthRepository();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Phone = "+79000000000",
            Email = "old@example.com",
            LastName = "Иванов",
            FirstName = "Пётр",
            BirthDate = new DateOnly(1990, 5, 12),
            Status = UserStatus.Active
        };
        repository.Users.Add(user);
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);

        var saved = await service.UpdateEmailAsync(
            user.Id,
            "  New.Address@Example.COM ");

        Assert.Equal("new.address@example.com", saved);
        Assert.Equal("new.address@example.com", user.Email);
        Assert.NotEqual(default, user.UpdatedAt);
    }

    [Fact]
    public async Task UpdateEmail_RejectsInvalidEmailAndAllowsSharedEmail()
    {
        var repository = new FakeAuthRepository();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Phone = "+79000000000",
            Email = "old@example.com",
            LastName = "Иванов",
            FirstName = "Пётр",
            BirthDate = new DateOnly(1990, 5, 12),
            Status = UserStatus.Active
        };
        var other = new User
        {
            Id = Guid.NewGuid(),
            Phone = "+79001111111",
            Email = "taken@example.com",
            LastName = "Петров",
            FirstName = "Иван",
            BirthDate = new DateOnly(1985, 1, 1),
            Status = UserStatus.Active
        };
        repository.Users.Add(user);
        repository.Users.Add(other);
        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            new FakeCallVerifier(),
            new PhoneAuthOptions(),
            TimeProvider.System);

        var invalid = await Assert.ThrowsAsync<AuthException>(() =>
            service.UpdateEmailAsync(user.Id, "not-an-email"));
        Assert.Equal("invalid_email", invalid.Code);
        Assert.Equal("old@example.com", user.Email);

        var saved = await service.UpdateEmailAsync(user.Id, "TAKEN@example.com");
        Assert.Equal("taken@example.com", saved);
        Assert.Equal("taken@example.com", user.Email);
        Assert.Equal("taken@example.com", other.Email);
    }

    private sealed class FakeCallVerifier : IPhoneCallVerifier
    {
        public string? LastPhone { get; private set; }
        public string? LastIpAddress { get; private set; }
        public PhoneCallState State { get; set; } = PhoneCallState.Pending;

        public Task<PhoneCallChallenge> StartAsync(
            string phone,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            LastPhone = phone;
            LastIpAddress = ipAddress;
            return Task.FromResult(new PhoneCallChallenge(
                "check-1",
                phone,
                phone,
                null,
                null));
        }

        public Task<PhoneCallState> GetStateAsync(
            string providerCheckId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(State);
    }

    private sealed class FakeTokenIssuer : IAuthTokenIssuer
    {
        public AuthSession IssueCustomerToken(User user)
            => new(
                "customer-token",
                DateTimeOffset.UtcNow.AddHours(1),
                "customer",
                $"{user.LastName} {user.FirstName}".Trim());

        public AuthSession IssueAdminToken(AdminAccount admin)
            => new(
                "admin-token",
                DateTimeOffset.UtcNow.AddHours(1),
                "admin",
                admin.Login,
                admin.Role == AdminRole.Admin ? "admin" : "manager");

        public string IssuePhoneRegistrationToken(string phone, DateTimeOffset now)
            => "reg:" + phone;

        public bool TryReadPhoneRegistrationToken(string token, out string phone)
        {
            if (token.StartsWith("reg:", StringComparison.Ordinal))
            {
                phone = token[4..];
                return true;
            }

            phone = string.Empty;
            return false;
        }
    }

    private sealed class FakeAuthRepository : IAuthRepository
    {
        public List<User> Users { get; } = [];
        public List<AdminAccount> Admins { get; } = [];
        public List<PhoneCallVerification> Calls { get; } = [];
        public List<LegalDocument> LegalDocuments { get; } = [];
        public List<UserAcceptance> Acceptances { get; } = [];

        public Task<User?> FindUserByPhoneAsync(
            string phone,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(x => x.Phone == phone));

        public Task<User?> FindUserByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(x => x.Id == id));

        public Task<AdminAccount?> FindAdminByLoginAsync(
            string login,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Admins.FirstOrDefault(x => x.Login == login));

        public Task<IReadOnlyList<AdminAccount>> GetAdminsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AdminAccount>>(Admins);

        public Task<PhoneCallVerification?> GetPhoneCallVerificationAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Calls.FirstOrDefault(x => x.Id == id));

        public Task InvalidateActivePhoneCallVerificationsAsync(
            string phone,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
        {
            foreach (var call in Calls.Where(x => x.Phone == phone && x.ConsumedAt is null))
            {
                call.ConsumedAt = now;
            }

            return Task.CompletedTask;
        }

        public Task AddPhoneCallVerificationAsync(
            PhoneCallVerification verification,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(verification);
            return Task.CompletedTask;
        }

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task AddAdminAsync(AdminAccount admin, CancellationToken cancellationToken = default)
        {
            Admins.Add(admin);
            return Task.CompletedTask;
        }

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

        public Task AddAcceptanceAsync(
            UserAcceptance acceptance,
            CancellationToken cancellationToken = default)
        {
            Acceptances.Add(acceptance);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
