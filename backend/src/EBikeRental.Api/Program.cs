using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using EBikeRental.Api.BackgroundServices;
using EBikeRental.Api.Contracts;
using EBikeRental.Api.Endpoints;
using EBikeRental.Api.RateLimiting;
using EBikeRental.Application.Auth;
using EBikeRental.Application.Batteries;
using EBikeRental.Application.Bikes;
using EBikeRental.Application.BikeRequests;
using EBikeRental.Application.Documents;
using EBikeRental.Application.Passports;
using EBikeRental.Application.Payments;
using EBikeRental.Application.Rentals;
using EBikeRental.Application.Shop;
using EBikeRental.Infrastructure;
using EBikeRental.Infrastructure.Configuration;
using EBikeRental.Infrastructure.Mail;
using EBikeRental.Infrastructure.Payments;
using EBikeRental.Infrastructure.SmsRu;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

// `dotnet run` uses appsettings*.json and real environment variables, but not a
// repo-level `.env` file. Load it in Development so local secrets such as
// `Podpislon__ApiKey` are picked up. Real environment variables still win.
if (string.Equals(
        Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
        "Development",
        StringComparison.OrdinalIgnoreCase))
{
    var dotEnvPath = DotEnv.FindFile(
        Directory.GetCurrentDirectory(),
        AppContext.BaseDirectory);

    if (dotEnvPath is not null)
    {
        DotEnv.LoadIntoEnvironment(dotEnvPath);
    }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IBikeCatalogService, BikeCatalogService>();
builder.Services.AddScoped<IBikeModelService, BikeModelService>();
builder.Services.AddScoped<IBatteryService, BatteryService>();
builder.Services.AddScoped<IBikeRequestService, BikeRequestService>();
builder.Services.AddScoped<PhoneAuthService>();
builder.Services.AddScoped<AdminAuthService>();
builder.Services.AddScoped<IDocumentSigningService, DocumentSigningService>();
builder.Services.AddScoped<IPassportDataService, PassportDataService>();
builder.Services.AddScoped<IRentalDealService, RentalDealService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();

var shopOptions = builder.Configuration
    .GetSection(ShopOptions.SectionName)
    .Get<ShopOptions>() ?? new ShopOptions();

builder.Services.AddSingleton(shopOptions);

var rentalsOptions = builder.Configuration
    .GetSection(RentalsOptions.SectionName)
    .Get<RentalsOptions>() ?? new RentalsOptions();

if (rentalsOptions.PollingEnabled)
{
    builder.Services.AddHostedService<RentalPaymentPollingService>();
}

var authOptions = builder.Configuration
    .GetSection(AuthOptions.SectionName)
    .Get<AuthOptions>() ?? new AuthOptions();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authOptions.Jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = authOptions.Jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(authOptions.Jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                if (!string.Equals(
                        context.Principal?.FindFirst("token_use")?.Value,
                        "access",
                        StringComparison.Ordinal))
                {
                    context.Fail("Only access tokens are accepted.");
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("admin", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole("admin"));
    options.AddPolicy("super_admin", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole("admin")
        .RequireClaim("admin_role", "admin"));
    options.AddPolicy("customer", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole("customer"));
});

var rateLimitingOptions = builder.Configuration
    .GetSection(RateLimitingOptions.SectionName)
    .Get<RateLimitingOptions>() ?? new RateLimitingOptions();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(
        RateLimitPolicies.AdminLogin,
        httpContext => RateLimitPartition.GetFixedWindowLimiter(
            GetClientRateLimitKey(httpContext),
            _ => CreateFixedWindowLimiter(rateLimitingOptions.AdminLogin)));
    options.AddPolicy(
        RateLimitPolicies.PhoneCall,
        httpContext => RateLimitPartition.GetFixedWindowLimiter(
            GetClientRateLimitKey(httpContext),
            _ => CreateFixedWindowLimiter(rateLimitingOptions.PhoneCall)));
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            context.HttpContext.Response.Headers.RetryAfter =
                seconds.ToString(CultureInfo.InvariantCulture);
        }

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new AuthErrorResponse(
                "rate_limited",
                "Слишком много запросов. Попробуйте повторить позже."),
            cancellationToken);
    };
});

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // Creates the main administrator only if no admins exist and credentials are
    // configured. Existing databases are never modified.
    var bootstrapOptions = scope.ServiceProvider
        .GetRequiredService<AuthOptions>()
        .BootstrapAdmin;
    var adminAuthService = scope.ServiceProvider.GetRequiredService<AdminAuthService>();
    await adminAuthService.EnsureMainAdminAsync(
        bootstrapOptions.Login,
        bootstrapOptions.Password);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    var podpislonKey = builder.Configuration["Podpislon:ApiKey"];
    app.Logger.LogInformation(
        "Podpislon signing is {Status}.",
        string.IsNullOrWhiteSpace(podpislonKey) ? "not configured" : "configured");

    var tbankOptions = builder.Configuration
        .GetSection(TBankOptions.SectionName)
        .Get<TBankOptions>() ?? new TBankOptions();

    app.Logger.LogInformation(
        "T-Bank acquiring is {Status}.",
        tbankOptions.SandboxEmulator
            ? "using the development emulator"
            : string.IsNullOrWhiteSpace(tbankOptions.TerminalKey)
                ? "not configured"
                : "configured");

    var smsRuOptions = builder.Configuration
        .GetSection(SmsRuOptions.SectionName)
        .Get<SmsRuOptions>() ?? new SmsRuOptions();

    app.Logger.LogInformation(
        "Phone call verification (sms.ru) is {Status}.",
        smsRuOptions.Emulator
            ? "using the development emulator"
            : string.IsNullOrWhiteSpace(smsRuOptions.ApiId)
                ? "not configured"
                : "configured");

    var smtpOptions = builder.Configuration
        .GetSection(SmtpOptions.SectionName)
        .Get<SmtpOptions>() ?? new SmtpOptions();

    app.Logger.LogInformation(
        "Receipt email delivery (SMTP) is {Status}.",
        smtpOptions.IsConfigured ? "configured" : "not configured");
}

app.UseExceptionHandler();
app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapBikeEndpoints();
app.MapBikeModelEndpoints();
app.MapBatteryEndpoints();
app.MapShopEndpoints();
app.MapAuthEndpoints();
app.MapAdminManagementEndpoints();
app.MapServiceEndpoints();
app.MapDocumentEndpoints();
app.MapPassportEndpoints();
app.MapRentalEndpoints(app.Environment.IsDevelopment());
app.MapPaymentEndpoints();
app.MapBikeRequestEndpoints();

if (app.Environment.IsDevelopment())
{
    // Emulated acquiring page for the payment links issued by the T-Bank emulator.
    app.MapDevelopmentPaymentEndpoints();
}

app.Run();

static FixedWindowRateLimiterOptions CreateFixedWindowLimiter(RateLimitPolicyOptions policy)
    => new()
    {
        PermitLimit = Math.Max(1, policy.PermitLimit),
        Window = TimeSpan.FromSeconds(Math.Max(1, policy.WindowSeconds)),
        QueueLimit = 0,
        AutoReplenishment = true
    };

static string GetClientRateLimitKey(HttpContext httpContext)
{
    var address = httpContext.Connection.RemoteIpAddress;
    if (address is null)
    {
        return "unknown";
    }

    if (address.IsIPv4MappedToIPv6)
    {
        address = address.MapToIPv4();
    }

    return address.ToString();
}

public partial class Program;
