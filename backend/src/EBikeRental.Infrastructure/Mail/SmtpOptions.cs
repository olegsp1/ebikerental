namespace EBikeRental.Infrastructure.Mail;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "EBikeRental";
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Online CRL/OCSP checks often fail when the provider's revocation servers are
    /// unreachable (for example in Russia or inside a container), producing
    /// "RevocationStatusUnknown"/"OfflineRevocation". The certificate chain and
    /// hostname are still validated when this is false.
    /// </summary>
    public bool CheckCertificateRevocation { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) &&
        !string.IsNullOrWhiteSpace(FromEmail);
}
