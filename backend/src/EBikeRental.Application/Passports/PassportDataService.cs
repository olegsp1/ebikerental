using System.Text.RegularExpressions;
using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Passports;

public sealed partial class PassportDataService(
    IPassportRepository repository,
    IPassportDataProtector protector,
    TimeProvider clock) : IPassportDataService
{
    private const int RetentionYears = 3;
    private const int MaxIssuedByLength = 255;
    private const int MaxAddressLength = 255;

    public async Task<PassportProfile?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.GetUserAsync(userId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        var sensitive = await repository.GetSensitiveAsync(userId, cancellationToken);
        var passport = sensitive?.PassportEnc is { Length: > 0 } encrypted
            ? protector.Unprotect(userId, encrypted)
            : null;

        return ToProfile(user, passport);
    }

    public async Task<PassportProfile?> SaveAsync(
        Guid userId,
        PassportDataInput input,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.GetUserAsync(userId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (input.BirthDate is null
            || input.BirthDate < new DateOnly(1900, 1, 1)
            || input.BirthDate > today)
        {
            throw new PassportDataException(
                "invalid_birth_date",
                "Укажите корректную дату рождения.",
                "birthDate");
        }

        var passport = ValidateAndNormalize(input, today);
        var encrypted = protector.Protect(userId, passport);

        var sensitive = await repository.GetSensitiveAsync(userId, cancellationToken);
        var minimumRetention = today.AddYears(RetentionYears);

        if (sensitive is null)
        {
            sensitive = new UserSensitive
            {
                UserId = userId,
                PassportEnc = encrypted,
                RetentionUntil = minimumRetention
            };
            await repository.AddSensitiveAsync(sensitive, cancellationToken);
        }
        else
        {
            sensitive.PassportEnc = encrypted;
            if (sensitive.RetentionUntil < minimumRetention)
            {
                sensitive.RetentionUntil = minimumRetention;
            }
        }

        user.BirthDate = input.BirthDate;
        user.UpdatedAt = now;
        await repository.SaveChangesAsync(cancellationToken);

        return ToProfile(user, passport);
    }

    public async Task<PassportData?> GetPassportDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var sensitive = await repository.GetSensitiveAsync(userId, cancellationToken);
        return sensitive?.PassportEnc is { Length: > 0 } encrypted
            ? protector.Unprotect(userId, encrypted)
            : null;
    }

    private static PassportData ValidateAndNormalize(PassportDataInput input, DateOnly today)
    {
        var series = input.Series?.Trim() ?? string.Empty;
        if (!SeriesRegex().IsMatch(series))
        {
            throw new PassportDataException(
                "invalid_passport_series",
                "Серия паспорта должна состоять из 4 цифр.",
                "series");
        }

        var number = input.Number?.Trim() ?? string.Empty;
        if (!NumberRegex().IsMatch(number))
        {
            throw new PassportDataException(
                "invalid_passport_number",
                "Номер паспорта должен состоять из 6 цифр.",
                "number");
        }

        var issuedBy = input.IssuedBy?.Trim() ?? string.Empty;
        if (issuedBy.Length == 0)
        {
            throw new PassportDataException(
                "invalid_passport_issued_by",
                "Укажите, кем выдан паспорт.",
                "issuedBy");
        }

        if (issuedBy.Length > MaxIssuedByLength)
        {
            throw new PassportDataException(
                "invalid_passport_issued_by",
                $"Поле «Кем выдан» не должно превышать {MaxIssuedByLength} символов.",
                "issuedBy");
        }

        if (input.IssueDate is null
            || input.IssueDate < new DateOnly(1900, 1, 1)
            || input.IssueDate > today)
        {
            throw new PassportDataException(
                "invalid_passport_issue_date",
                "Дата выдачи паспорта указана неверно.",
                "issueDate");
        }

        var departmentCode = input.DepartmentCode?.Trim().Replace(" ", string.Empty) ?? string.Empty;
        if (!DepartmentCodeRegex().IsMatch(departmentCode))
        {
            throw new PassportDataException(
                "invalid_passport_department_code",
                "Код подразделения должен быть в формате 123-456.",
                "departmentCode");
        }

        if (!departmentCode.Contains('-'))
        {
            departmentCode = $"{departmentCode[..3]}-{departmentCode[3..]}";
        }

        var registrationAddress = NormalizeAddress(
            input.RegistrationAddress,
            "invalid_passport_registration_address",
            "Адрес регистрации",
            "registrationAddress");

        var actualAddress = NormalizeAddress(
            input.ActualAddress,
            "invalid_passport_actual_address",
            "Фактическое место проживания",
            "actualAddress");

        return new PassportData(
            series,
            number,
            issuedBy,
            input.IssueDate.Value,
            departmentCode,
            registrationAddress,
            actualAddress);
    }

    private static string? NormalizeAddress(
        string? value,
        string code,
        string fieldTitle,
        string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxAddressLength)
        {
            throw new PassportDataException(
                code,
                $"Поле «{fieldTitle}» не должно превышать {MaxAddressLength} символов.",
                field);
        }

        return trimmed;
    }

    private static PassportProfile ToProfile(User user, PassportData? passport)
        => new(
            user.Id,
            user.Phone,
            BuildFullName(user),
            user.BirthDate,
            user.Email,
            passport);

    private static string BuildFullName(User user)
        => string.Join(
            " ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

    [GeneratedRegex(@"^\d{4}$")]
    private static partial Regex SeriesRegex();

    [GeneratedRegex(@"^\d{6}$")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"^\d{3}-?\d{3}$")]
    private static partial Regex DepartmentCodeRegex();
}
