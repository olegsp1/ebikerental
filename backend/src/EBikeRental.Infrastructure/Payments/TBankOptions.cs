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
    /// Development-only emulator: issues a payment URL without calling T-Bank.
    /// Payments stay pending until the emulator page (or an administrator) confirms them.
    /// </summary>
    public bool SandboxEmulator { get; set; }

    /// <summary>
    /// Base URL of the development payment emulator page. The emulator appends the order
    /// id, e.g. <c>http://localhost:5080/api/dev/payments</c>. Empty falls back to a
    /// non-resolving <c>https://pay.tbank.local</c> address.
    /// </summary>
    public string? EmulatorPaymentUrlBase { get; set; }
}
