using EBikeRental.Application.Rentals;
using EBikeRental.Infrastructure.Documents;
using PdfSharp.Pdf.IO;

namespace EBikeRental.UnitTests;

public sealed class ContractRenderSmoke
{
    [Fact]
    public async Task RenderAllRentalDocuments()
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

        var data = new RentalDocumentData(
            ContractNumber: "ДП-20261207-AB12CD34",
            HandoverActNumber: "ДП-20261207-AB12CD34/АП",
            ReturnActNumber: "ДП-20261207-AB12CD34/АС",
            ContractDate: new DateOnly(2026, 12, 7),
            RentalId: Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            CustomerId: Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            CustomerFullName: "Пелеев Артём Владимирович",
            CustomerPhone: "+7 999 123-45-67",
            CustomerEmail: "artem@example.com",
            CustomerBirthDate: new DateOnly(1990, 5, 12),
            PassportSeries: "1234",
            PassportNumber: "567890",
            PassportIssuedBy: "ОВД района Тверское г. Москвы",
            PassportIssueDate: new DateOnly(2014, 6, 20),
            PassportRegistration: "г. Чебоксары, ул. Ленина, д. 1, кв. 2",
            CustomerActualAddress: "г. Чебоксары, ул. Ленина, д. 1, кв. 2",
            PeriodStart: new DateOnly(2026, 12, 7),
            PeriodEnd: new DateOnly(2026, 12, 13),
            Days: 7,
            BikeName: "Elberg A-900",
            BikeInventoryNo: "INV-001",
            BikeSerialNo: "SN-001",
            DailyPriceKop: 50000,
            TotalKop: 350000,
            DepositKop: 500000,
            BikeValueKop: 2_000_000,
            BikeLossPenaltyKop: 1_500_000,
            Charger: "Elvira 54.6V 2A",
            ChargerValueKop: 150_000,
            Batteries:
            [
                new ContractBatteryData(
                    "Elvira",
                    "48V 12Ah",
                    "Elvira City 26",
                    5000,
                    1500000,
                    2_000_000,
                    "AB-001",
                    "Li-ion"),
                new ContractBatteryData(
                    "Elvira",
                    "48V 16Ah",
                    "Elvira Cargo",
                    5000,
                    2000000,
                    2_500_000,
                    "AB-002",
                    "Li-ion")
            ],
            Requisites: requisites,
            Return: new ReturnActData(
                new DateOnly(2026, 12, 12),
                new TimeOnly(14, 30),
                "Без видимых повреждений, комплектация полная",
                "Нет"),
            ParentalConsent: new ParentalConsentData(
                "СОГ-20261207-AB12CD34",
                new DateOnly(2026, 12, 7),
                "Петров Пётр Петрович",
                "+7 999 111-22-33",
                new DateOnly(2028, 6, 1)));

        var tempDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Temp",
            "opencode");
        Directory.CreateDirectory(tempDir);

        var framework = await generator.RenderFrameworkContractAsync(data);
        Assert.True(framework.Length > 100_000);
        AssertPages(framework, expectedPages: 6);
        File.WriteAllBytes(Path.Combine(tempDir, "framework-contract-sample.pdf"), framework);

        var handover = await generator.RenderHandoverActAsync(data);
        Assert.True(handover.Length > 100_000);
        Assert.True(CountPages(handover) >= 1);
        File.WriteAllBytes(Path.Combine(tempDir, "handover-act-sample.pdf"), handover);

        var returnAct = await generator.RenderReturnActAsync(data);
        Assert.True(returnAct.Length > 50_000);
        Assert.True(CountPages(returnAct) >= 1);
        File.WriteAllBytes(Path.Combine(tempDir, "return-act-sample.pdf"), returnAct);

        var parentalConsent = await generator.RenderParentalConsentAsync(data);
        Assert.True(parentalConsent.Length > 50_000);
        Assert.True(CountPages(parentalConsent) >= 1);
        File.WriteAllBytes(
            Path.Combine(tempDir, "parental-consent-sample.pdf"),
            parentalConsent);
    }

    private static void AssertPages(byte[] pdf, int expectedPages)
        => Assert.Equal(expectedPages, CountPages(pdf));

    private static int CountPages(byte[] pdf)
    {
        using var rendered = new MemoryStream(pdf, writable: false);
        using var document = PdfReader.Open(rendered, PdfDocumentOpenMode.Import);
        return document.PageCount;
    }
}
