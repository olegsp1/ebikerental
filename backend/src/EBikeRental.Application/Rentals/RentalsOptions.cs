namespace EBikeRental.Application.Rentals;

/// <summary>
/// Contract data that comes from the lessor configuration (env/appsettings).
/// </summary>
public sealed class RentalsOptions
{
    public const string SectionName = "Rentals";

    public string LessorName { get; set; } = "ИП Пелеев Артём";
    public string LessorInn { get; set; } = "12378562138";
    public string LessorOgrn { get; set; } = string.Empty;
    public string LessorAddress { get; set; } = "г. Чебоксары, ул. Эльгера, д. 1";
    public string LessorPhone { get; set; } = "8 800 555-35-35";
    public string LessorEmail { get; set; } = "80050@mail.ru";

    /// <summary>
    /// Settlement account details of the T-Bank merchant account. Multi-line text
    /// is rendered into the contract requisites block.
    /// </summary>
    public string SettlementRequisites { get; set; } = string.Empty;

    public string PickupAddress { get; set; } = "г. Чебоксары, ул. Эльгера, д. 1";
    public string WorkingHours { get; set; } = "ежедневно с 10:00 до 20:00";
    public string Site { get; set; } = "ebikerental.ru";
    public string PrivacyPolicyUrl { get; set; } = "ebikerental.ru/privacy";
    public string StorageTerm { get; set; } = "3 года";
    public string SignatureKind { get; set; } = "Простая электронная подпись";
    public string RefundPeriod { get; set; } = "10 (десяти) календарных";

    public bool PollingEnabled { get; set; } = true;
    public int PollingIntervalSeconds { get; set; } = 60;
}

public sealed record ContractRequisites(
    string LessorName,
    string LessorInn,
    string LessorOgrn,
    string LessorAddress,
    string LessorPhone,
    string LessorEmail,
    string SettlementRequisites,
    string PickupAddress,
    string WorkingHours,
    string Site,
    string PrivacyPolicyUrl,
    string StorageTerm,
    string SignatureKind,
    string RefundPeriod);

public sealed record ContractDocumentData(
    string ContractNumber,
    DateOnly ContractDate,
    string CustomerFullName,
    string CustomerPhone,
    string? CustomerEmail,
    string? PassportSeries,
    string? PassportNumber,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int Days,
    string BikeName,
    string BikeInventoryNo,
    string? BikeSerialNo,
    int WeeklyPriceKop,
    int TotalKop,
    int DepositKop,
    ContractRequisites Requisites);
