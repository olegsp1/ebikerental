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
    public async Task PhoneAuth_RequestAndVerify_RequiresRegistrationForNewPhone()
    {
        var repository = new FakeAuthRepository();
        var tokens = new FakeTokenIssuer();
        var service = new PhoneAuthService(
            repository,
            tokens,
            new FixedCodeGenerator("1234"),
            new NoOpSmsSender(),
            new PhoneAuthOptions { TestCode = "1234", ExposeTestCode = true },
            TimeProvider.System);

        var requested = await service.RequestCodeAsync("8 900 000-00-00");

        Assert.Equal("1234", requested.TestCode);
        var storedCode = Assert.Single(repository.Codes);
        Assert.Equal("+79000000000", storedCode.Phone);
        Assert.NotEqual("1234", storedCode.CodeHash);

        await Assert.ThrowsAsync<AuthException>(
            () => service.VerifyCodeAsync("+7 900 000-00-00", "0000"));

        var verified = await service.VerifyCodeAsync("+7 900 000-00-00", "1234");

        Assert.Equal(PhoneVerificationStatus.RegistrationRequired, verified.Status);
        Assert.Null(verified.Session);
        Assert.Equal("reg:+79000000000", verified.RegistrationToken);

        var session = await service.RegisterAsync(
            verified.RegistrationToken,
            new CustomerProfile("  Иванов ", " Пётр ", null, new DateOnly(1990, 5, 12)));

        Assert.Equal("customer-token", session.AccessToken);
        Assert.Equal("customer", session.Role);
        var user = Assert.Single(repository.Users);
        Assert.Equal("+79000000000", user.Phone);
        Assert.Equal("Иванов", user.LastName);
        Assert.Equal("Пётр", user.FirstName);
        Assert.Equal(UserStatus.Active, user.Status);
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

        var service = new PhoneAuthService(
            repository,
            new FakeTokenIssuer(),
            new FixedCodeGenerator("1234"),
            new NoOpSmsSender(),
            new PhoneAuthOptions { TestCode = "1234", ExposeTestCode = true },
            TimeProvider.System);

        await service.RequestCodeAsync("+79000000000");
        var verified = await service.VerifyCodeAsync("+79000000000", "1234");

        Assert.Equal(PhoneVerificationStatus.Authenticated, verified.Status);
        Assert.NotNull(verified.Session);
        Assert.Equal("customer-token", verified.Session.AccessToken);
        Assert.Null(verified.RegistrationToken);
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

    private sealed class FixedCodeGenerator(string code) : ILoginCodeGenerator
    {
        public bool IsTestCode => true;
        public string Generate() => code;
    }

    private sealed class NoOpSmsSender : ISmsSender
    {
        public Task SendLoginCodeAsync(
            string phone,
            string code,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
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
        public List<PhoneLoginCode> Codes { get; } = [];

        public Task<User?> FindUserByPhoneAsync(
            string phone,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(x => x.Phone == phone));

        public Task<AdminAccount?> FindAdminByLoginAsync(
            string login,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Admins.FirstOrDefault(x => x.Login == login));

        public Task<IReadOnlyList<AdminAccount>> GetAdminsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AdminAccount>>(Admins);

        public Task<PhoneLoginCode?> GetActiveCodeAsync(
            string phone,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Codes
                .Where(x => x.Phone == phone && x.ConsumedAt is null && x.ExpiresAt > now)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefault());

        public Task InvalidateActiveCodesAsync(
            string phone,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
        {
            foreach (var code in Codes.Where(x => x.Phone == phone && x.ConsumedAt is null))
            {
                code.ConsumedAt = now;
            }

            return Task.CompletedTask;
        }

        public Task AddPhoneCodeAsync(
            PhoneLoginCode code,
            CancellationToken cancellationToken = default)
        {
            Codes.Add(code);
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

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
