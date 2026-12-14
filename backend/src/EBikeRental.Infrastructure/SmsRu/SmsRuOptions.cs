namespace EBikeRental.Infrastructure.SmsRu;

public sealed class SmsRuOptions
{
    public const string SectionName = "SmsRu";

    public string BaseUrl { get; set; } = "https://sms.ru";
    public string ApiId { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Development-only stand-in: issues a placeholder number and confirms the check
    /// without calling sms.ru, so the login flow can be exercised without an API key.
    /// </summary>
    public bool Emulator { get; set; }
}
