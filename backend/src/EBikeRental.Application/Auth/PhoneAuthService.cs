using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Auth;

public sealed class PhoneAuthService(
    IAuthRepository repository,
    IAuthTokenIssuer tokenIssuer,
    IPhoneCallVerifier callVerifier,
    PhoneAuthOptions options,
    TimeProvider timeProvider)
{
    /// <summary>
    /// Starts a call-back verification: the provider returns the numbers the customer
    /// has to call from their own phone. No SMS code is generated or stored.
    /// </summary>
    public async Task<PhoneCallStartResult> StartCallVerificationAsync(
        string? phone,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedPhone = PhoneNumber.Normalize(phone);
        var now = timeProvider.GetUtcNow();

        var challenge = await callVerifier.StartAsync(
            normalizedPhone,
            ipAddress,
            cancellationToken);

        var verification = new PhoneCallVerification
        {
            Id = Guid.NewGuid(),
            Phone = normalizedPhone,
            ProviderCheckId = challenge.CheckId,
            CallPhone = challenge.CallPhone,
            CallPhonePretty = challenge.CallPhonePretty,
            CallPhone2 = challenge.CallPhone2,
            CallPhone2Pretty = challenge.CallPhone2Pretty,
            ExpiresAt = now.AddMinutes(Math.Max(1, options.CallTtlMinutes)),
            CreatedAt = now
        };

        await repository.InvalidateActivePhoneCallVerificationsAsync(
            normalizedPhone,
            now,
            cancellationToken);
        await repository.AddPhoneCallVerificationAsync(verification, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new PhoneCallStartResult(
            verification.Id,
            verification.CallPhone,
            verification.CallPhonePretty,
            verification.CallPhone2,
            verification.CallPhone2Pretty,
            verification.ExpiresAt);
    }

    /// <summary>
    /// Polls the provider. Once the customer has called the number, the phone is
    /// confirmed and the result is either a session or a registration token.
    /// </summary>
    public async Task<PhoneVerificationResult> GetCallVerificationAsync(
        Guid verificationId,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var verification = await repository.GetPhoneCallVerificationAsync(
            verificationId,
            cancellationToken);

        if (verification is null || verification.ConsumedAt is not null)
        {
            throw new AuthException(
                "verification_not_found",
                "Проверка не найдена или уже завершена. Запросите новый номер.",
                404);
        }

        if (verification.ConfirmedAt is null)
        {
            var state = await callVerifier.GetStateAsync(
                verification.ProviderCheckId,
                cancellationToken);

            if (state == PhoneCallState.Confirmed)
            {
                verification.ConfirmedAt = now;
            }
            else if (state == PhoneCallState.Expired || now >= verification.ExpiresAt)
            {
                verification.ConsumedAt = now;
                await repository.SaveChangesAsync(cancellationToken);
                return new PhoneVerificationResult(PhoneVerificationStatus.Expired, null, null);
            }
            else
            {
                return new PhoneVerificationResult(PhoneVerificationStatus.Pending, null, null);
            }
        }

        // A call can arrive right before the local window closes, so confirmation is
        // checked before the expiry and consumed exactly once.
        verification.ConsumedAt = now;
        await repository.SaveChangesAsync(cancellationToken);

        var user = await repository.FindUserByPhoneAsync(verification.Phone, cancellationToken);
        if (user is null)
        {
            var registrationToken = tokenIssuer.IssuePhoneRegistrationToken(verification.Phone, now);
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
                "Подтверждение телефона истекло. Повторите вход.");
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
