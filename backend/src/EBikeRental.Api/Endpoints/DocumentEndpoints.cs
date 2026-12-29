using System.Security.Claims;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Documents;

namespace EBikeRental.Api.Endpoints;

public static class DocumentEndpoints
{
    private const long MaxDocumentBytes = 20 * 1024 * 1024;

    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var adminGroup = app.MapGroup("/api/admin")
            .RequireAuthorization("admin")
            .WithTags("Admin: documents");

        adminGroup.MapGet("/users", async (
            string? search,
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            var users = await service.SearchUsersAsync(search, cancellationToken);
            return Results.Ok(users.Select(UserOptionResponse.FromModel));
        })
        .WithName("SearchUsers")
        .Produces<IEnumerable<UserOptionResponse>>();

        adminGroup.MapGet("/documents", async (
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            var documents = await service.GetVisibleAsync(cancellationToken);
            return Results.Ok(documents.Select(SignableDocumentResponse.FromView));
        })
        .WithName("GetDocuments")
        .Produces<IEnumerable<SignableDocumentResponse>>();

        adminGroup.MapGet("/documents/hidden", async (
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            var documents = await service.GetHiddenAsync(cancellationToken);
            return Results.Ok(documents.Select(SignableDocumentResponse.FromView));
        })
        .WithName("GetHiddenDocuments")
        .Produces<IEnumerable<SignableDocumentResponse>>();

        adminGroup.MapPost("/documents", async (
            HttpRequest request,
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            if (!request.HasFormContentType)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["A multipart/form-data request is required."]
                });
            }

            var form = await request.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("file");
            var errors = new Dictionary<string, string[]>();

            if (file is null || file.Length == 0)
            {
                errors["file"] = ["PDF file is required."];
            }
            else if (file.Length > MaxDocumentBytes)
            {
                errors["file"] = ["Document must be 20 MB or smaller."];
            }
            else if (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                errors["file"] = ["Only PDF documents are supported."];
            }

            if (!Guid.TryParse(form["userId"].ToString(), out var userId))
            {
                errors["userId"] = ["Select an existing user."];
            }

            if (!DocumentKinds.TryParse(form["kind"].ToString(), out var kind))
            {
                errors["kind"] = ["Unknown document kind."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            try
            {
                await using var stream = file!.OpenReadStream();
                var document = await service.CreateAsync(
                    new CreateSignableDocumentCommand(
                        userId,
                        kind,
                        file.FileName,
                        file.ContentType,
                        stream,
                        request.HttpContext.Connection.RemoteIpAddress?.ToString(),
                        request.Headers["User-Agent"].ToString()),
                    cancellationToken);

                return document is null
                    ? Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["userId"] = ["User not found."]
                    })
                    : Results.Created(
                        $"/api/admin/documents/{document.Document.Id}",
                        SignableDocumentResponse.FromView(document));
            }
            catch (PodpislonException exception)
            {
                return Results.Problem(
                    exception.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("CreateDocument")
        .DisableAntiforgery()
        .Accepts<IFormFile>("multipart/form-data")
        .Produces<SignableDocumentResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status502BadGateway);

        adminGroup.MapPost("/documents/{id:guid}/refresh", async (
            Guid id,
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var document = await service.RefreshAsync(id, cancellationToken);
                return document is null
                    ? Results.NotFound()
                    : Results.Ok(SignableDocumentResponse.FromView(document));
            }
            catch (PodpislonException exception)
            {
                return Results.Problem(
                    exception.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
        })
        .WithName("RefreshDocument")
        .Produces<SignableDocumentResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status502BadGateway);

        adminGroup.MapGet("/documents/{id:guid}/file", async (
            Guid id,
            bool? signed,
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            var content = await service.OpenFileAsync(id, signed ?? false, cancellationToken);
            return content is null
                ? Results.NotFound()
                : Results.File(content.Content, content.ContentType, content.FileName);
        })
        .WithName("GetDocumentFile")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        var customerGroup = app.MapGroup("/api/account/documents")
            .RequireAuthorization("customer")
            .WithTags("Account: documents");

        customerGroup.MapGet("", async (
            ClaimsPrincipal principal,
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            var documents = await service.GetForUserAsync(userId, cancellationToken);
            return Results.Ok(documents.Select(SignableDocumentResponse.FromView));
        })
        .WithName("GetMyDocuments")
        .Produces<IEnumerable<SignableDocumentResponse>>();

        customerGroup.MapGet("/{id:guid}/file", async (
            Guid id,
            ClaimsPrincipal principal,
            HttpContext httpContext,
            IDocumentSigningService service,
            CancellationToken cancellationToken) =>
        {
            httpContext.Response.Headers.CacheControl = "no-store";

            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Unauthorized();
            }

            var content = await service.OpenSignedFileForUserAsync(
                userId,
                id,
                cancellationToken);
            return content is null
                ? Results.NotFound()
                : Results.File(content.Content, content.ContentType, content.FileName);
        })
        .WithName("GetMyDocumentSignedFile")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
