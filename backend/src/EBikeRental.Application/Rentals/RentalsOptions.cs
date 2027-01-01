namespace EBikeRental.Application.Rentals;

/// <summary>
/// Contract data that comes from the lessor configuration (env/appsettings).
/// </summary>
public sealed class RentalsOptions
{
    public const string SectionName = "Rentals";

    public string LessorName { get; set; } = "Лунгу Эрнест Аркадьевич";
    public string LessorInn { get; set; } = "211902935729";
    public string LessorOgrn { get; set; } = "326210000104258";
    public string LessorAddress { get; set; } = "г. Чебоксары, ул. Эльгера, д. 1";
    public string LessorPhone { get; set; } = "8 800 555-35-35";
    public string LessorEmail { get; set; } = "80050@mail.ru";

    /// <summary>
    /// Settlement account details of the T-Bank merchant account.
    /// </summary>
    public string SettlementRequisites { get; set; } = string.Empty;

    public string PickupAddress { get; set; } = "г. Чебоксары, ул. Эльгера, д. 1";
    public string WorkingHours { get; set; } = "ежедневно с 10:00 до 20:00";
    public string Site { get; set; } = "ebikerental.ru";
    public string PrivacyPolicyUrl { get; set; } = "ebikerental.ru/privacy";
    public string StorageTerm { get; set; } = "3 года";
    public string SignatureKind { get; set; } = "Простая электронная подпись";
    public string RefundPeriod { get; set; } = "10 (десяти) календарных";

    /// <summary>
    /// Annual material-liability amount printed in the subscription page of the
    /// act, in kopecks; rendered as whole rubles (zero renders as "—").
    /// Per-bike loss amounts are stored on the bike and battery records.
    /// </summary>
    public int MaterialLiabilityYearKop { get; set; }

    public bool PollingEnabled { get; set; } = true;
    public int PollingIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// How long a client has to sign the return act. An unsigned return act is
    /// expired and removed from the rental after this window, while the rental
    /// itself remains active.
    /// </summary>
    public int ReturnActSigningTimeoutMinutes { get; set; } = 60;

    /// <summary>
    /// Business timezone offset from UTC used for rental calendar dates
    /// (contract date, start date, renewals and return date checks).
    /// Defaults to Moscow time (UTC+3, Cheboksary).
    /// </summary>
    public int TimeZoneOffsetMinutes { get; set; } = 180;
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
    string RefundPeriod,
    int MaterialLiabilityYearKop);

public sealed record ContractBatteryData(
    string Brand,
    string Model,
    string CompatibleModels,
    int DailyPriceKop,
    int ValueKop,
    int LossPenaltyKop,
    string Number = "",
    string Type = "");


