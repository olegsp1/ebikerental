namespace EBikeRental.Application.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public JwtOptions Jwt { get; set; } = new();
    public PhoneAuthOptions Phone { get; set; } = new();
    public BootstrapAdminOptions BootstrapAdmin { get; set; } = new();
}

public sealed class BootstrapAdminOptions
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class JwtOptions
{
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "EBikeRental";
    public string Audience { get; set; } = "EBikeRental";
    public int AccessTokenMinutes { get; set; } = 720;
    public int RegistrationTokenMinutes { get; set; } = 15;
}

public sealed class PhoneAuthOptions
{
    /// <summary>
    /// How long a call-back verification stays valid. sms.ru gives the customer five
    /// minutes to call, so the local window matches the provider.
    /// </summary>
    public int CallTtlMinutes { get; set; } = 5;
}
