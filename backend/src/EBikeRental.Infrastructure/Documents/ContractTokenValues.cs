using System.Globalization;
using EBikeRental.Application.Rentals;

namespace EBikeRental.Infrastructure.Documents;

internal static class ContractTokenValues
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    public static IReadOnlyDictionary<string, string> BuildFramework(RentalDocumentData data)
    {
        var requisites = data.Requisites;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["НОМЕР_ДОГОВОРА"] = data.ContractNumber,
            ["ДАТА_ДОГОВОРА"] = FormatDate(data.ContractDate),

            ["АРЕНДАТОР_ФИО"] = data.CustomerFullName,
            ["АРЕНДАТОР_ДАТА_РОЖДЕНИЯ"] = data.CustomerBirthDate is { } birthDate
                ? FormatDate(birthDate)
                : "—",
            ["АРЕНДАТОР_ВИД_ДОКУМЕНТА"] = "Паспорт гражданина Российской Федерации",
            ["ПАСПОРТ_СЕРИЯ"] = data.PassportSeries ?? "—",
            ["ПАСПОРТ_НОМЕР"] = data.PassportNumber ?? "—",
            ["ПАСПОРТ_ВЫДАН_КЕМ"] = data.PassportIssuedBy ?? "—",
            ["ПАСПОРТ_ДАТА_ВЫДАЧИ"] = data.PassportIssueDate is { } issueDate
                ? FormatDate(issueDate)
                : "—",
            ["ПАСПОРТ_РЕГИСТРАЦИЯ"] = data.PassportRegistration ?? "—",
            ["АРЕНДАТОР_ФАКТИЧЕСКОЕ_МЕСТО_ПРОЖИВАНИЯ"] =
                data.CustomerActualAddress ?? data.PassportRegistration ?? "—",
            ["АРЕНДАТОР_ТЕЛЕФОН"] = data.CustomerPhone,
            ["АРЕНДАТОР_EMAIL"] = data.CustomerEmail ?? "—",
            ["АРЕНДАТОР_ИНН"] = "—",
            ["АРЕНДАТОР_ОГРНИП"] = "—",
            ["АРЕНДАТОР_ПРЕДСТАВИТЕЛЬ_ФИО"] = "—",
            ["АРЕНДАТОР_ПРЕДСТАВИТЕЛЬ_ДОКУМЕНТ"] = "—",
            ["АРЕНДАТОР_ПРЕДСТАВИТЕЛЬ_НОМЕР_ДОКУМЕНТА"] = "—",
            ["АРЕНДАТОР_ПРЕДСТАВИТЕЛЬ_ДАТА_ДОКУМЕНТА"] = "—",
            ["АРЕНДОДАТЕЛЬ_ФИО"] = requisites.LessorName
        };
    }

    public static IReadOnlyDictionary<string, string> BuildHandover(RentalDocumentData data)
    {
        var batteries = data.Batteries;
        var propertyValueKop = data.BikeValueKop
            + data.ChargerValueKop
            + batteries.Sum(battery => battery.ValueKop);

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["НОМЕР_АКТА"] = data.HandoverActNumber,
            ["НОМЕР_РАМОЧНОГО_ДОГОВОРА"] = data.ContractNumber,
            ["ДАТА_РАМОЧНОГО_ДОГОВОРА"] = FormatDate(data.ContractDate),
            ["ДАТА_АКТА"] = FormatDate(data.PeriodStart),

            ["АРЕНДАТОР_ФИО"] = data.CustomerFullName,
            ["АРЕНДАТОР_ДАТА_РОЖДЕНИЯ"] = data.CustomerBirthDate is { } birthDate
                ? FormatDate(birthDate)
                : "—",
            ["ПАСПОРТ_СЕРИЯ"] = data.PassportSeries ?? "—",
            ["ПАСПОРТ_НОМЕР"] = data.PassportNumber ?? "—",
            ["АРЕНДАТОР_ТЕЛЕФОН"] = data.CustomerPhone,
            ["ИДЕНТИФИКАТОР_КЛИЕНТА"] = data.CustomerId.ToString("D"),
            ["НОМЕР_СДЕЛКИ"] = data.RentalId.ToString("D"),

            ["МОДЕЛЬ"] = data.BikeName,
            ["ИНВЕНТАРНЫЙ_НОМЕР"] = data.BikeInventoryNo,
            ["СЕРИЙНЫЙ_НОМЕР"] = data.BikeSerialNo ?? "—",
            ["СТОИМОСТЬ_ИМУЩЕСТВА"] = FormatMoneyOrDash(propertyValueKop),
            ["КОЛИЧЕСТВО_ВЕЛОСИПЕДОВ"] = "1",
            ["КОЛИЧЕСТВО_АККУМУЛЯТОРОВ"] = batteries.Count > 0
                ? batteries.Count.ToString(CultureInfo.InvariantCulture)
                : "—",
            ["КОЛИЧЕСТВО_ЗАРЯДНЫХ_УСТРОЙСТВ"] =
                string.IsNullOrWhiteSpace(data.Charger) ? "—" : "1",
            ["КОЛИЧЕСТВО_КЛЮЧЕЙ"] = "1",
            ["КОЛИЧЕСТВО_ПРОТИВОУГОННЫХ_УСТРОЙСТВ"] = "—",
            ["ДОПОЛНИТЕЛЬНОЕ_ОБОРУДОВАНИЕ_КОЛИЧЕСТВО"] = "—",
            ["ДОПОЛНИТЕЛЬНЫЕ_СВЕДЕНИЯ_О_КОМПЛЕКТАЦИИ"] = BuildEquipmentNotes(data),

            ["ПОДТВЕРЖДЕНИЕ_ИСПРАВНОСТИ"] = "✓",
            ["ПОДПИСЬ_ПОДТВЕРЖДЕНИЯ_ИСПРАВНОСТИ"] = "",
            ["ДАТА_НАЧАЛА_АРЕНДЫ"] = FormatDate(data.PeriodStart),
            ["СРОК_АРЕНДЫ"] = FormatDays(data.Days),
            ["СТОИМОСТЬ_ПЕРИОДА_АРЕНДЫ"] = FormatMoney(data.TotalKop),
            ["СОГЛАСИЕ_НА_ПРОЛОНГАЦИЮ"] = "✓",
            ["СОГЛАСИЕ_НА_РЕКУРРЕНТНЫЕ_ПЛАТЕЖИ"] = "✓",
            ["СОГЛАСИЕ_НА_НЕУСТОЙКУ"] = "✓",
            ["ДАТА_СОГЛАСИЯ"] = FormatDate(data.PeriodStart),
            ["ПОДПИСЬ_СОГЛАСИЯ"] = "",
            ["ПОДПИСЬ_АРЕНДОДАТЕЛЯ"] = "",
            ["ПОДПИСЬ_АРЕНДАТОРА"] = ""
        };
    }

    public static IReadOnlyDictionary<string, string> BuildReturn(RentalDocumentData data)
    {
        var batteries = data.Batteries;
        var returnAct = data.Return;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["НОМЕР_АКТА"] = data.ReturnActNumber,
            ["НОМЕР_РАМОЧНОГО_ДОГОВОРА"] = data.ContractNumber,
            ["ДАТА_РАМОЧНОГО_ДОГОВОРА"] = FormatDate(data.ContractDate),
            ["ДАТА_ДОГОВОРА"] = FormatDate(data.ContractDate),
            ["ГОРОД"] = "Чебоксары",
            ["ДАТА_АКТА"] = FormatDate(
                returnAct?.ActualReturnDate
                ?? DateOnly.FromDateTime(DateTime.UtcNow)),

            ["АРЕНДАТОР_ФИО"] = data.CustomerFullName,
            ["АРЕНДАТОР_АДРЕС_РЕГИСТРАЦИИ"] = data.PassportRegistration ?? "—",
            ["АРЕНДАТОР_ФАКТИЧЕСКОЕ_МЕСТО_ПРОЖИВАНИЯ"] =
                data.CustomerActualAddress ?? data.PassportRegistration ?? "—",
            ["АРЕНДАТОР_ТЕЛЕФОН"] = data.CustomerPhone,
            ["АРЕНДАТОР_ВИД_ДОКУМЕНТА"] = "Паспорт гражданина Российской Федерации",
            ["ПАСПОРТ_СЕРИЯ"] = data.PassportSeries ?? "—",
            ["ПАСПОРТ_НОМЕР"] = data.PassportNumber ?? "—",

            ["НОМЕР_АКТА_ВЫДАЧИ"] = data.HandoverActNumber,
            ["ДАТА_АКТА_ВЫДАЧИ"] = FormatDate(data.PeriodStart),
            ["МОДЕЛЬ"] = data.BikeName,
            ["АКБ_МАРКА"] = batteries.Count > 0
                ? string.Join(
                    ", ",
                    batteries
                        .Select(FormatBatteryLabel)
                        .Distinct(StringComparer.OrdinalIgnoreCase))
                : "—",
            ["ЗАРЯДКА"] = string.IsNullOrWhiteSpace(data.Charger)
                ? "—"
                : data.Charger.Trim(),
            ["СЕРИЙНЫЙ_НОМЕР"] = data.BikeSerialNo ?? "—",
            ["ДАТА_ФАКТИЧЕСКОГО_ВОЗВРАТА"] = returnAct is null
                ? "—"
                : FormatDate(returnAct.ActualReturnDate),
            ["ВРЕМЯ_ФАКТИЧЕСКОГО_ВОЗВРАТА"] = returnAct is null
                ? "—"
                : returnAct.ActualReturnTime.ToString("HH:mm", CultureInfo.InvariantCulture),
            ["ДОПОЛНИТЕЛЬНОЕ_ОБОРУДОВАНИЕ"] = "—",
            ["СОСТОЯНИЕ_ИМУЩЕСТВА_ПРИ_ВОЗВРАТЕ"] =
                string.IsNullOrWhiteSpace(returnAct?.ReturnCondition)
                    ? "—"
                    : returnAct.ReturnCondition.Trim(),
            ["ОПИСАНИЕ_ПОВРЕЖДЕНИЙ_НЕИСПРАВНОСТЕЙ_И_УТРАТ"] =
                string.IsNullOrWhiteSpace(returnAct?.DamageDescription)
                    ? "—"
                    : returnAct.DamageDescription.Trim()
        };
    }

    public static IReadOnlyDictionary<string, string> BuildParentalConsent(
        RentalDocumentData data)
    {
        var consent = data.ParentalConsent
            ?? throw new InvalidOperationException(
                "Parental consent data is required to render the consent document.");

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["НОМЕР_СОГЛАСИЯ"] = consent.Number,
            ["ДАТА_СОГЛАСИЯ"] = FormatDate(consent.Date),
            ["РОДИТЕЛЬ_ФИО"] = consent.ParentFullName,
            ["РОДИТЕЛЬ_ТЕЛЕФОН"] = consent.ParentPhone,
            ["АРЕНДАТОР_ФИО"] = data.CustomerFullName,
            ["АРЕНДАТОР_ДАТА_РОЖДЕНИЯ"] = data.CustomerBirthDate is { } birthDate
                ? FormatDate(birthDate)
                : "—",
            ["НОМЕР_ДОГОВОРА"] = data.ContractNumber,
            ["ДАТА_ДОГОВОРА"] = FormatDate(data.ContractDate),
            ["СОГЛАСИЕ_ДЕЙСТВУЕТ_ДО"] = FormatDate(consent.ValidUntil)
        };
    }

    public static string FormatDate(DateOnly date)
        => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public static string FormatMoney(int kopecks)
        => (kopecks / 100m).ToString("#,##0.00", RuCulture);

    private static string FormatMoneyOrDash(int kopecks)
        => kopecks > 0 ? FormatMoney(kopecks) : "—";

    private static string FormatDays(int days)
    {
        var mod100 = days % 100;
        var mod10 = days % 10;
        var noun = mod100 is >= 11 and <= 14
            ? "дней"
            : mod10 switch
            {
                1 => "день",
                2 or 3 or 4 => "дня",
                _ => "дней"
            };

        return $"{days.ToString(CultureInfo.InvariantCulture)} {noun}";
    }

    private static string BuildEquipmentNotes(RentalDocumentData data)
    {
        var parts = new List<string>();

        if (data.Batteries.Count > 0)
        {
            var batteryList = string.Join(
                ", ",
                data.Batteries.Select(battery =>
                    $"{FormatBatteryLabel(battery)} ({battery.CompatibleModels})"));
            parts.Add($"Аккумуляторные батареи: {batteryList}");
        }

        if (!string.IsNullOrWhiteSpace(data.Charger))
        {
            parts.Add($"Зарядное устройство: {data.Charger.Trim()}");
        }

        return parts.Count > 0 ? string.Join("; ", parts) : "—";
    }

    private static string FormatBatteryLabel(ContractBatteryData battery)
    {
        var brandModel = string.Join(
            " ",
            new[] { battery.Brand, battery.Model }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part.Trim()));

        var details = new List<string>();
        if (!string.IsNullOrWhiteSpace(battery.Type))
        {
            details.Add($"тип: {battery.Type.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(battery.Number))
        {
            details.Add($"№ {battery.Number.Trim()}");
        }

        return details.Count == 0
            ? brandModel
            : $"{brandModel} ({string.Join(", ", details)})";
    }
}
