namespace EBikeRental.Infrastructure.Payments;

public sealed class TBankOptions
{
    public const string SectionName = "TBank";

    public string BaseUrl { get; set; } = "https://securepay.tinkoff.ru/v2";
    public string TerminalKey { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? NotificationUrl { get; set; }
    public string? SuccessUrl { get; set; }
    public string? FailUrl { get; set; }
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Development-only emulator: issues a fake payment URL without calling T-Bank.
    /// Payments stay pending until an administrator confirms them manually.
    /// </summary>
    public bool SandboxEmulator { get; set; }
}
