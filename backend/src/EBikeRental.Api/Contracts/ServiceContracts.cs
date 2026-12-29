namespace EBikeRental.Api.Contracts;

public sealed record PodpislonServiceResponse(
    string Status,
    string? Error,
    string? CompanyName,
    string? Inn,
    string? Kpp,
    string? SigningsBalance);

public sealed record SmsRuServiceResponse(
    string Status,
    string? Error,
    long? BalanceKop);

public sealed record ServicesOverviewResponse(
    PodpislonServiceResponse Podpislon,
    SmsRuServiceResponse SmsRu,
    DateTimeOffset CheckedAt);
