using EBikeRental.Api.Contracts;
using EBikeRental.Application.Abstractions;
using EBikeRental.Infrastructure.Podpislon;
using EBikeRental.Infrastructure.SmsRu;

namespace EBikeRental.Api.Endpoints;

public static class ServiceEndpoints
{
    public static IEndpointRouteBuilder MapServiceEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/services")
            .RequireAuthorization("admin")
            .WithTags("Admin: services");

        admin.MapGet("", async (
            IPodpislonClient podpislon,
            ISmsRuAccountClient smsRu,
            PodpislonOptions podpislonOptions,
            SmsRuOptions smsRuOptions,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("ServiceEndpoints");
            var podpislonTask = GetPodpislonAsync(
                podpislon,
                podpislonOptions,
                logger,
                cancellationToken);
            var smsRuTask = GetSmsRuAsync(
                smsRu,
                smsRuOptions,
                logger,
                cancellationToken);

            await Task.WhenAll(podpislonTask, smsRuTask);

            return Results.Ok(new ServicesOverviewResponse(
                await podpislonTask,
                await smsRuTask,
                DateTimeOffset.UtcNow));
        })
        .WithName("GetServicesOverview")
        .Produces<ServicesOverviewResponse>();

        return app;
    }

    private static async Task<PodpislonServiceResponse> GetPodpislonAsync(
        IPodpislonClient client,
        PodpislonOptions options,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return new PodpislonServiceResponse(
                "not_configured",
                "Ключ API Подпислона не настроен (Podpislon:ApiKey).",
                null,
                null,
                null,
                null);
        }

        try
        {
            var info = await client.GetAccountInfoAsync(cancellationToken);
            return new PodpislonServiceResponse(
                "ok",
                null,
                info.CompanyName,
                info.Inn,
                info.Kpp,
                info.SigningsBalance);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
                                          !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Failed to load Podpislon service info: {ExceptionType}",
                exception.GetType().Name);
            return new PodpislonServiceResponse(
                "error",
                "Не удалось получить данные из Подпислона.",
                null,
                null,
                null,
                null);
        }
    }

    private static async Task<SmsRuServiceResponse> GetSmsRuAsync(
        ISmsRuAccountClient client,
        SmsRuOptions options,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (options.Emulator)
        {
            return new SmsRuServiceResponse(
                "emulator",
                "Включён эмулятор sms.ru: реальный баланс не запрашивается.",
                null);
        }

        if (string.IsNullOrWhiteSpace(options.ApiId))
        {
            return new SmsRuServiceResponse(
                "not_configured",
                "Ключ API sms.ru не настроен (SmsRu:ApiId).",
                null);
        }

        try
        {
            var info = await client.GetAccountInfoAsync(cancellationToken);
            var balanceKop = (long)Math.Round(
                info.BalanceRubles * 100m,
                0,
                MidpointRounding.AwayFromZero);
            return new SmsRuServiceResponse("ok", null, balanceKop);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
                                          !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Failed to load sms.ru service info: {ExceptionType}",
                exception.GetType().Name);
            return new SmsRuServiceResponse(
                "error",
                "Не удалось получить баланс sms.ru.",
                null);
        }
    }
}
