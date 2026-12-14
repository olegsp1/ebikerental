using EBikeRental.Api.Contracts;
using EBikeRental.Application.Shop;

namespace EBikeRental.Api.Endpoints;

public static class ShopEndpoints
{
    public static IEndpointRouteBuilder MapShopEndpoints(this IEndpointRouteBuilder app)
    {
        // Public seller details and purchase terms shown on product cards. Banks ask for
        // them when a merchant applies for an acquiring terminal.
        app.MapGet("/api/shop", (ShopOptions options) =>
            Results.Ok(ShopInfoResponse.FromOptions(options)))
        .WithTags("Shop")
        .WithName("GetShopInfo")
        .Produces<ShopInfoResponse>();

        return app;
    }
}
