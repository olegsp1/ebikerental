namespace EBikeRental.Api.RateLimiting;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public RateLimitPolicyOptions AdminLogin { get; set; } = new()
    {
        PermitLimit = 5,
        WindowSeconds = 300
    };

    public RateLimitPolicyOptions PhoneCall { get; set; } = new()
    {
        PermitLimit = 5,
        WindowSeconds = 600
    };
}

public sealed class RateLimitPolicyOptions
{
    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }
}

public static class RateLimitPolicies
{
    public const string AdminLogin = "admin-login";
    public const string PhoneCall = "phone-call";
}
