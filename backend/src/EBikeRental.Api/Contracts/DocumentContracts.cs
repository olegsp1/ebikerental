using EBikeRental.Application.Documents;

namespace EBikeRental.Api.Contracts;

public sealed record UserOptionResponse(
    Guid Id,
    string Phone,
    string FullName,
    string? Email)
{
    public static UserOptionResponse FromModel(UserOption option)
        => new(option.Id, option.Phone, option.FullName, option.Email);
}

public sealed record SignableDocumentResponse(
    Guid Id,
    Guid UserId,
    string UserFullName,
    string UserPhone,
    string Kind,
    string KindLabel,
    string Status,
    string Provider,
    string? ExternalDocId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SignedAt,
    bool HasSignature)
{
    public static SignableDocumentResponse FromView(SignableDocumentView view)
    {
        var document = view.Document;
        var user = view.User;

        var fullName = user is null
            ? string.Empty
            : string.Join(
                " ",
                new[] { user.LastName, user.FirstName, user.MiddleName }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));

        return new SignableDocumentResponse(
            document.Id,
            document.UserId,
            fullName,
            user?.Phone ?? string.Empty,
            DocumentKinds.ToApiValue(document.Kind),
            DocumentKinds.ToRussianLabel(document.Kind),
            document.Status.ToString().ToLowerInvariant(),
            document.Provider,
            document.ExternalDocId,
            document.CreatedAt,
            document.SignedAt,
            view.HasSignature);
    }
}
