using System.Net.Http.Json;
using System.Text.Json;
using EBikeRental.Application.Abstractions;

namespace EBikeRental.Infrastructure.Podpislon;

public sealed class PodpislonClient(HttpClient http, PodpislonOptions options) : IPodpislonClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PodpislonSigningRequestResult> RequestSigningAsync(
        PodpislonSigningRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        var payload = new Dictionary<string, object?>
        {
            ["name"] = request.FirstName,
            ["last_name"] = request.LastName,
            ["phone"] = request.PhoneNumber,
            ["agreement"] = "Y",
            ["file"] = new[] { Convert.ToBase64String(request.FileContent) },
            ["fileName"] = new[] { request.FileName }
        };

        if (!string.IsNullOrWhiteSpace(request.MiddleName))
        {
            payload["second_name"] = request.MiddleName;
        }

        using var response = await SendAsync(
            HttpMethod.Put,
            Url("add-document"),
            JsonContent.Create(payload, options: JsonOptions),
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new PodpislonException(
                $"Podpislon add-document failed with {(int)response.StatusCode}: {body}");
        }

        using var json = ParseJson(body);
        var root = json.RootElement;

        if (root.TryGetProperty("status", out var status) &&
            status.ValueKind == JsonValueKind.False)
        {
            throw new PodpislonException(ExtractError(root, body));
        }

        if (!root.TryGetProperty("result", out var result))
        {
            throw new PodpislonException($"Podpislon response has no result: {body}");
        }

        var externalDocumentId = ExtractDocumentId(result);
        var signingLink = ExtractSigningLink(result);

        if (string.IsNullOrWhiteSpace(externalDocumentId))
        {
            throw new PodpislonException($"Podpislon response has no document id: {body}");
        }

        return new PodpislonSigningRequestResult(externalDocumentId, "pending", signingLink);
    }

    public async Task<PodpislonDocumentState?> GetDocumentAsync(
        string externalDocumentId,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        var id = ParseExternalId(externalDocumentId);
        var payload = new { ids = new[] { id } };

        using var response = await SendAsync(
            HttpMethod.Post,
            Url(string.Empty),
            JsonContent.Create(payload, options: JsonOptions),
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new PodpislonException(
                $"Podpislon documents request failed with {(int)response.StatusCode}: {body}");
        }

        using var json = ParseJson(body);
        if (json.RootElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var item in json.RootElement.EnumerateArray())
        {
            if (!item.TryGetProperty("id", out var idProperty) ||
                !idProperty.TryGetInt64(out var itemId) ||
                itemId != id)
            {
                continue;
            }

            var status = item.TryGetProperty("status", out var statusProperty)
                ? statusProperty.GetString() ?? "10"
                : "10";

            return new PodpislonDocumentState(
                externalDocumentId,
                status,
                SignedAt: null,
                ProviderPayload: item.GetRawText());
        }

        return null;
    }

    public async Task<PodpislonSignedFile?> GetDocumentFileAsync(
        string externalDocumentId,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        var id = ParseExternalId(externalDocumentId);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = id.ToString()
        });

        using var response = await SendAsync(
            HttpMethod.Post,
            Url("get-file"),
            form,
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new PodpislonException(
                $"Podpislon get-file failed with {(int)response.StatusCode}: {body}");
        }

        using var json = ParseJson(body);
        var root = json.RootElement;

        if (root.TryGetProperty("status", out var status) &&
            status.ValueKind == JsonValueKind.False)
        {
            throw new PodpislonException(ExtractError(root, body));
        }

        if (!root.TryGetProperty("result", out var result) ||
            result.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var base64 = result.GetString();
        if (string.IsNullOrWhiteSpace(base64))
        {
            return null;
        }

        try
        {
            return new PodpislonSignedFile("application/pdf", Convert.FromBase64String(base64));
        }
        catch (FormatException exception)
        {
            throw new PodpislonException("Podpislon returned an invalid base64 file.", exception);
        }
    }

    public async Task<PodpislonAccountInfo> GetAccountInfoAsync(
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        using var response = await SendAsync(
            HttpMethod.Get,
            Url("get-info"),
            null,
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new PodpislonException(
                $"Podpislon get-info failed with {(int)response.StatusCode}: {body}");
        }

        using var json = ParseJson(body);
        var root = json.RootElement;

        if (root.TryGetProperty("status", out var status) &&
            status.ValueKind == JsonValueKind.False)
        {
            throw new PodpislonException(ExtractError(root, body));
        }

        string? companyName = null;
        string? inn = null;
        string? kpp = null;

        if (root.TryGetProperty("company", out var company) &&
            company.ValueKind == JsonValueKind.Object)
        {
            companyName = ReadOptionalString(company, "name");
            inn = ReadOptionalString(company, "inn");
            kpp = ReadOptionalString(company, "kpp");
        }

        var signings = root.TryGetProperty("signings", out var signingsProperty)
            ? ReadOptionalScalar(signingsProperty)
            : null;

        return new PodpislonAccountInfo(companyName, inn, kpp, signings);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        Uri url,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        if (content is not null)
        {
            request.Content = content;
        }

        request.Headers.Add("X-Api-Key", options.ApiKey);

        return await http.SendAsync(request, cancellationToken);
    }

    private Uri Url(string path)
        => new($"{options.BaseUrl.TrimEnd('/')}/{path.TrimStart('/')}");

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new PodpislonException(
                "Podpislon API key is not configured. Set Podpislon:ApiKey.");
        }
    }

    private static JsonDocument ParseJson(string body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException exception)
        {
            throw new PodpislonException("Podpislon returned invalid JSON.", exception);
        }
    }

    private static long ParseExternalId(string externalDocumentId)
    {
        if (!long.TryParse(externalDocumentId, out var id))
        {
            throw new PodpislonException(
                $"Podpislon document id '{externalDocumentId}' is not numeric.");
        }

        return id;
    }

    private static string? ExtractDocumentId(JsonElement result) => result.ValueKind switch
    {
        JsonValueKind.Number => result.GetInt64().ToString(),
        JsonValueKind.Array when result.GetArrayLength() > 0 =>
            result[0].ValueKind == JsonValueKind.Number ? result[0].GetInt64().ToString() : null,
        JsonValueKind.Object when result.TryGetProperty("ids", out var ids) &&
                                  ids.ValueKind == JsonValueKind.Array &&
                                  ids.GetArrayLength() > 0 &&
                                  ids[0].ValueKind == JsonValueKind.Number =>
            ids[0].GetInt64().ToString(),
        _ => null
    };

    private static string? ExtractSigningLink(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("links", out var links) ||
            links.ValueKind != JsonValueKind.Array ||
            links.GetArrayLength() == 0)
        {
            return null;
        }

        return links[0].ValueKind == JsonValueKind.String ? links[0].GetString() : null;
    }

    private static string ExtractError(JsonElement root, string fallback)
    {
        foreach (var name in new[] { "mess", "message", "error" })
        {
            if (root.TryGetProperty(name, out var value) &&
                value.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(value.GetString()))
            {
                return value.GetString()!;
            }
        }

        if (root.TryGetProperty("errors", out var errors))
        {
            return errors.GetRawText();
        }

        return $"Podpislon request failed: {fallback}";
    }

    private static string? ReadOptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return ReadOptionalScalar(value);
    }

    private static string? ReadOptionalScalar(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.GetRawText();
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
