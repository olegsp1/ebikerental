using EBikeRental.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => Results.Ok(new
        {
            status = "ok",
            service = "ebikerental-api",
            utc = DateTimeOffset.UtcNow
        }))
        .WithTags("Health");

        app.MapGet("/health/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            var canConnect = await db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? Results.Ok(new { status = "ready", database = "ok" })
                : Results.Json(
                    new { status = "not-ready", database = "unavailable" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
        })
        .WithTags("Health");

        return app;
    }
}
