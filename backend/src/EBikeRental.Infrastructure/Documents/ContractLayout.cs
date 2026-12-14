using System.Text.Json;

namespace EBikeRental.Infrastructure.Documents;

internal sealed class ContractLayout
{
    private static readonly Lazy<ContractLayout> Instance = new(Load);

    public List<ContractSlot> Slots { get; set; } = [];

    public List<ContractStrip> ClearStrips { get; set; } = [];

    public static ContractLayout Current => Instance.Value;

    private static ContractLayout Load()
    {
        var json = ContractDocumentGenerator.ReadResource(
            ContractDocumentGenerator.LayoutResource);

        var layout = JsonSerializer.Deserialize<ContractLayout>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        return layout ?? throw new InvalidOperationException(
            "Contract layout resource is empty.");
    }
}

internal sealed class ContractSlot
{
    public string Token { get; set; } = string.Empty;

    public int Page { get; set; }

    public double X { get; set; }

    public double Y { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }

    public double FontSize { get; set; }

    public List<ContractFragment> Fragments { get; set; } = [];
}

internal sealed class ContractFragment
{
    public double X0 { get; set; }

    public double Y0 { get; set; }

    public double X1 { get; set; }

    public double Y1 { get; set; }

    public double Width => X1 - X0;

    public double Height => Y1 - Y0;
}

internal sealed class ContractStrip
{
    public int Page { get; set; }

    public double X0 { get; set; }

    public double Y0 { get; set; }

    public double X1 { get; set; }

    public double Y1 { get; set; }

    public double Width => X1 - X0;

    public double Height => Y1 - Y0;
}
