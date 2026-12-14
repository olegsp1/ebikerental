using EBikeRental.Application.Rentals;
using EBikeRental.Infrastructure.Documents;

namespace EBikeRental.UnitTests;

public sealed class ContractRenderSmoke
{
    [Fact]
    public void RenderSample()
    {
        var generator = new ContractDocumentGenerator();
        var requisites = new ContractRequisites(
            "ИП Пелеев Артём",
            "12378562138",
            "321213000012345",
            "г. Чебоксары, ул. Эльгера, д. 1",
            "8 800 555-35-35",
            "80050@mail.ru",
            "Р/с 40817810000000000000, Т-Банк, БИК 044525974, к/с 30101810145250000974",
            "г. Чебоксары, ул. Эльгера, д. 1",
            "ежедневно с 10:00 до 20:00",
            "ebikerental.ru",
            "ebikerental.ru/privacy",
            "3 года",
            "Простая электронная подпись",
            "10 (десяти) календарных дней");

        var data = new ContractDocumentData(
            "ДП-20261207-AB12CD34",
            new DateOnly(2026, 12, 7),
            "Пелеев Артём Владимирович",
            "+7 999 123-45-67",
            "artem@example.com",
            null,
            null,
            new DateOnly(2026, 12, 7),
            new DateOnly(2026, 12, 13),
            7,
            "Elberg A-900",
            "INV-001",
            "SN-001",
            350000,
            350000,
            500000,
            requisites);

        var pdf = generator.Render(data);

        Assert.True(pdf.Length > 100_000);
        File.WriteAllBytes(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Temp",
                "opencode",
                "contract-sample.pdf"),
            pdf);
    }
}
