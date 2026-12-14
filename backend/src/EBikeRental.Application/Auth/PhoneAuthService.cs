using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Auth;

public sealed class PhoneAuthService(
    IAuthRepository repository,
    IAuthTokenIssuer tokenIssuer,
    ILoginCodeGenerator codeGenerator,
    ISmsSender smsSender,
    PhoneAuthOptions options,
    TimeProvider timeProvider)
{
    public async Task<PhoneCodeRequestResult> RequestCodeAsync(
        string? phone,
        CancellationToken cancellationToken = default)
    {
        var normalizedPhone = PhoneNumber.Normalize(phone);
        var now = timeProvider.GetUtcNow();
        var code = codeGenerator.Generate();
        var expiresAt = now.AddMinutes(Math.Max(1, options.CodeTtlMinutes));

        await repository.InvalidateActiveCodesAsync(normalizedPhone, now, cancellationToken);
        await repository.AddPhoneCodeAsync(
            new PhoneLoginCode
            {
                Id = Guid.NewGuid(),
                Phone = normalizedPhone,
                CodeHash = LoginCodeHasher.Hash(normalizedPhone, code),
                Attempts = 0,
                ExpiresAt = expiresAt,
                CreatedAt = now
            },
            cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        await smsSender.SendLoginCodeAsync(normalizedPhone, code, cancellationToken);

        return new PhoneCodeRequestResult(
            expiresAt,
            codeGenerator.IsTestCode && options.ExposeTestCode ? code : null);
    }

    public async Task<PhoneVerificationResult> VerifyCodeAsync(
        string? phone,
        string? code,
        CancellationToken cancellationToken = default)
    {
        var normalizedPhone = PhoneNumber.Normalize(phone);
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new AuthException("invalid_code", "Введите код из SMS.");
        }

        var now = timeProvider.GetUtcNow();
        var loginCode = await repository.GetActiveCodeAsync(normalizedPhone, now, cancellationToken);
        if (loginCode is null)
        {
            throw new AuthException("invalid_code", "Код не найден или истёк. Запросите новый.");
        }

        var maxAttempts = Math.Max(1, options.MaxCodeAttempts);
        if (loginCode.Attempts >= maxAttempts)
        {
            loginCode.ConsumedAt = now;
            await repository.SaveChangesAsync(cancellationToken);
            throw new AuthException("invalid_code", "Превышено число попыток. Запросите новый код.");
        }

        loginCode.Attempts++;
        if (!LoginCodeHasher.Matches(normalizedPhone, code.Trim(), loginCode.CodeHash))
        {
            if (loginCode.Attempts >= maxAttempts)
            {
                loginCode.ConsumedAt = now;
            }

            await repository.SaveChangesAsync(cancellationToken);
            throw new AuthException("invalid_code", "Неверный код.");
        }

        loginCode.ConsumedAt = now;
        await repository.SaveChangesAsync(cancellationToken);

        var user = await repository.FindUserByPhoneAsync(normalizedPhone, cancellationToken);
        if (user is null)
        {
            var registrationToken = tokenIssuer.IssuePhoneRegistrationToken(normalizedPhone, now);
            return new PhoneVerificationResult(
                PhoneVerificationStatus.RegistrationRequired,
                null,
                registrationToken);
        }

        EnsureCustomerIsActive(user);

        return new PhoneVerificationResult(
            PhoneVerificationStatus.Authenticated,
            tokenIssuer.IssueCustomerToken(user),
            null);
    }

    public async Task<AuthSession> RegisterAsync(
        string? registrationToken,
        CustomerProfile? profile,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(registrationToken)
            || !tokenIssuer.TryReadPhoneRegistrationToken(registrationToken, out var phone))
        {
            throw new AuthException(
                "invalid_registration_token",
                "Подтверждение телефона истекло. Запросите новый код.");
        }

        if (profile is null)
        {
            throw new AuthException("invalid_profile", "Заполните данные профиля.");
        }

        var lastName = profile.LastName?.Trim() ?? string.Empty;
        var firstName = profile.FirstName?.Trim() ?? string.Empty;
        var middleName = string.IsNullOrWhiteSpace(profile.MiddleName)
            ? null
            : profile.MiddleName.Trim();

        if (lastName.Length == 0 || firstName.Length == 0)
        {
            throw new AuthException("invalid_profile", "Укажите фамилию и имя.");
        }

        if (lastName.Length > 100
            || firstName.Length > 100
            || middleName?.Length > 100)
        {
            throw new AuthException("invalid_profile", "Фамилия и имя не длиннее 100 символов.");
        }

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (profile.BirthDate < new DateOnly(1900, 1, 1) || profile.BirthDate > today)
        {
            throw new AuthException("invalid_birth_date", "Укажите корректную дату рождения.");
        }

        var existing = await repository.FindUserByPhoneAsync(phone, cancellationToken);
        if (existing is not null)
        {
            EnsureCustomerIsActive(existing);
            return tokenIssuer.IssueCustomerToken(existing);
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Phone = phone,
            LastName = lastName,
            FirstName = firstName,
            MiddleName = middleName,
            BirthDate = profile.BirthDate,
            Status = UserStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repository.AddUserAsync(user, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return tokenIssuer.IssueCustomerToken(user);
    }

    private static void EnsureCustomerIsActive(User user)
    {
        if (user.Status != UserStatus.Active)
        {
            throw new AuthException("account_blocked", "Аккаунт заблокирован.", 403);
        }
    }
}
