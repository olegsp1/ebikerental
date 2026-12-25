using EBikeRental.Application.Rentals;

namespace EBikeRental.Api.BackgroundServices;

public sealed class RentalPaymentPollingService(
    IServiceScopeFactory scopeFactory,
    RentalsOptions options,
    ILogger<RentalPaymentPollingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(
            Math.Max(10, options.PollingIntervalSeconds));

        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Rental payment polling iteration failed.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IRentalDealService>();
        var result = await service.RefreshPendingAsync(cancellationToken);

        if (result.Checked > 0)
        {
            logger.LogInformation(
                "Checked {Checked} pending rental deals: {Succeeded} paid, {Failed} errors.",
                result.Checked,
                result.Succeeded,
                result.Failed);
        }

        var renewals = await service.ProcessDueRenewalsAsync(cancellationToken);

        if (renewals.Checked > 0)
        {
            logger.LogInformation(
                "Processed {Checked} due rental renewals: {Succeeded} charged, {Failed} errors.",
                renewals.Checked,
                renewals.Succeeded,
                renewals.Failed);
        }
    }
}
