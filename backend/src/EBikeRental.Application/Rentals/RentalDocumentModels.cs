namespace EBikeRental.Application.Rentals;

/// <summary>
/// All values needed to render the framework agreement, handover act and return act.
/// </summary>
public sealed record RentalDocumentData(
    string ContractNumber,
    string HandoverActNumber,
    string ReturnActNumber,
    DateOnly ContractDate,
    Guid RentalId,
    Guid CustomerId,
    string CustomerFullName,
    string CustomerPhone,
    string? CustomerEmail,
    DateOnly? CustomerBirthDate,
    string? PassportSeries,
    string? PassportNumber,
    string? PassportIssuedBy,
    DateOnly? PassportIssueDate,
    string? PassportRegistration,
    string? CustomerActualAddress,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int Days,
    string BikeName,
    string BikeInventoryNo,
    string? BikeSerialNo,
    int DailyPriceKop,
    int TotalKop,
    int DepositKop,
    int BikeValueKop,
    int BikeLossPenaltyKop,
    string? Charger,
    int ChargerValueKop,
    IReadOnlyList<ContractBatteryData> Batteries,
    ContractRequisites Requisites,
    ReturnActData? Return = null,
    ParentalConsentData? ParentalConsent = null);

public sealed record ReturnActData(
    DateOnly ActualReturnDate,
    TimeOnly ActualReturnTime,
    string ReturnCondition,
    string DamageDescription);

public sealed record ParentalConsentData(
    string Number,
    DateOnly Date,
    string ParentFullName,
    string ParentPhone,
    DateOnly ValidUntil);
