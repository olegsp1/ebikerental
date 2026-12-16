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
    string WorkingHours,
    string Site,
    string PrivacyPolicyText,
    string OfferText,
    string RentalRules,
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
        options.WorkingHours,
        options.Site,
        options.PrivacyPolicyText,
        options.OfferText,
        options.RentalRules,
        options.PaymentTerms,
        options.DeliveryTerms,
        options.ReturnTerms);
}
