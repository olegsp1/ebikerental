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
    public int CodeTtlMinutes { get; set; } = 5;
    public int MaxCodeAttempts { get; set; } = 5;
    public string TestCode { get; set; } = string.Empty;
    public bool ExposeTestCode { get; set; }
}
