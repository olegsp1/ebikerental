using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Auth;
using EBikeRental.Application.Rentals;
using EBikeRental.Infrastructure.Auth;
using EBikeRental.Infrastructure.Documents;
using EBikeRental.Infrastructure.Payments;
using EBikeRental.Infrastructure.Persistence;
using EBikeRental.Infrastructure.Persistence.Repositories;
using EBikeRental.Infrastructure.Podpislon;
using EBikeRental.Infrastructure.QrCodes;
using EBikeRental.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EBikeRental.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'Default' is not configured. " +
                "Set ConnectionStrings__Default or use appsettings.Development.json.");
        }

        var authOptions = configuration
            .GetSection(AuthOptions.SectionName)
            .Get<AuthOptions>() ?? new AuthOptions();

        ValidateAuthOptions(authOptions);

        var photoRoot = configuration["Storage:Photos:RootPath"];
        if (string.IsNullOrWhiteSpace(photoRoot))
        {
            photoRoot = Path.Combine(Directory.GetCurrentDirectory(), "uploads", "bikes");
        }

        var documentRoot = configuration["Storage:Documents:RootPath"];
        if (string.IsNullOrWhiteSpace(documentRoot))
        {
            documentRoot = Path.Combine(Directory.GetCurrentDirectory(), "uploads", "documents");
        }

        var podpislonOptions = configuration
            .GetSection(PodpislonOptions.SectionName)
            .Get<PodpislonOptions>() ?? new PodpislonOptions();

        var tbankOptions = configuration
            .GetSection(TBankOptions.SectionName)
            .Get<TBankOptions>() ?? new TBankOptions();

        var rentalsOptions = configuration
            .GetSection(RentalsOptions.SectionName)
            .Get<RentalsOptions>() ?? new RentalsOptions();

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IBikeRepository, BikeRepository>();
        services.AddScoped<IAuthRepository, AuthRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IRentalRepository, RentalRepository>();
        services.AddSingleton<IPhotoStorage>(new LocalPhotoStorage(photoRoot));
        services.AddSingleton<IDocumentStorage>(new LocalDocumentStorage(documentRoot));
        services.AddSingleton(podpislonOptions);
        services.AddHttpClient<IPodpislonClient, PodpislonClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(podpislonOptions.TimeoutSeconds);
        });

        services.AddSingleton(tbankOptions);
        services.AddSingleton(rentalsOptions);
        services.AddSingleton<IContractDocumentGenerator, ContractDocumentGenerator>();
        services.AddSingleton<IQrCodeGenerator, PngQrCodeGenerator>();
        services.AddHttpClient<ITBankClient, TBankClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(tbankOptions.TimeoutSeconds);
        });

        services.AddSingleton(authOptions);
        services.AddSingleton(authOptions.Phone);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IAuthTokenIssuer, JwtTokenIssuer>();
        services.AddSingleton<ILoginCodeGenerator, TestLoginCodeGenerator>();
        services.AddSingleton<ISmsSender, LoggingSmsSender>();

        return services;
    }

    private static void ValidateAuthOptions(AuthOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Jwt.SigningKey))
        {
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey is not configured. " +
                "Set Auth__Jwt__SigningKey or use appsettings.Development.json.");
        }

        if (System.Text.Encoding.UTF8.GetByteCount(options.Jwt.SigningKey) < 32)
        {
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey must be at least 32 bytes (256 bits).");
        }

        if (options.Phone.CodeTtlMinutes <= 0 || options.Phone.MaxCodeAttempts <= 0)
        {
            throw new InvalidOperationException(
                "Auth:Phone:CodeTtlMinutes and Auth:Phone:MaxCodeAttempts must be positive.");
        }

        if (string.IsNullOrWhiteSpace(options.Phone.TestCode))
        {
            throw new InvalidOperationException(
                "Auth:Phone:TestCode is not configured. The development SMS stub " +
                "must be replaced with a real provider before running without a test code.");
        }
    }
}
