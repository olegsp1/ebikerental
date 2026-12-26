using System.Globalization;
using EBikeRental.Api.Contracts;
using EBikeRental.Application.Passports;

namespace EBikeRental.Api.Endpoints;

public static class PassportEndpoints
{
    public static IEndpointRouteBuilder MapPassportEndpoints(this IEndpointRouteBuilder app)
    {
        var adminGroup = app.MapGroup("/api/admin")
            .RequireAuthorization("admin")
            .WithTags("Admin: passport data");

        adminGroup.MapGet("/users/{userId:guid}/passport", async (
            Guid userId,
            IPassportDataService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            httpContext.Response.Headers.CacheControl = "no-store";

            var profile = await service.GetAsync(userId, cancellationToken);
            return profile is null
                ? Results.NotFound()
                : Results.Ok(UserPassportResponse.FromModel(profile));
        })
        .WithName("GetUserPassport")
        .Produces<UserPassportResponse>()
        .Produces(StatusCodes.Status404NotFound);

        adminGroup.MapPut("/users/{userId:guid}/passport", async (
            Guid userId,
            SavePassportDataRequest request,
            IPassportDataService service,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            httpContext.Response.Headers.CacheControl = "no-store";

            if (!TryParseDate(request.IssueDate, out var issueDate))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["issueDate"] = ["Укажите дату выдачи паспорта в формате ГГГГ-ММ-ДД."]
                });
            }

            if (!TryParseDate(request.BirthDate, out var birthDate))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["birthDate"] = ["Укажите дату рождения в формате ГГГГ-ММ-ДД."]
                });
            }

            try
            {
                var profile = await service.SaveAsync(
                    userId,
                    new PassportDataInput(
                        request.Series,
                        request.Number,
                        request.IssuedBy,
                        issueDate,
                        request.DepartmentCode,
                        birthDate,
                        request.RegistrationAddress,
                        request.ActualAddress),
                    cancellationToken);

                return profile is null
                    ? Results.NotFound()
                    : Results.Ok(UserPassportResponse.FromModel(profile));
            }
            catch (PassportDataException exception)
            {
                if (exception.StatusCode == StatusCodes.Status400BadRequest
                    && exception.Field is not null)
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        [exception.Field] = [exception.Message]
                    });
                }

                return Results.Problem(
                    exception.Message,
                    statusCode: exception.StatusCode,
                    title: exception.Code);
            }
        })
        .WithName("SaveUserPassport")
        .Produces<UserPassportResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }

    private static bool TryParseDate(string? value, out DateOnly date)
    {
        date = default;
        return !string.IsNullOrWhiteSpace(value)
            && DateOnly.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date);
    }
}
