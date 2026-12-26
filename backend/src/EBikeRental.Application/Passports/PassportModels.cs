namespace EBikeRental.Application.Passports;

public sealed record PassportData(
    string Series,
    string Number,
    string IssuedBy,
    DateOnly IssueDate,
    string DepartmentCode,
    string? RegistrationAddress = null,
    string? ActualAddress = null);

public sealed record PassportDataInput(
    string? Series,
    string? Number,
    string? IssuedBy,
    DateOnly? IssueDate,
    string? DepartmentCode,
    DateOnly? BirthDate,
    string? RegistrationAddress = null,
    string? ActualAddress = null);

public sealed record PassportProfile(
    Guid UserId,
    string Phone,
    string FullName,
    DateOnly? BirthDate,
    string? Email,
    PassportData? Passport);

public sealed class PassportDataException(
    string code,
    string message,
    string? field = null,
    int statusCode = 400) : Exception(message)
{
    public string Code { get; } = code;
    public string? Field { get; } = field;
    public int StatusCode { get; } = statusCode;
}
