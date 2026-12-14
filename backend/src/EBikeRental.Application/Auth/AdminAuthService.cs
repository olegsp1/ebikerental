using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Auth;

public sealed class AdminAuthService(
    IAuthRepository repository,
    IPasswordHasher passwordHasher,
    IAuthTokenIssuer tokenIssuer,
    TimeProvider timeProvider)
{
    public async Task<AdminAccount> CreateAdminAsync(
        string? login,
        string? password,
        AdminRole role,
        CancellationToken cancellationToken = default)
    {
        var normalizedLogin = NormalizeLogin(login);
        ValidatePassword(password);

        if (await repository.FindAdminByLoginAsync(normalizedLogin, cancellationToken) is not null)
        {
            throw new AuthException("login_taken", "Этот логин уже занят.", 409);
        }

        var now = timeProvider.GetUtcNow();
        var admin = new AdminAccount
        {
            Id = Guid.NewGuid(),
            Login = normalizedLogin,
            PasswordHash = passwordHasher.Hash(password!),
            Role = role,
            Status = AdminStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repository.AddAdminAsync(admin, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return admin;
    }

    public async Task<AdminAccount?> EnsureMainAdminAsync(
        string? login,
        string? password,
        CancellationToken cancellationToken = default)
    {
        // Bootstrap is opt-in and never overwrites existing administrators.
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        if ((await repository.GetAdminsAsync(cancellationToken)).Count > 0)
        {
            return null;
        }

        return await CreateAdminAsync(login, password, AdminRole.Admin, cancellationToken);
    }

    public async Task<IReadOnlyList<AdminAccount>> ListAdminsAsync(
        CancellationToken cancellationToken = default)
        => await repository.GetAdminsAsync(cancellationToken);

    public async Task<AuthSession> LoginAsync(
        string? login,
        string? password,
        CancellationToken cancellationToken = default)
    {
        var normalizedLogin = NormalizeLogin(login);
        if (string.IsNullOrWhiteSpace(password))
        {
            throw InvalidCredentials();
        }

        var admin = await repository.FindAdminByLoginAsync(normalizedLogin, cancellationToken);
        if (admin is null
            || admin.Status != AdminStatus.Active
            || !passwordHasher.Verify(password, admin.PasswordHash))
        {
            throw InvalidCredentials();
        }

        var now = timeProvider.GetUtcNow();
        admin.LastLoginAt = now;
        admin.UpdatedAt = now;
        await repository.SaveChangesAsync(cancellationToken);

        return tokenIssuer.IssueAdminToken(admin);
    }

    private static string NormalizeLogin(string? login)
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            throw new AuthException("invalid_login", "Укажите логин.");
        }

        var normalized = login.Trim().ToLowerInvariant();
        if (normalized.Length is < 3 or > 64
            || !normalized.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-'))
        {
            throw new AuthException(
                "invalid_login",
                "Логин: 3–64 символа, латиница, цифры, точка, дефис или подчёркивание.");
        }

        return normalized;
    }

    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password)
            || password.Length < 8
            || password.Length > 128
            || !password.Any(char.IsLetter)
            || !password.Any(char.IsDigit))
        {
            throw new AuthException(
                "weak_password",
                "Пароль: 8–128 символов, минимум одна буква и одна цифра.");
        }
    }

    private static AuthException InvalidCredentials()
        => new("invalid_credentials", "Неверный логин или пароль.", 401);
}
