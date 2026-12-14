using EBikeRental.Application.Auth;
using Microsoft.Extensions.Logging;

namespace EBikeRental.Infrastructure.Auth;

/// <summary>
/// Temporary SMS boundary. A real provider client should replace this without
/// changing the application layer. The code and phone number are never logged.
/// </summary>
public sealed class LoggingSmsSender(ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public Task SendLoginCodeAsync(
        string phone,
        string code,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Login SMS code generated. Configure a real SMS provider to deliver it.");
        return Task.CompletedTask;
    }
}
