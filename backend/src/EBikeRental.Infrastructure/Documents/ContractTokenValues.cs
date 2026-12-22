using System.Globalization;
using EBikeRental.Application.Rentals;

namespace EBikeRental.Infrastructure.Documents;

internal static class ContractTokenValues
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    public static IReadOnlyDictionary<string, string> Build(ContractDocumentData data)
    {
        var requisites = data.Requisites;
        var batteries = data.Batteries;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["НОМЕР_ДОГОВОРА"] = data.ContractNumber,
            ["НОМЕР_СДЕЛКИ"] = data.DealNumber,
            ["ДАТА_ДОГОВОРА"] = FormatDate(data.ContractDate),

            ["АРЕНДАТОР_ФИО"] = data.CustomerFullName,
            ["АРЕНДАТОР_ДАТА_РОЖДЕНИЯ"] = data.CustomerBirthDate is { } birthDate
                ? FormatDate(birthDate)
                : "—",
            ["АРЕНДАТОР_ТЕЛЕФОН"] = data.CustomerPhone,
            ["АРЕНДАТОР_EMAIL"] = data.CustomerEmail ?? "—",
            ["ПАСПОРТ_СЕРИЯ"] = data.PassportSeries ?? "—",
            ["ПАСПОРТ_НОМЕР"] = data.PassportNumber ?? "—",
            ["ПАСПОРТ_ВЫДАН_КЕМ"] = data.PassportIssuedBy ?? "—",
            ["ПАСПОРТ_ДАТА_ВЫДАЧИ"] = data.PassportIssueDate is { } issueDate
                ? FormatDate(issueDate)
                : "—",
            ["ПАСПОРТ_РЕГИСТРАЦИЯ"] = data.PassportRegistration ?? "—",
            ["АРЕНДАТОР_ФАКТИЧЕСКОЕ_МЕСТО_ПРОЖИВАНИЯ"] =
                data.CustomerActualAddress ?? data.PassportRegistration ?? "—",

            ["МАРКА"] = data.BikeBrand,
            ["МОДЕЛЬ"] = data.BikeInventoryNo,
            ["НОМЕР_РАМЫ"] = data.BikeSerialNo ?? "—",
            ["ВЕЛОСИПЕД_СТОИМОСТЬ"] = FormatMoneyOrDash(data.BikeValueKop),

            ["АКБ_МАРКА"] = JoinDistinct(batteries.Select(battery => battery.Brand)),
            ["АКБ_МОДЕЛИ"] = JoinDistinct(batteries.Select(battery => battery.Model)),
            ["КОЛИЧЕСТВО_АККУМУЛЯТОРОВ"] = batteries.Count > 0
                ? batteries.Count.ToString(CultureInfo.InvariantCulture)
                : "—",
            ["АККУМУЛЯТОРЫ_И_ИХ_СТОИМОСТЬ"] = batteries.Count > 0
                ? string.Join(
                    ", ",
                    batteries.Select(battery =>
                        $"{battery.CompatibleModels} – {FormatMoney(battery.ValueKop)}"))
                : "—",

            ["ЗАРЯДКА"] = string.IsNullOrWhiteSpace(data.Charger)
                ? "—"
                : data.Charger.Trim(),
            ["ЗАРЯДКА_СТОИМОСТЬ"] = FormatMoneyOrDash(data.ChargerValueKop),

            ["МАТ_ОТВЕТСТВЕННОСТЬ_ГОД"] = FormatWholeRublesOrDash(
                requisites.MaterialLiabilityYearKop),
            ["МАТ_ОТВЕТСТВЕННОСТЬ_ПОТЕРЯ_ВЕЛО"] = FormatWholeRublesOrDash(
                data.BikeLossPenaltyKop),
            ["МАТ_ОТВЕТСТВЕННОСТЬ_ПОТЕРЯ_АКБ"] = FormatWholeRublesOrDash(
                batteries.Sum(battery => battery.LossPenaltyKop)),

            ["АРЕНДОДАТЕЛЬ_ПРЕДСТАВИТЕЛЬ"] = requisites.LessorName
        };
    }

    public static string FormatDate(DateOnly date)
        => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public static string FormatMoney(int kopecks)
        => (kopecks / 100m).ToString("#,##0.00", RuCulture);

    private static string FormatMoneyOrDash(int kopecks)
        => kopecks > 0 ? FormatMoney(kopecks) : "—";

    private static string FormatWholeRublesOrDash(int kopecks)
        => kopecks > 0
            ? (kopecks / 100m).ToString("#,##0", RuCulture)
            : "—";

    private static string JoinDistinct(IEnumerable<string> values)
    {
        var distinct = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return distinct.Count > 0 ? string.Join(", ", distinct) : "—";
    }
}
