using EBikeRental.Application.Passports;

namespace EBikeRental.Api.Contracts;

public sealed record SavePassportDataRequest(
    string? Series,
    string? Number,
    string? IssuedBy,
    string? IssueDate,
    string? DepartmentCode);

public sealed record PassportDataResponse(
    string Series,
    string Number,
    string IssuedBy,
    DateOnly IssueDate,
    string DepartmentCode)
{
    public static PassportDataResponse FromModel(PassportData data)
        => new(data.Series, data.Number, data.IssuedBy, data.IssueDate, data.DepartmentCode);
}

public sealed record UserPassportResponse(
    Guid UserId,
    string Phone,
    string FullName,
    string? Email,
    bool HasPassportData,
    PassportDataResponse? Passport)
{
    public static UserPassportResponse FromModel(PassportProfile profile)
        => new(
            profile.UserId,
            profile.Phone,
            profile.FullName,
            profile.Email,
            profile.Passport is not null,
            profile.Passport is null ? null : PassportDataResponse.FromModel(profile.Passport));
}
