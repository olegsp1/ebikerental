using EBikeRental.Application.Shop;

namespace EBikeRental.Api.Contracts;

public sealed record ShopInfoResponse(
    string SellerName,
    string SellerFullName,
    string Inn,
    string? Ogrn,
    string Address,
    string ReturnAddress,
    string Phone,
    string Email,
    string Site,
    string PrivacyPolicyText,
    string PaymentTerms,
    string DeliveryTerms,
    string ReturnTerms)
{
    public static ShopInfoResponse FromOptions(ShopOptions options) => new(
        options.SellerName,
        options.SellerFullName,
        options.Inn,
        string.IsNullOrWhiteSpace(options.Ogrn) ? null : options.Ogrn,
        options.Address,
        string.IsNullOrWhiteSpace(options.ReturnAddress)
            ? options.Address
            : options.ReturnAddress,
        options.Phone,
        options.Email,
        options.Site,
        options.PrivacyPolicyText,
        options.PaymentTerms,
        options.DeliveryTerms,
        options.ReturnTerms);
}
