using System.Net.Http.Json;
using System.Text.Json;
using EBikeRental.Application.Abstractions;

namespace EBikeRental.Infrastructure.Payments;

public sealed class TBankClient(HttpClient http, TBankOptions options) : ITBankClient
{
    private static readonly HashSet<string> FailedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "REJECTED",
        "CANCELED",
        "CANCELLED",
        "AUTH_FAIL",
        "DEADLINE_EXPIRED"
    };

    public async Task<TBankPaymentSession> InitAsync(
        TBankInitRequest request,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            var sandboxOrderId = request.OrderId.ToString("N");
            var baseUrl = string.IsNullOrWhiteSpace(options.EmulatorPaymentUrlBase)
                ? "https://pay.tbank.local"
                : options.EmulatorPaymentUrlBase.TrimEnd('/');

            return new TBankPaymentSession(
                sandboxOrderId,
                $"{baseUrl}/{sandboxOrderId}",
                "NEW");
        }

        EnsureConfigured();

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["Amount"] = request.AmountKop,
            ["OrderId"] = request.OrderId.ToString("N"),
            ["Description"] = request.Description,
            ["PayType"] = "O",
            ["Language"] = "ru"
        };

        AddIfSet(payload, "NotificationURL", options.NotificationUrl);
        AddIfSet(payload, "SuccessURL", options.SuccessUrl);
        AddIfSet(payload, "FailURL", options.FailUrl);

        payload["Token"] = TBankToken.Compute(payload, options.Password);

        using var response = await http.PostAsync(
            Url("Init"),
            JsonContent.Create(payload),
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureHttpSuccess(response, "Init", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "Init");

        var paymentId = GetString(root, "PaymentId");
        var paymentUrl = GetString(root, "PaymentURL");

        if (string.IsNullOrWhiteSpace(paymentId) || string.IsNullOrWhiteSpace(paymentUrl))
        {
            throw new TBankException("T-Bank Init response has no PaymentId or PaymentURL.");
        }

        return new TBankPaymentSession(
            paymentId,
            paymentUrl,
            GetString(root, "Status") ?? "NEW");
    }

    public async Task<TBankPaymentState?> GetStateAsync(
        string paymentId,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            return new TBankPaymentState(paymentId, "NEW", Confirmed: false, Failed: false);
        }

        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(paymentId))
        {
            return null;
        }

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["PaymentId"] = paymentId
        };

        payload["Token"] = TBankToken.Compute(payload, options.Password);

        using var response = await http.PostAsync(
            Url("GetState"),
            JsonContent.Create(payload),
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureHttpSuccess(response, "GetState", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "GetState");

        var status = GetString(root, "Status");
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        return new TBankPaymentState(
            GetString(root, "PaymentId") ?? paymentId,
            status,
            Confirmed: string.Equals(status, "CONFIRMED", StringComparison.OrdinalIgnoreCase),
            Failed: FailedStatuses.Contains(status));
    }

    private static void AddIfSet(
        IDictionary<string, object?> payload,
        string key,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            payload[key] = value;
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(options.TerminalKey) ||
            string.IsNullOrWhiteSpace(options.Password))
        {
            throw new TBankException(
                "T-Bank acquiring is not configured. Set TBank:TerminalKey and TBank:Password.");
        }
    }

    private Uri Url(string path)
        => new($"{options.BaseUrl.TrimEnd('/')}/{path.TrimStart('/')}");

    private static JsonDocument ParseJson(string body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException exception)
        {
            throw new TBankException("T-Bank returned invalid JSON.", exception);
        }
    }

    private static void EnsureHttpSuccess(
        HttpResponseMessage response,
        string operation,
        string body)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new TBankException(
                $"T-Bank {operation} failed with HTTP {(int)response.StatusCode}.");
        }

        try
        {
            using var json = JsonDocument.Parse(body);
            EnsureProviderSuccess(json.RootElement, operation);
        }
        catch (JsonException)
        {
            throw new TBankException(
                $"T-Bank {operation} failed with HTTP {(int)response.StatusCode}.");
        }

        throw new TBankException(
            $"T-Bank {operation} failed with HTTP {(int)response.StatusCode}.");
    }

    private static void EnsureProviderSuccess(JsonElement root, string operation)
    {
        var success = TryGetProperty(root, "Success", out var successValue) &&
                      successValue.ValueKind == JsonValueKind.True;

        if (success)
        {
            return;
        }

        var message = GetString(root, "Message")
            ?? GetString(root, "Details")
            ?? GetString(root, "ErrorCode")
            ?? "unknown error";

        throw new TBankException($"T-Bank {operation} failed: {message}");
    }

    private static string? GetString(JsonElement root, string name)
    {
        if (!TryGetProperty(root, name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static bool TryGetProperty(
        JsonElement root,
        string name,
        out JsonElement value)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out value))
        {
            return true;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
