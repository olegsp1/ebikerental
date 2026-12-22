using EBikeRental.Application.Rentals;
using EBikeRental.Infrastructure.Documents;
using PdfSharp.Pdf.IO;

namespace EBikeRental.UnitTests;

public sealed class ContractRenderSmoke
{
    [Fact]
    public async Task RenderSample()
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
            "10 (десяти) календарных дней",
            300_000_00);

        var data = new ContractDocumentData(
            "ДП-20261207-AB12CD34",
            "ДП-20261207-AB12CD34",
            new DateOnly(2026, 12, 7),
            "Пелеев Артём Владимирович",
            "+7 999 123-45-67",
            "artem@example.com",
            new DateOnly(1990, 5, 12),
            "1234",
            "567890",
            "ОВД района Тверское г. Москвы",
            new DateOnly(2014, 6, 20),
            "г. Чебоксары, ул. Ленина, д. 1, кв. 2",
            "г. Чебоксары, ул. Ленина, д. 1, кв. 2",
            new DateOnly(2026, 12, 7),
            new DateOnly(2026, 12, 13),
            7,
            "Elberg A-900",
            "INV-001",
            "SN-001",
            50000,
            350000,
            500000,
            2_000_000,
            1_500_000,
            "Elvira 54.6V 2A",
            150_000,
            [
                new ContractBatteryData(
                    "Elvira",
                    "48V 12Ah",
                    "Elvira City 26",
                    5000,
                    1500000,
                    2_000_000),
                new ContractBatteryData(
                    "Elvira",
                    "48V 12Ah",
                    "Elvira City 26",
                    5000,
                    1500000,
                    2_000_000)
            ],
            requisites);

        var pdf = await generator.RenderAsync(data);

        Assert.True(pdf.Length > 100_000);

        using var rendered = new MemoryStream(pdf, writable: false);
        using var document = PdfReader.Open(rendered, PdfDocumentOpenMode.Import);
        Assert.Equal(3, document.PageCount);

        File.WriteAllBytes(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Temp",
                "opencode",
                "contract-sample.pdf"),
            pdf);
    }
}
