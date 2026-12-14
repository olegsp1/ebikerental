using System.Globalization;
using EBikeRental.Application.Rentals;

namespace EBikeRental.Infrastructure.Documents;

internal static class ContractTokenValues
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    public static IReadOnlyDictionary<string, string> Build(ContractDocumentData data)
    {
        var total = FormatMoney(data.TotalKop);
        var deposit = FormatMoney(data.DepositKop);
        var requisites = data.Requisites;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["НОМЕР_ДОГОВОРА"] = data.ContractNumber,
            ["ДАТА_ДОГОВОРА"] = FormatDate(data.ContractDate),
            ["АРЕНДАТОР_ФИО"] = data.CustomerFullName,
            ["АРЕНДАТОР_ТЕЛЕФОН"] = data.CustomerPhone,
            ["АРЕНДАТОР_EMAIL"] = data.CustomerEmail ?? "—",
            ["ПАСПОРТ_СЕРИЯ"] = data.PassportSeries ?? "—",
            ["ПАСПОРТ_НОМЕР"] = data.PassportNumber ?? "не указан",
            ["ДАТА_НАЧАЛА"] = FormatDate(data.PeriodStart),
            ["ДАТА_ОКОНЧАНИЯ"] = FormatDate(data.PeriodEnd),
            ["КОЛ_ВО_СУТОК"] = data.Days.ToString(CultureInfo.InvariantCulture),

            ["ПОЗИЦИЯ_1_НАЗВАНИЕ"] = data.BikeName,
            ["ПОЗИЦИЯ_1_ИНВ"] = data.BikeInventoryNo,
            ["ПОЗИЦИЯ_1_СТАВКА"] = FormatMoney(data.WeeklyPriceKop / 7),
            ["ПОЗИЦИЯ_1_СУММА"] = total,
            ["ПОЗИЦИЯ_1_КОМПЛЕКТНОСТЬ"] = "Стандартная",
            ["ПОЗИЦИЯ_1_СОСТОЯНИЕ"] = "Исправен",
            ["ПОЗИЦИЯ_1_СТОИМОСТЬ"] = deposit,

            ["ПОЗИЦИЯ_2_НАЗВАНИЕ"] = "—",
            ["ПОЗИЦИЯ_2_ИНВ"] = "—",
            ["ПОЗИЦИЯ_2_СТАВКА"] = "—",
            ["ПОЗИЦИЯ_2_СУММА"] = "—",
            ["ПОЗИЦИЯ_2_КОМПЛЕКТНОСТЬ"] = "—",
            ["ПОЗИЦИЯ_2_СОСТОЯНИЕ"] = "—",
            ["ПОЗИЦИЯ_2_СТОИМОСТЬ"] = "—",

            ["ПОЗИЦИЯ_1_КОМПЛЕКТНОСТЬ_ВОЗВРАТ"] = "Стандартная",
            ["ПОЗИЦИЯ_1_СОСТОЯНИЕ_ВОЗВРАТ"] = "Исправен",
            ["ПОЗИЦИЯ_1_ПОВРЕЖДЕНИЯ"] = "Нет",
            ["ПОЗИЦИЯ_1_ВОЗМЕЩЕНИЕ"] = "0",
            ["ПОЗИЦИЯ_2_КОМПЛЕКТНОСТЬ_ВОЗВРАТ"] = "—",
            ["ПОЗИЦИЯ_2_СОСТОЯНИЕ_ВОЗВРАТ"] = "—",
            ["ПОЗИЦИЯ_2_ПОВРЕЖДЕНИЯ"] = "—",
            ["ПОЗИЦИЯ_2_ВОЗМЕЩЕНИЕ"] = "0",

            ["ИТОГО"] = total,
            ["СРОК_ВОЗВРАТА_ДЕНЕГ"] = requisites.RefundPeriod,
            ["АДРЕС_ВЫДАЧИ"] = requisites.PickupAddress,
            ["РЕЖИМ_РАБОТЫ"] = requisites.WorkingHours,
            ["ВИД_ПОДПИСИ_АРЕНДОДАТЕЛЯ"] = requisites.SignatureKind,
            ["САЙТ"] = requisites.Site,
            ["ССЫЛКА_НА_ПОЛИТИКУ"] = requisites.PrivacyPolicyUrl,

            ["АРЕНДОДАТЕЛЬ_НАИМЕНОВАНИЕ"] = requisites.LessorName,
            ["АРЕНДОДАТЕЛЬ_ИНН"] = requisites.LessorInn,
            ["АРЕНДОДАТЕЛЬ_ОГРН"] = string.IsNullOrWhiteSpace(requisites.LessorOgrn)
                ? "—"
                : requisites.LessorOgrn,
            ["АРЕНДОДАТЕЛЬ_АДРЕС"] = requisites.LessorAddress,
            ["АРЕНДОДАТЕЛЬ_ТЕЛЕФОН"] = requisites.LessorPhone,
            ["АРЕНДОДАТЕЛЬ_EMAIL"] = requisites.LessorEmail,
            ["АРЕНДОДАТЕЛЬ_РЕКВИЗИТЫ"] = string.IsNullOrWhiteSpace(requisites.SettlementRequisites)
                ? "—"
                : requisites.SettlementRequisites,

            ["ПОДПИСЬ_АРЕНДОДАТЕЛЯ"] = "—",
            ["ДАТА_ВРЕМЯ_ВЫДАЧИ"] = "—",
            ["ДАТА_ВРЕМЯ_ВОЗВРАТА"] = "—",
            ["ЗАМЕЧАНИЯ_ПРИ_ВЫДАЧЕ"] = "—",
            ["ССЫЛКА_НА_ФОТО_ВЫДАЧИ"] = "—",
            ["ДАТА_ФАКТ_ВОЗВРАТА"] = "—",
            ["ФАКТ_СУТОК"] = "—",
            ["ПЛАТА_ЗА_ПРОСРОЧКУ"] = "0",
            ["ВОЗВРАТ_ПЛАТЫ"] = "0",
            ["ИТОГО_К_ДОПЛАТЕ"] = "0",
            ["ССЫЛКА_НА_ФОТО_ВОЗВРАТА"] = "—",
            ["ЗАМЕЧАНИЯ_ПРИ_ВОЗВРАТЕ"] = "—",
            ["ДАТА_РЕДАКЦИИ"] = FormatDate(data.ContractDate),
            ["СРОК_ХРАНЕНИЯ"] = requisites.StorageTerm
        };
    }

    public static string FormatDate(DateOnly date)
        => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public static string FormatMoney(int kopecks)
        => (kopecks / 100m).ToString("#,##0.00", RuCulture);
}
