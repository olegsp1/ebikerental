namespace EBikeRental.Application.Shop;

/// <summary>
/// Seller details and purchase terms published on the storefront. Acquiring banks check
/// this information in a terminal application, so it lives in configuration and can be
/// changed without touching the UI code.
/// </summary>
public sealed class ShopOptions
{
    public const string SectionName = "Shop";

    public string SellerName { get; set; } = "ИП Пелеев Артём";
    public string SellerFullName { get; set; } = "Индивидуальный предприниматель Пелеев Артём";
    public string Inn { get; set; } = "12378562138";
    public string Ogrn { get; set; } = string.Empty;

    public string Address { get; set; } = "г. Чебоксары, ул. Эльгера, д. 1";
    public string ReturnAddress { get; set; } = string.Empty;
    public string Phone { get; set; } = "8 800 555-35-35";
    public string Email { get; set; } = "80050@mail.ru";
    public string WorkingHours { get; set; } = "ежедневно с 10:00 до 20:00";

    public string Site { get; set; } = "ebikerental.ru";
    public string OfferUrl { get; set; } = "ebikerental.ru/offer";
    public string PrivacyPolicyUrl { get; set; } = "ebikerental.ru/privacy";

    public string PaymentTerms { get; set; } =
        "Оплата банковской картой онлайн через Т-Банк. Аренда оплачивается за каждую неделю вперёд.";

    public string DeliveryTerms { get; set; } =
        "Самовывоз по адресу пункта выдачи. Доставка согласуется с менеджером отдельно.";

    public string ReturnTerms { get; set; } =
        "Велосипед можно вернуть в пункт выдачи в любой момент аренды. " +
        "Неиспользованная часть оплаты за текущую неделю не возвращается. " +
        "Залог возвращается после проверки велосипеда.";
}
