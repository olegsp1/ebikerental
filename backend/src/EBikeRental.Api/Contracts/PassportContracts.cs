using EBikeRental.Application.Passports;

namespace EBikeRental.Api.Contracts;

public sealed record SavePassportDataRequest(
    string? Series,
    string? Number,
    string? IssuedBy,
    string? IssueDate,
    string? DepartmentCode,
    string? BirthDate,
    string? RegistrationAddress = null,
    string? ActualAddress = null);

public sealed record PassportDataResponse(
    string Series,
    string Number,
    string IssuedBy,
    DateOnly IssueDate,
    string DepartmentCode,
    string? RegistrationAddress,
    string? ActualAddress)
{
    public static PassportDataResponse FromModel(PassportData data)
        => new(
            data.Series,
            data.Number,
            data.IssuedBy,
            data.IssueDate,
            data.DepartmentCode,
            data.RegistrationAddress,
            data.ActualAddress);
}

public sealed record UserPassportResponse(
    Guid UserId,
    string Phone,
    string FullName,
    DateOnly? BirthDate,
    string? Email,
    bool HasPassportData,
    PassportDataResponse? Passport)
{
    public static UserPassportResponse FromModel(PassportProfile profile)
        => new(
            profile.UserId,
            profile.Phone,
            profile.FullName,
            profile.BirthDate,
            profile.Email,
            profile.Passport is not null,
            profile.Passport is null ? null : PassportDataResponse.FromModel(profile.Passport));
}
