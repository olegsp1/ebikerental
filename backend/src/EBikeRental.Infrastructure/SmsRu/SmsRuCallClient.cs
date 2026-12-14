using System.Text.Json;
using EBikeRental.Application.Auth;
using Microsoft.Extensions.Logging;

namespace EBikeRental.Infrastructure.SmsRu;

/// <summary>
/// sms.ru callcheck boundary: <c>callcheck/add</c> reserves the numbers the customer
/// must call from their phone, <c>callcheck/status</c> reports 400 (pending),
/// 401 (confirmed) or 402 (expired). The phone number is never logged.
/// </summary>
public sealed class SmsRuCallClient(
    HttpClient http,
    SmsRuOptions options,
    ILogger<SmsRuCallClient> logger) : IPhoneCallVerifier
{
    private const string ProviderUnavailableMessage =
        "Сервис подтверждения номера временно недоступен. Попробуйте позже.";

    public async Task<PhoneCallChallenge> StartAsync(
        string phone,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (options.Emulator)
        {
            return new PhoneCallChallenge(
                "emulator-" + Guid.NewGuid().ToString("N"),
                "+78001234567",
                "+7 (800) 123-45-67",
                "+74951234567",
                "+7 (495) 123-45-67");
        }

        var url = "callcheck/add"
            + "?api_id=" + Uri.EscapeDataString(options.ApiId)
            + "&phone=" + Uri.EscapeDataString(phone.TrimStart('+'))
            + "&json=1";

        if (!string.IsNullOrWhiteSpace(ipAddress))
        {
            url += "&ip=" + Uri.EscapeDataString(ipAddress);
        }

        using var document = await GetJsonAsync(url, cancellationToken);
        var root = document.RootElement;

        EnsureOk(root);

        return new PhoneCallChallenge(
            RequireString(root, "check_id"),
            RequireString(root, "call_phone"),
            OptionalString(root, "call_phone_pretty") ?? RequireString(root, "call_phone"),
            OptionalString(root, "call_phone2"),
            OptionalString(root, "call_phone2_pretty"));
    }

    public async Task<PhoneCallState> GetStateAsync(
        string providerCheckId,
        CancellationToken cancellationToken = default)
    {
        if (options.Emulator)
        {
            return PhoneCallState.Confirmed;
        }

        var url = "callcheck/status"
            + "?api_id=" + Uri.EscapeDataString(options.ApiId)
            + "&check_id=" + Uri.EscapeDataString(providerCheckId)
            + "&json=1";

        using var document = await GetJsonAsync(url, cancellationToken);
        var root = document.RootElement;

        if (!IsOk(root))
        {
            // A wrong or stale check_id is reported as status_code 402, the same
            // number that means "verification window expired".
            if (ReadStatusCode(root) == 402)
            {
                return PhoneCallState.Expired;
            }

            throw Unavailable($"status call failed with status_code {ReadStatusCode(root)}");
        }

        return OptionalString(root, "check_status") switch
        {
            "400" => PhoneCallState.Pending,
            "401" => PhoneCallState.Confirmed,
            "402" => PhoneCallState.Expired,
            var status => throw Unavailable($"unknown check_status '{status}'")
        };
    }

    private void EnsureOk(JsonElement root)
    {
        if (IsOk(root))
        {
            return;
        }

        var statusCode = ReadStatusCode(root);

        // 202 means the provider rejected the phone number itself.
        if (statusCode == 202)
        {
            logger.LogWarning("sms.ru rejected the phone format (status_code 202).");
            throw new AuthException(
                "invalid_phone",
                "Проверьте номер телефона: сервис подтверждения его не принял.",
                400);
        }

        throw Unavailable($"add failed with status_code {statusCode}");
    }

    private static bool IsOk(JsonElement root)
        => string.Equals(OptionalString(root, "status"), "OK", StringComparison.Ordinal);

    private static int ReadStatusCode(JsonElement root)
        => root.TryGetProperty("status_code", out var code) && code.TryGetInt32(out var parsed)
            ? parsed
            : 0;

    private async Task<JsonDocument> GetJsonAsync(
        string relativeUrl,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(relativeUrl, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            throw Unavailable("request to sms.ru failed: " + exception.GetType().Name);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw Unavailable("sms.ru returned HTTP " + (int)response.StatusCode);
            }

            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            }
            catch (JsonException)
            {
                throw Unavailable("sms.ru returned a non-JSON response");
            }
        }
    }

    private AuthException Unavailable(string reason)
    {
        logger.LogWarning("sms.ru callcheck is unavailable: {Reason}", reason);
        return new AuthException(
            "verification_unavailable",
            ProviderUnavailableMessage,
            503);
    }

    private string RequireString(JsonElement root, string propertyName)
        => OptionalString(root, propertyName)
           ?? throw Unavailable($"response has no '{propertyName}'");

    private static string? OptionalString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        var text = value.ValueKind == JsonValueKind.Number
            ? value.GetRawText()
            : value.GetString();

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
