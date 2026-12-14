namespace EBikeRental.Infrastructure.Podpislon;

public sealed class PodpislonOptions
{
    public const string SectionName = "Podpislon";

    public string BaseUrl { get; set; } = "https://podpislon.ru/integration";
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;
}
