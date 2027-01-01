using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Documents;

public sealed record CreateSignableDocumentCommand(
    Guid UserId,
    DocumentKind Kind,
    string FileName,
    string ContentType,
    Stream Content,
    string? IpAddress,
    string? UserAgent,
    string? SignerFullName = null,
    string? SignerPhone = null);

public sealed record CreateDraftSignableDocumentCommand(
    Guid UserId,
    DocumentKind Kind,
    string FileName,
    byte[] Content,
    string? SignerFullName = null,
    string? SignerPhone = null);

public sealed record SignableDocumentView(
    SignableDocument Document,
    User? User,
    bool HasSignature);

public sealed record UserOption(
    Guid Id,
    string Phone,
    string FullName,
    string? Email);

public sealed record DocumentFileContent(
    Stream Content,
    string ContentType,
    string FileName);

public static class DocumentKinds
{
    public static bool TryParse(string? value, out DocumentKind kind)
    {
        switch ((value ?? string.Empty).Trim().Replace("-", "_").ToLowerInvariant())
        {
            case "":
            case "rental_contract":
            case "rentalcontract":
                kind = DocumentKind.RentalContract;
                return true;
            case "handover_act":
            case "handoveract":
                kind = DocumentKind.HandoverAct;
                return true;
            case "return_act":
            case "returnact":
                kind = DocumentKind.ReturnAct;
                return true;
            case "additional_agreement":
            case "additionalagreement":
                kind = DocumentKind.AdditionalAgreement;
                return true;
            case "parental_consent":
            case "parentalconsent":
                kind = DocumentKind.ParentalConsent;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    public static string ToApiValue(DocumentKind kind) => kind switch
    {
        DocumentKind.RentalContract => "rental_contract",
        DocumentKind.HandoverAct => "handover_act",
        DocumentKind.ReturnAct => "return_act",
        DocumentKind.AdditionalAgreement => "additional_agreement",
        DocumentKind.ParentalConsent => "parental_consent",
        _ => "rental_contract"
    };

    public static string ToRussianLabel(DocumentKind kind) => kind switch
    {
        DocumentKind.RentalContract => "Договор аренды",
        DocumentKind.HandoverAct => "Акт передачи",
        DocumentKind.ReturnAct => "Акт возврата",
        DocumentKind.AdditionalAgreement => "Доп. соглашение",
        DocumentKind.ParentalConsent => "Согласие законного представителя",
        _ => kind.ToString()
    };
}
